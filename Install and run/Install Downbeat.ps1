$ErrorActionPreference = "Stop"

$scriptRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$appRoot = $scriptRoot
if (-not [System.IO.File]::Exists((Join-Path $appRoot "index.html"))) {
    $parentRoot = [System.IO.Path]::GetFullPath((Join-Path $appRoot ".."))
    if ([System.IO.File]::Exists((Join-Path $parentRoot "index.html"))) {
        $appRoot = $parentRoot
    } else {
        throw "index.html was not found beside the installer or in its parent folder."
    }
}

$exeCandidates = @(
    (Join-Path $scriptRoot "Downbeat App\Downbeat.exe"),
    (Join-Path $appRoot "Downbeat App\Downbeat.exe"),
    (Join-Path $appRoot "Downbeat.exe")
)
$appEXE = $null
foreach ($candidate in $exeCandidates) {
    if ([System.IO.File]::Exists($candidate)) {
        $appEXE = $candidate
        break
    }
}
if (-not $appEXE) {
    throw "Downbeat.exe was not found. Keep the Downbeat App folder beside this installer or in the app folder."
}

$iconPath = Join-Path $appRoot "Images\Downbeat Icon.ico"
if (-not [System.IO.File]::Exists($iconPath)) {
    $iconPath = Join-Path $appRoot "Downbeat Icon.ico"
}
if (-not [System.IO.File]::Exists($iconPath)) {
    $iconPath = Join-Path $appRoot "Images\Room Tone Click Maker.ico"
}
if (-not [System.IO.File]::Exists($iconPath)) {
    throw "Downbeat Icon.ico was not found in the app folder or its Images folder."
}

$desktop = [Environment]::GetFolderPath([Environment+SpecialFolder]::Desktop)
$startMenu = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::StartMenu)) "Programs"
$shortcutPaths = @(
    (Join-Path $desktop "Downbeat.lnk"),
    (Join-Path $startMenu "Downbeat.lnk")
)

$taskbarPin = Join-Path $env:APPDATA "Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Downbeat.lnk"
if (Test-Path -LiteralPath $taskbarPin) {
    $shortcutPaths += $taskbarPin
}

$shell = New-Object -ComObject WScript.Shell
foreach ($shortcutPath in $shortcutPaths) {
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $appEXE
    $shortcut.Arguments = ""
    $shortcut.WorkingDirectory = $appRoot
    $shortcut.IconLocation = "$iconPath,0"
    $shortcut.Description = "Launch Downbeat Click Track Studio as a standalone app"
    $shortcut.Save()
}

$legacyShortcutPaths = @(
    (Join-Path $desktop "Room Tone Click Maker.lnk"),
    (Join-Path $startMenu "Room Tone Click Maker.lnk"),
    (Join-Path $env:APPDATA "Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Room Tone Click Maker.lnk")
)
foreach ($legacyPath in $legacyShortcutPaths) {
    if (Test-Path -LiteralPath $legacyPath) {
        Remove-Item -LiteralPath $legacyPath -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "Downbeat shortcuts refreshed on the desktop and in the Start Menu."
Write-Host "Downbeat opens as a standalone desktop app and saves sessions in Json\Sessions.json."
Write-Host "Right-click the desktop shortcut and choose Pin to taskbar or Pin to Start."
