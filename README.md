# Mixdeck

Mixdeck is a Windows desktop app for making randomized background music mixes from your own audio files. Give it a video length and a little extra time for trimming. For example, 15 minutes plus 60 seconds produces a 16-minute mix.

![Mixdeck library and mix settings](Preview.png)

## Make a mix

1. Choose a folder or click **+** to create one for a channel. Drop tracks or folders into the app.
2. Set your video length and extra time. Leave **Track count** blank to use full songs and trim the final track, or choose how many songs to fit.
3. Set the crossfade and loudness target. Mixdeck measures integrated loudness per song and applies a constant gain, preserving dynamics within each track.
4. Click **Shuffle mix**. Double-click a library song to audition it, or a queue entry to hear the transition. Use **Mix queue** to return from a single track.
5. Export a 48 kHz, 24-bit stereo WAV with an optional timestamped tracklist.

Press **F1** for the built-in guide. Right-click a folder to rename or delete it. Removing library entries leaves your audio on disk.

## Build on Windows

Use 64-bit Windows with .NET Framework 4.8, Windows PowerShell and a static Windows build of [FFmpeg](https://ffmpeg.org/download.html). The repository contains source code. FFmpeg is a separate dependency.

From the project root, run the following in PowerShell. If FFmpeg is already on your PATH, the build script copies it into the local Tools folder.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Source\Build.ps1
.\Mixdeck.exe
~~~

If FFmpeg is outside PATH, place ffmpeg.exe in Tools next to the Source folder before building. The build uses the .NET Framework C# compiler and embeds the WPF interface and guide. Close the running app before rebuilding.

## Data and portability

Keep Mixdeck.exe and Tools\ffmpeg.exe together. The app stores settings and absolute paths to songs in %LOCALAPPDATA%\Mixdeck\library.xml. Back up the library and the original audio separately. Moving just the app will leave your saved library on the original PC.

## Tests

After building, run the following from an interactive Windows desktop with audio playback available.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run.ps1
~~~

The test harness generates tones, imports 100 test files and exercises shuffle, export, preview, seeking, folder management and the guide. It uses a separate library under Tests\Sandbox.

## Dependencies

FFmpeg runs as a separate process. No FFmpeg binary is included in this repository. If you distribute a build containing FFmpeg, review the [license for your FFmpeg build](https://ffmpeg.org/legal.html).
