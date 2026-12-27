$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
& .\Source\Build.ps1 -Test
New-Item -ItemType Directory -Path 'Tests\Inputs' -Force | Out-Null
if(!(Test-Path Tests\quiet.mp3)){& .\Tools\ffmpeg.exe -v error -f lavfi -i "sine=frequency=450:duration=12.333" -af "volume=-16dB" -c:a libmp3lame Tests\quiet.mp3}
if(!(Test-Path Tests\loud.wav)){& .\Tools\ffmpeg.exe -v error -f lavfi -i "sine=frequency=850:duration=12.12" -af "volume=10dB" -ar 48000 -ac 2 Tests\loud.wav}
foreach($i in 1..100){
  $ext=if($i%2 -eq 0){"mp3"}else{"wav"}
  $src=if($ext -eq "mp3"){"Tests\quiet.mp3"}else{"Tests\loud.wav"}
  $dest="Tests\Inputs\Song $i.$ext"
  if(!(Test-Path -LiteralPath $dest)){New-Item -ItemType HardLink -Path $dest -Target (Resolve-Path -LiteralPath $src).Path | Out-Null}
}
$test=Start-Process -FilePath '.\Mixdeck-Test.exe' -WindowStyle Hidden -PassThru -Wait
if($test.ExitCode -ne 0){throw 'UI test crashed'}
Get-Content Tests\Sandbox\report.txt -Tail 7
if((Get-Content Tests\Sandbox\report.txt -Tail 1) -ne 'PASS'){throw 'UI test failed'}
