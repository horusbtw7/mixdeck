param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
if (!(Test-Path -LiteralPath 'Tools\ffmpeg.exe' -PathType Leaf)) {
    $ffmpeg=Get-Command ffmpeg.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$ffmpeg) {throw 'Place a static FFmpeg build in Tools\ffmpeg.exe or add ffmpeg.exe to PATH.'}
    New-Item -ItemType Directory -Path Tools -Force | Out-Null
    Copy-Item -LiteralPath $ffmpeg.Source -Destination 'Tools\ffmpeg.exe'
}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("System.Xaml","System.Windows.Forms","System.Xml","System.Core","System.Drawing","WPF\PresentationCore","WPF\PresentationFramework","WPF\WindowsBase") | ForEach-Object {"/r:$fx\$_.dll"}
$options=@('/out:Mixdeck.exe')
if($Test){$options=@('/define:TEST','/out:Mixdeck-Test.exe','Tests\Test.cs')}
if(Test-Path -LiteralPath 'Source\Mixdeck.ico'){$options+='/win32icon:Source\Mixdeck.ico'}
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ @refs @options /resource:Source\Main.xaml,Main.xaml Source\Audio.cs Source\Mixdeck.cs
if($LASTEXITCODE){throw "Build failed"}
