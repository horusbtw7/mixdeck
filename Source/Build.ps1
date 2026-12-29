$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
if (!(Test-Path -LiteralPath 'Tools\ffmpeg.exe' -PathType Leaf)) {
    $ffmpeg=Get-Command ffmpeg.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$ffmpeg) {throw 'Place a static FFmpeg build in Tools\ffmpeg.exe or add ffmpeg.exe to PATH.'}
    New-Item -ItemType Directory -Path Tools -Force | Out-Null
    Copy-Item -LiteralPath $ffmpeg.Source -Destination 'Tools\ffmpeg.exe'
}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /r:System.Web.Extensions.dll /out:Engine.exe Source\Audio.cs Source\AudioDeck.cs
if($LASTEXITCODE){throw "Engine build failed"}
node build/package.cjs
if($LASTEXITCODE){throw "Windows app build failed"}
