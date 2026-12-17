using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("Downbeat")]
[assembly: AssemblyDescription("Downbeat - Click Track Studio")]
[assembly: AssemblyProduct("Downbeat")]
// ALWAYS change this version number when you change the app.
// Keep it in sync with index.html (appVersion) and README.md.
// Version format: first number = big changes, second number = small features and minor details,
// last 2 numbers = bug fixes (00 to 99, changed only per prompt).
[assembly: AssemblyVersion("3.6.18.0")]
[assembly: AssemblyFileVersion("3.6.18.0")]
[assembly: AssemblyInformationalVersion("3.6.18")]

namespace DownbeatApp
{
    internal sealed class MainForm : Form
    {
        private const string AppOrigin = "https://downbeat.app";
        private const string LibraryAppName = "Downbeat Session Library";
        private const string LegacyLibraryAppName = "Room Tone Session Library";
        private const string ProjectAppName = "Downbeat Click Track Studio";
        private const string LegacyProjectAppName = "Room Tone Click Track Studio";
        private const int MaxLibraryBytes = 8388608;
        private const int WM_SETICON = 0x80;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int WM_GETMINMAXINFO = 0x24;
        private const int HTCAPTION = 2;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private readonly WebView2 webView;
        private readonly string appRoot;
        private readonly string appRootPrefix;
        private readonly string audioRoot;
        private readonly string audioRootPrefix;
        private readonly string nestedAudioRoot;
        private readonly string nestedAudioRootPrefix;
        private readonly string sessionStorePath;
        private CoreWebView2Environment environment;
        private System.Windows.Forms.Timer closeTimer;
        private Icon smallWindowIcon;
        private Icon bigWindowIcon;
        private bool allowClose;
        private bool pageReady;
        private bool postedWindowState;
        private bool lastPostedMaximized;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        public MainForm()
        {
            appRoot = FindAppRoot();
            appRootPrefix = EnsureTrailingSeparator(Path.GetFullPath(appRoot));
            audioRoot = Path.GetFullPath(Path.Combine(appRoot, "Audio Files (WAV)"));
            audioRootPrefix = EnsureTrailingSeparator(audioRoot);
            nestedAudioRoot = Path.GetFullPath(Path.Combine(appRoot, "Clicks", "Audio Files (WAV)"));
            nestedAudioRootPrefix = EnsureTrailingSeparator(nestedAudioRoot);
            sessionStorePath = ResolveSessionStorePath(appRoot);

            Text = "Downbeat \u2014 Click Track Studio";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(640, 480);
            BackColor = Color.FromArgb(11, 11, 11);

            webView = new WebView2();
            webView.Dock = DockStyle.Fill;
            webView.DefaultBackgroundColor = Color.FromArgb(11, 11, 11);
            Controls.Add(webView);
            Shown += OnShown;
            FormClosing += OnFormClosing;
            FormClosed += OnFormClosed;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowIcons();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyWindowIcons();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PostWindowState();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_GETMINMAXINFO)
            {
                base.WndProc(ref m);
                IntPtr monitor = MonitorFromWindow(Handle, MONITOR_DEFAULTTONEAREST);
                if (monitor != IntPtr.Zero)
                {
                    MONITORINFO info = new MONITORINFO();
                    info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(monitor, ref info))
                    {
                        MINMAXINFO limits = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                        int workWidth = info.rcWork.Right - info.rcWork.Left;
                        int workHeight = info.rcWork.Bottom - info.rcWork.Top;
                        // Keep the borderless window inside the desktop work area so the taskbar stays visible.
                        limits.ptMaxPosition.X = info.rcWork.Left - info.rcMonitor.Left;
                        limits.ptMaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top;
                        limits.ptMaxSize.X = workWidth;
                        limits.ptMaxSize.Y = workHeight;
                        limits.ptMaxTrackSize.X = workWidth;
                        limits.ptMaxTrackSize.Y = workHeight;
                        Marshal.StructureToPtr(limits, m.LParam, true);
                    }
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void PostWindowState()
        {
            if (!pageReady || webView == null || webView.CoreWebView2 == null) return;
            bool maximized = WindowState == FormWindowState.Maximized;
            if (postedWindowState && maximized == lastPostedMaximized) return;
            postedWindowState = true;
            lastPostedMaximized = maximized;
            try
            {
                webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"window-state\",\"maximized\":" + (maximized ? "true" : "false") + "}");
            }
            catch
            {
                // The page could not receive the window state. The buttons still work.
            }
        }

