$ErrorActionPreference = "Stop"

$scriptRoot = [System.IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') + '\'
$root = $scriptRoot
if (-not [System.IO.File]::Exists((Join-Path $root "index.html"))) {
    $parentRoot = [System.IO.Path]::GetFullPath((Join-Path $root "..")).TrimEnd('\') + '\'
    if ([System.IO.File]::Exists((Join-Path $parentRoot "index.html"))) {
        $root = $parentRoot
    }
}

$appCandidates = @(
    (Join-Path $scriptRoot "Downbeat App\Downbeat.exe"),
    (Join-Path $root "Downbeat App\Downbeat.exe"),
    (Join-Path $root "Downbeat.exe")
)
$appEXE = $null
foreach ($candidate in $appCandidates) {
    if ([System.IO.File]::Exists($candidate)) {
        $appEXE = $candidate
        break
    }
}
if (-not $appEXE) {
    throw "Downbeat.exe was not found. Keep the Downbeat App folder beside this script or in the app folder."
}

Start-Process -FilePath $appEXE -WorkingDirectory $root
