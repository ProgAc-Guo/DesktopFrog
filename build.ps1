param(
    [string]$OutputPath = (Join-Path $PSScriptRoot 'DesktopFrog.exe')
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$source = Join-Path $PSScriptRoot 'Frog.cs'
$guitarSkin = Join-Path $PSScriptRoot 'GuitarSkin.cs'
$icon = Join-Path $PSScriptRoot 'frog.ico'
$sheet = Join-Path $PSScriptRoot 'sprites.png'
$yellowSheet = Join-Path $PSScriptRoot 'yellow-sprites.png'
$laughSheet = Join-Path $PSScriptRoot 'laugh-sprites.png'
$laughAudio = Join-Path $PSScriptRoot 'laugh-audio.wav'
$wakeAudio = 1..4 | ForEach-Object {
    $name = "wake-$_.wav"
    "/resource:$(Join-Path $PSScriptRoot ('wake-sounds\' + $name)),$name"
}
$license = Join-Path $PSScriptRoot 'LICENSE'
$assetNotice = Join-Path $PSScriptRoot 'ASSETS.md'
$references = @(
    "/r:$framework\WPF\PresentationCore.dll"
    "/r:$framework\WPF\PresentationFramework.dll"
    "/r:$framework\WPF\WindowsBase.dll"
    "/r:$framework\System.Xaml.dll"
)

& $compiler /nologo /target:winexe /optimize+ /unsafe /codepage:65001 "/win32icon:$icon" "/out:$OutputPath" @references "/resource:$sheet,sprites.png" "/resource:$yellowSheet,yellow-sprites.png" "/resource:$laughSheet,laugh-sprites.png" "/resource:$laughAudio,laugh-audio.wav" @wakeAudio "/resource:$license,LICENSE" "/resource:$assetNotice,ASSETS.md" $source $guitarSkin
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}