        private Rectangle GetWorkArea()
        {
            IntPtr monitor = MonitorFromWindow(Handle, MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                MONITORINFO info = new MONITORINFO();
                info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(monitor, ref info))
                {
                    return Rectangle.FromLTRB(info.rcWork.Left, info.rcWork.Top, info.rcWork.Right, info.rcWork.Bottom);
                }
            }
            return Screen.FromControl(this).WorkingArea;
        }

        private void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                Rectangle area = GetWorkArea();
                int width = Math.Min(area.Width, Math.Max(640, (int)Math.Round(area.Width * 0.86)));
                int height = Math.Min(area.Height, Math.Max(480, (int)Math.Round(area.Height * 0.86)));
                int left = area.Left + Math.Max(0, (area.Width - width) / 2);
                int top = area.Top + Math.Max(0, (area.Height - height) / 2);
                WindowState = FormWindowState.Normal;
                Bounds = new Rectangle(left, top, width, height);
            }
            else
            {
                WindowState = FormWindowState.Maximized;
            }
            PostWindowState();
        }

        private void ApplyWindowIcons()
        {
            try
            {
                string iconPath = Path.Combine(appRoot, "Images", "Downbeat Icon.ico");
                if (!File.Exists(iconPath)) iconPath = Path.Combine(appRoot, "Images", "Room Tone Click Maker.ico");
                if (!File.Exists(iconPath)) return;
                int dpi = (int)GetDpiForWindow(Handle);
                if (dpi <= 0) dpi = DeviceDpi > 0 ? DeviceDpi : 96;
                int smallSize = Math.Max(16, (int)Math.Round(16.0 * dpi / 96.0));
                int bigSize = Math.Max(32, (int)Math.Round(32.0 * dpi / 96.0));
                Icon nextSmall = new Icon(iconPath, smallSize, smallSize);
                Icon nextBig = new Icon(iconPath, bigSize, bigSize);
                Icon = nextBig;
                SendMessage(Handle, WM_SETICON, (IntPtr)0, nextSmall.Handle);
                SendMessage(Handle, WM_SETICON, (IntPtr)2, nextSmall.Handle);
                SendMessage(Handle, WM_SETICON, (IntPtr)1, nextBig.Handle);
                if (smallWindowIcon != null) smallWindowIcon.Dispose();
                if (bigWindowIcon != null) bigWindowIcon.Dispose();
                smallWindowIcon = nextSmall;
                bigWindowIcon = nextBig;
            }
            catch
            {
                // The icon embedded in the exe is used when the icon file cannot be read.
            }
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? path
                : path + Path.DirectorySeparatorChar;
        }

        private static string FindAppRoot()
        {
            DirectoryInfo directory = new DirectoryInfo(Path.GetDirectoryName(Application.ExecutablePath));
            for (int depth = 0; depth < 8 && directory != null; depth++)
            {
                if (File.Exists(Path.Combine(directory.FullName, "index.html")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
            throw new InvalidOperationException("index.html was not found beside the Downbeat app or in a parent folder.");
        }

        private static string ResolveSessionStorePath(string root)
        {
            string rootStore = Path.Combine(root, "Sessions.json");
            string jsonStore = Path.Combine(root, "Json", "Sessions.json");
            if (File.Exists(rootStore)) return rootStore;
            if (File.Exists(jsonStore)) return jsonStore;
            return rootStore;
        }

        private async void OnShown(object sender, EventArgs e)
        {
            ApplyWindowIcons();
            try
            {
                string userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Downbeat",
                    "WebView2"
                );
                Directory.CreateDirectory(userDataFolder);

                environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder, null);
                await webView.EnsureCoreWebView2Async(environment);

                CoreWebView2 core = webView.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = true;
                core.AddWebResourceRequestedFilter(AppOrigin + "/*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += OnWebResourceRequested;
                core.DownloadStarting += OnDownloadStarting;
                core.NavigationStarting += OnNavigationStarting;
                core.ContextMenuRequested += OnContextMenuRequested;
                core.WebMessageReceived += OnWebMessageReceived;
                core.ProcessFailed += OnProcessFailed;
                core.WindowCloseRequested += OnWindowCloseRequested;
                core.Navigate(AppOrigin + "/index.html");
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    this,
                    "Downbeat could not open its standalone window.\r\n\r\n" + error.Message +
                    "\r\n\r\nInstall Microsoft Edge WebView2 Runtime, then start Downbeat again.",
                    "Downbeat",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                Close();
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            if (closeTimer != null)
            {
                closeTimer.Stop();
                closeTimer.Dispose();
                closeTimer = null;
            }
            if (webView != null && !webView.IsDisposed)
            {
                webView.Dispose();
            }
            if (smallWindowIcon != null)
            {
                smallWindowIcon.Dispose();
                smallWindowIcon = null;
            }
            if (bigWindowIcon != null)
            {
                bigWindowIcon.Dispose();
                bigWindowIcon = null;
            }
        }

        private void OnWindowCloseRequested(object sender, object e)
        {
            Close();
        }

        private void OnProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            allowClose = true;
            Close();
        }

        private void OnCloseTimeout(object sender, EventArgs e)
        {
            if (closeTimer != null) closeTimer.Stop();
            if (allowClose) return;
            allowClose = true;
            Close();
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (allowClose) return;
            if (e.CloseReason == CloseReason.WindowsShutDown) return;
            if (webView == null || webView.CoreWebView2 == null || !pageReady) return;
            e.Cancel = true;
            if (closeTimer == null)
            {
                closeTimer = new System.Windows.Forms.Timer();
                closeTimer.Interval = 3000;
                closeTimer.Tick += OnCloseTimeout;
            }
            closeTimer.Stop();
            closeTimer.Start();
            try
            {
                webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"close-request\"}");
            }
            catch
            {
                // The page could not receive the close request. Close the window so it is not trapped.
                closeTimer.Stop();
                allowClose = true;
                BeginInvoke(new Action(Close));
            }
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                Dictionary<string, object> message = serializer.DeserializeObject(e.WebMessageAsJson) as Dictionary<string, object>;
                if (message == null) return;
                object typeValue;
                if (!message.TryGetValue("type", out typeValue)) return;
                string type = typeValue as string;
                if (type == "ready")
                {
                    pageReady = true;
                    PostWindowState();
                }
                else if (type == "window-drag")
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                }
                else if (type == "window-minimize")
                {
                    WindowState = FormWindowState.Minimized;
                }
                else if (type == "window-toggle-maximize")
                {
                    ToggleMaximize();
                }
                else if (type == "window-close")
                {
                    Close();
                }
                else if (type == "close-prompt")
                {
                    if (closeTimer != null) closeTimer.Stop();
                }
                else if (type == "close-now")
                {
                    if (closeTimer != null) closeTimer.Stop();
                    allowClose = true;
                    Close();
                }
            }
            catch
            {
                // Ignore messages that are not valid JSON objects.
            }
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (!e.Uri.StartsWith(AppOrigin + "/", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
                return;
            }
            // Downbeat is a single-page app. Block later navigations so a reload cannot discard unsaved work.
            if (pageReady)
            {
                e.Cancel = true;
            }
        }

        private void OnContextMenuRequested(object sender, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            string[] blockedItems = { "reload", "saveAs", "print", "inspectElement", "back", "forward" };
            for (int index = e.MenuItems.Count - 1; index >= 0; index--)
            {
                if (Array.IndexOf(blockedItems, e.MenuItems[index].Name) >= 0)
                {
                    e.MenuItems.RemoveAt(index);
                }
            }
        }

        private void OnDownloadStarting(object sender, CoreWebView2DownloadStartingEventArgs e)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "Downbeat project (*.json)|*.json|All files (*.*)|*.*";
                dialog.FileName = Path.GetFileName(e.ResultFilePath);
                if (string.IsNullOrEmpty(dialog.FileName)) dialog.FileName = "Downbeat Song.downbeat.json";
                dialog.OverwritePrompt = true;
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    e.ResultFilePath = dialog.FileName;
                    e.Handled = true;
                }
                else
                {
                    e.Cancel = true;
                }
            }
        }

        private void OnWebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            Uri uri;
            if (!Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out uri) ||
                !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(uri.Host, "downbeat.app", StringComparison.OrdinalIgnoreCase))
            {
                e.Response = CreateTextResponse(404, "Not Found", "Not found.");
                return;
            }

            string path = Uri.UnescapeDataString(uri.AbsolutePath);
            if (string.Equals(path, "/api/sessions", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    HandleSessionLibrary(e);
                }
                catch (Exception error)
                {
                    e.Response = CreateJsonResponse(500, "Internal Server Error", "{\"error\":" + JsonQuote(error.Message) + "}");
                }
                return;
            }

            try
            {
                if (string.IsNullOrEmpty(path) || path == "/") path = "/index.html";
                string relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                bool isAudio = relative.StartsWith("Audio Files (WAV)" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(relative, "Audio Files (WAV)", StringComparison.OrdinalIgnoreCase);
                string filePath;
                if (isAudio)
                {
                    string audioRelative = relative.Length > "Audio Files (WAV)".Length
                        ? relative.Substring("Audio Files (WAV)".Length).TrimStart(Path.DirectorySeparatorChar)
                        : "";
                    string directPath = Path.GetFullPath(Path.Combine(audioRoot, audioRelative));
                    string nestedPath = Path.GetFullPath(Path.Combine(nestedAudioRoot, audioRelative));
                    bool directSafe = directPath.StartsWith(audioRootPrefix, StringComparison.OrdinalIgnoreCase);
                    bool nestedSafe = nestedPath.StartsWith(nestedAudioRootPrefix, StringComparison.OrdinalIgnoreCase);
                    if (!directSafe && !nestedSafe)
                    {
                        e.Response = CreateTextResponse(403, "Forbidden", "Forbidden.");
                        return;
                    }
                    if (directSafe && File.Exists(directPath)) filePath = directPath;
                    else if (nestedSafe && File.Exists(nestedPath)) filePath = nestedPath;
                    else
                    {
                        e.Response = CreateTextResponse(404, "Not Found", "Not found.");
                        return;
                    }
                }
                else
                {
                    filePath = Path.GetFullPath(Path.Combine(appRoot, relative));
                    if (!filePath.StartsWith(appRootPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        e.Response = CreateTextResponse(403, "Forbidden", "Forbidden.");
                        return;
                    }
                }
                if (!File.Exists(filePath))
                {
                    e.Response = CreateTextResponse(404, "Not Found", "Not found.");
                    return;
                }
                ServeFile(e, filePath);
            }
            catch (Exception error)
            {
                e.Response = CreateTextResponse(500, "Internal Server Error", error.Message);
            }
        }

        private void ServeFile(CoreWebView2WebResourceRequestedEventArgs e, string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            string mime = MimeTypeFor(filePath);
            int start = 0;
            int end = bytes.Length - 1;
            int status = 200;
            string reason = "OK";
            string range = null;
            try
            {
                range = e.Request.Headers.GetHeader("Range");
            }
            catch
            {
                range = null;
            }
            if (!string.IsNullOrEmpty(range) && range.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase) && bytes.Length > 0)
            {
                string spec = range.Substring(6).Split(',')[0].Trim();
                int dash = spec.IndexOf('-');
                if (dash >= 0)
                {
                    string first = spec.Substring(0, dash).Trim();
                    string second = spec.Substring(dash + 1).Trim();
                    int parsed;
                    if (first.Length == 0 && int.TryParse(second, out parsed))
                    {
                        start = Math.Max(0, bytes.Length - parsed);
                        end = bytes.Length - 1;
                        status = 206;
                        reason = "Partial Content";
                    }
                    else if (int.TryParse(first, out parsed))
                    {
                        start = Math.Max(0, parsed);
                        if (second.Length > 0 && int.TryParse(second, out parsed))
                        {
                            end = Math.Min(bytes.Length - 1, parsed);
                        }
                        if (start > end || start >= bytes.Length)
                        {
                            e.Response = CreateTextResponse(416, "Range Not Satisfiable", "");
                            return;
                        }
                        status = 206;
                        reason = "Partial Content";
                    }
                }
            }
            int length = end - start + 1;
            MemoryStream stream = new MemoryStream(bytes, start, length, false);
            StringBuilder headers = new StringBuilder();
            headers.Append("Content-Type: ").Append(mime).Append("\r\n");
            headers.Append("Cache-Control: no-store\r\n");
            headers.Append("Accept-Ranges: bytes\r\n");
            headers.Append("Content-Length: ").Append(length).Append("\r\n");
            if (status == 206)
            {
                headers.Append("Content-Range: bytes ").Append(start).Append("-").Append(end).Append("/").Append(bytes.Length).Append("\r\n");
            }
            e.Response = environment.CreateWebResourceResponse(stream, status, reason, headers.ToString());
        }

        private void HandleSessionLibrary(CoreWebView2WebResourceRequestedEventArgs e)
        {
            string method = e.Request.Method ?? "GET";
            if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
            {
                if (!File.Exists(sessionStorePath))
                {
                    e.Response = CreateJsonResponse(404, "Not Found", "{\"error\":\"No saved sessions yet.\"}");
                    return;
                }
                byte[] saved = File.ReadAllBytes(sessionStorePath);
                MemoryStream stream = new MemoryStream(saved, false);
                e.Response = environment.CreateWebResourceResponse(stream, 200, "OK", JsonHeaders(saved.Length));
                return;
            }
            if (!string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase))
            {
                e.Response = CreateJsonResponse(405, "Method Not Allowed", "{\"error\":\"Use GET or POST.\"}");
                return;
            }
            string contentType = null;
            try
            {
                contentType = e.Request.Headers.GetHeader("Content-Type");
            }
            catch
            {
                contentType = null;
            }
            if (string.IsNullOrEmpty(contentType) || !contentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
            {
                e.Response = CreateJsonResponse(415, "Unsupported Media Type", "{\"error\":\"Expected application/json.\"}");
                return;
            }
            bool tooLarge;
            byte[] body = ReadLimited(e.Request.Content, MaxLibraryBytes, out tooLarge);
            if (tooLarge)
            {
                e.Response = CreateJsonResponse(413, "Payload Too Large", "{\"error\":\"The session library is too large.\"}");
                return;
            }
            if (body == null)
            {
                e.Response = CreateJsonResponse(400, "Bad Request", "{\"error\":\"The session library is missing.\"}");
                return;
            }
            string invalidReason = ValidateSessionLibrary(body);
            if (invalidReason != null)
            {
                e.Response = CreateJsonResponse(400, "Bad Request", "{\"error\":" + JsonQuote(invalidReason) + "}");
                return;
            }
            try
            {
                string directory = Path.GetDirectoryName(sessionStorePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                string temporaryPath = sessionStorePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(temporaryPath, body);
                try
                {
                    if (File.Exists(sessionStorePath))
                    {
                        File.Replace(temporaryPath, sessionStorePath, null);
                    }
                    else
                    {
                        File.Move(temporaryPath, sessionStorePath);
                    }
                }
                finally
                {
                    if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
                }
                e.Response = CreateJsonResponse(200, "OK", "{\"ok\":true}");
            }
            catch (Exception error)
            {
                e.Response = CreateJsonResponse(500, "Internal Server Error", "{\"error\":" + JsonQuote(error.Message) + "}");
            }
        }

        private static byte[] ReadLimited(Stream input, int limit, out bool tooLarge)
        {
            tooLarge = false;
            if (input == null) return null;
            using (MemoryStream output = new MemoryStream())
            {
                byte[] buffer = new byte[16384];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > limit)
                    {
                        tooLarge = true;
                        return null;
                    }
                    output.Write(buffer, 0, read);
                }
                return output.ToArray();
            }
        }

        private static string ValidateSessionLibrary(byte[] body)
        {
            Dictionary<string, object> library;
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = MaxLibraryBytes;
                library = serializer.DeserializeObject(Encoding.UTF8.GetString(body)) as Dictionary<string, object>;
            }
            catch
            {
                return "The session library is not valid JSON.";
            }
            if (library == null) return "The session library is not valid JSON.";
            object app;
            object version;
            object sessionsValue;
            if (!library.TryGetValue("app", out app) ||
                !(object.Equals(app, LibraryAppName) || object.Equals(app, LegacyLibraryAppName)) ||
                !library.TryGetValue("version", out version) || !(version is int) || (int)version != 1 ||
                !library.TryGetValue("sessions", out sessionsValue) || !(sessionsValue is object[]))
            {
                return "The session library format is invalid or contains too many sessions.";
            }
            object[] sessions = (object[])sessionsValue;
            if (sessions.Length > 100) return "The session library format is invalid or contains too many sessions.";
            HashSet<string> sessionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (object item in sessions)
            {
                Dictionary<string, object> session = item as Dictionary<string, object>;
                if (session == null) return "A saved session is missing a valid name, ID, or project.";
                object id;
                object name;
                object projectValue;
                if (!session.TryGetValue("id", out id) || !(id is string) || string.IsNullOrWhiteSpace((string)id) ||
                    !session.TryGetValue("name", out name) || !(name is string) || string.IsNullOrWhiteSpace((string)name) ||
                    ((string)name).Length > 80 || sessionIds.Contains((string)id))
                {
                    return "A saved session is missing a valid name, ID, or project.";
                }
                sessionIds.Add((string)id);
                if (!session.TryGetValue("project", out projectValue) || !(projectValue is Dictionary<string, object>))
                {
                    return "A saved session is missing a valid name, ID, or project.";
                }
                Dictionary<string, object> project = (Dictionary<string, object>)projectValue;
                object projectApp;
                object projectVersion;
                object sectionsValue;
                if (!project.TryGetValue("app", out projectApp) ||
                    !(object.Equals(projectApp, ProjectAppName) || object.Equals(projectApp, LegacyProjectAppName)) ||
                    !project.TryGetValue("version", out projectVersion) || !(projectVersion is int) || (int)projectVersion != 1 ||
                    !project.TryGetValue("sections", out sectionsValue) || !(sectionsValue is object[]))
                {
                    return "A saved session is missing a valid name, ID, or project.";
                }
            }
            object setlistValue;
            if (library.TryGetValue("setlist", out setlistValue))
            {
                object[] setlist = setlistValue as object[];
                if (setlist == null || setlist.Length > 100)
                {
                    return "The setlist must be an array of at most 100 saved sessions.";
                }
                HashSet<string> setlistIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (object item in setlist)
                {
                    string id = item as string;
                    if (id == null || !sessionIds.Contains(id) || setlistIds.Contains(id))
                    {
                        return "The setlist contains an invalid or duplicate session ID.";
                    }
                    setlistIds.Add(id);
                }
            }
            return null;
        }

        private static string JsonHeaders(int length)
        {
            return "Content-Type: application/json; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: " + length + "\r\n";
        }

        private static string JsonQuote(string value)
        {
            if (value == null) value = "";
            StringBuilder builder = new StringBuilder();
            builder.Append('"');
            foreach (char character in value)
            {
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (character < 32) builder.Append("\\u").Append(((int)character).ToString("x4"));
                        else builder.Append(character);
                        break;
                }
            }
            builder.Append('"');
            return builder.ToString();
        }

        private CoreWebView2WebResourceResponse CreateTextResponse(int status, string reason, string message)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(message ?? "");
            string headers = "Content-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: " + bytes.Length + "\r\n";
            return environment.CreateWebResourceResponse(new MemoryStream(bytes, false), status, reason, headers);
        }

        private CoreWebView2WebResourceResponse CreateJsonResponse(int status, string reason, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            return environment.CreateWebResourceResponse(new MemoryStream(bytes, false), status, reason, JsonHeaders(bytes.Length));
        }

        private static string MimeTypeFor(string filePath)
        {
            switch (Path.GetExtension(filePath).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".wav": return "audio/wav";
                case ".json": return "application/json; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                default: return "application/octet-stream";
            }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception error)
            {
                MessageBox.Show(
                    "Downbeat could not start.\r\n\r\n" + error.Message,
                    "Downbeat",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }
}
