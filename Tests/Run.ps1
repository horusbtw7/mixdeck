$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
& .\Source\Build.ps1
New-Item -ItemType Directory -Path '.tmp' -Force | Out-Null
& .\Tools\ffmpeg.exe -y -v error -f lavfi -i "sine=frequency=450:duration=12.333" -af "volume=-16dB" -c:a libmp3lame .tmp\quiet.mp3
if($LASTEXITCODE){throw 'Could not make quiet fixture'}
& .\Tools\ffmpeg.exe -y -v error -f lavfi -i "sine=frequency=850:duration=12.12" -af "volume=10dB" -ar 48000 -ac 2 .tmp\loud.wav
if($LASTEXITCODE){throw 'Could not make loud fixture'}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /out:.tmp\Check.exe Source\Audio.cs Tests\Check.cs
if($LASTEXITCODE){throw 'Check build failed'}
$out=Join-Path '.tmp' ([guid]::NewGuid().ToString()+'.wav')
& .\.tmp\Check.exe $out 40 .tmp\quiet.mp3 .tmp\loud.wav
if($LASTEXITCODE){throw 'Audio tests failed'}
Remove-Item -LiteralPath $out
npm.cmd test
if($LASTEXITCODE){throw 'Desktop tests failed'}
