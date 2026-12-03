param(
    [string]$OutputPath = (Join-Path $PSScriptRoot 'DesktopFrog.exe'),
    [string]$MusicPath
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$source = Join-Path $PSScriptRoot 'Frog.cs'
$icon = Join-Path $PSScriptRoot 'frog.ico'
$sheet = Join-Path $PSScriptRoot 'sprites.png'
$song = Join-Path $PSScriptRoot 'frog-demo-v1.wav'
$license = Join-Path $PSScriptRoot 'LICENSE'
$assetNotice = Join-Path $PSScriptRoot 'ASSETS.md'
$songResource = 'frog-demo-v1.wav'
if ($MusicPath) {
    $song = (Resolve-Path -LiteralPath $MusicPath).Path
    $songResource = 'frog-release-song-v1.mp3'
}
$references = @(
    "/r:$framework\WPF\PresentationCore.dll"
    "/r:$framework\WPF\PresentationFramework.dll"
    "/r:$framework\WPF\WindowsBase.dll"
    "/r:$framework\System.Xaml.dll"
)

& $compiler /nologo /target:winexe /optimize+ /unsafe /codepage:65001 "/win32icon:$icon" "/out:$OutputPath" @references "/resource:$sheet,sprites.png" "/resource:$song,$songResource" "/resource:$license,LICENSE" "/resource:$assetNotice,ASSETS.md" $source
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}
