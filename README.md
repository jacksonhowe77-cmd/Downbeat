# Downbeat — Click Track Studio

Downbeat is a click-track and song-arrangement app for Windows. The current version is **3.6.18**. It was earlier named Room Tone.

## Quick start

1. Run `Install and run/Start Downbeat.bat` (or run `Start Downbeat.ps1` in PowerShell).
2. Downbeat opens in its own desktop window.

The standalone app serves its files inside a Microsoft Edge WebView2 window. It loads bundled audio from `Clicks/Audio Files (WAV)/` and saves sessions in `Json/Sessions.json`. Microsoft Edge WebView2 Runtime is required; it is included with Windows 11 and most Windows 10 computers.

From the `Install and run/` folder:

- `Start Downbeat.bat` launches Downbeat.
- `Install Downbeat.ps1` creates Desktop and Start Menu shortcuts that open `Downbeat.exe` directly, and removes old `Room Tone Click Maker` shortcuts.
- `Downbeat App/Downbeat.exe` starts the app without the scripts.

## Home screen

Downbeat shows a home screen on launch. The Windows title bar is removed. The top bar has a menu button, the Downbeat logo and the song name, plus minimize, maximize and close buttons on the right. Drag the top bar to move the window, and double-click the top bar to maximize or restore it. Click the Downbeat logo to return to the home screen. The home screen shows the app icon, name, description, your last 3 saved songs, and your setlist. Click a song to open it, or click **Open session builder** to go to the editor.

## Version scheme

Version numbers use three parts, for example `3.6.18`:

- The first number is for big changes.
- The second number is for small features and minor details.
- The last 2 numbers are bug fixes, from 00 to 99. They change only per prompt.

Always change the version number in `index.html`, `README.md`, and `DownbeatHost.cs` together when you change the app.

## Checking for updates

Click **Check for updates** on the home screen or in the sidebar. Downbeat compares its version with `index.html` in the GitHub repository `jacksonhowe77-cmd/Downbeat` and shows whether an update is available.

## Saving and closing

Changes do not save by themselves. A session stays unsaved until you press `S`, press `Ctrl+S`, or click **Save session**. The **Unsaved** badge beside the song title shows when the current song has changes that are not in `Json/Sessions.json`.

When you close the Downbeat window with unsaved changes, the app shows its own **Save changes?** dialog. Choose **Save and close**, **Close without saving**, or **Cancel**. The same dialog asks you to save before you open another session, create a new session, import a song, or start a setlist.

## Browser mode

You can open `index.html` directly in Microsoft Edge or Google Chrome. In browser mode, choose **Choose app folder** and select the folder that contains `Audio Files (WAV)` (in this source tree, choose `Clicks/`). Session data is saved in the browser's local storage. Browser mode uses the browser's leave-page warning for unsaved changes.

## Features

- Tempo from 40 to 240 BPM, 3/4, 4/4, and 6/8 meters, subdivisions, swing, accents, and count-ins.
- Smooth playback cursor with automatic timeline follow, plus a rewind control.
- Click tracks, loop regions, click cuts, and voice cues with configurable lead-ins.
- Editable jump buttons: add, rename, move, reorder, or delete jumps to section bars.
- Removable click and voice-cue tracks.
- Woodblock and cowbell clicks are synthesized.
- Song sections with independently positioned and resized click clips.
- Renameable song titles, session management, setlists, and light/dark modes.
- Collapsible sidebar with icon-only mode.
- Display options for dark mode and click beat marks.
- Import and export of Downbeat project files. Older Room Tone files (`*.roomtone.json`) still import.
- Undo with `Ctrl+Z`, timeline zoom and fit controls, voice-cue search, output volume, swing buttons, and one-bar click previews.
- Update check against the GitHub repository.

## Keyboard shortcuts

Shortcuts work when you are not typing in a field. Space does not start playback while a button has focus.

- `Space` — play or stop.
- `S` or `Ctrl+S` — save the session.
- `R` — rewind to the start.
- `T` — tap tempo.
- `C` — set the start or end of a click cut.
- `Backspace` — delete the selected clip.
- `Ctrl+Z` — undo the last change.
- `?` — open the shortcut reference.

## Project files

- `index.html` — application UI and logic.
- `Clicks/Audio Files (WAV)/` — bundled click and voice-cue audio.
- `Images/` — app icons.
- `Json/` — example project and session JSON files.
- `Install and run/` — Windows launcher and installer scripts.
- `Install and run/Downbeat App/` — standalone `Downbeat.exe`, WebView2 files, and host source.

Existing `Json/Sessions.json` and project files that use the old `Room Tone` names still load. The next save writes the new Downbeat names.

To try an example, use **Import song** in the Sessions panel and select `Json/Example Project.roomtone.json`. Its `_comments` field explains the project data; the app ignores that field when importing.
