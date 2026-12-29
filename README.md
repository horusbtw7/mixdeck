# Audio Deck

Audio Deck is a Windows desktop app for making randomized background music mixes from your own audio files. Give it a video length and a little extra time for trimming. For example, 15 minutes plus 60 seconds produces a 16-minute mix.

![Audio Deck folders and recent tracks](Preview.png)

## Make a mix

1. Choose a folder or click **New folder** to create one for a channel. Drop tracks or folders into the app.
2. Open **Mix settings** and set your video length and extra time. Leave **Track count** blank to use full songs and trim the final track, or choose how many songs to fit.
3. Set the crossfade and loudness target. Audio Deck measures integrated loudness per song and applies a constant gain, preserving dynamics within each track.
4. Click **Shuffle mix**. Double-click a library song to audition it, or a queue entry to hear the transition. Use **Mix queue** to return from a single track.
5. Export a 48 kHz, 24-bit stereo WAV with an optional timestamped tracklist.

Press **F1** for the built-in guide. Right-click a folder to rename or delete it. Removing library entries leaves your audio on disk.

## Library and appearance

Use **Folders** to edit covers or browse recent imports. Older entries use file modification dates. **All tracks** groups repeated paths, showing the latest folder for each file. Search filters the view. Shuffle always uses the selected source folder. Changes to mix settings take effect on the next shuffle. Export before quitting to keep a mix.

**Settings** controls the theme, custom accents, saved presets, folder sizes, recent track count and startup page.

## Build on Windows

Use 64-bit Windows with Node.js 24+, npm, .NET Framework 4.8, Windows PowerShell and a static Windows build of [FFmpeg](https://ffmpeg.org/download.html). The repository contains source code. FFmpeg is a separate dependency.

From the project root, run the following in PowerShell. If FFmpeg is already on your PATH, the build script copies it into the local Tools folder.

~~~powershell
npm ci
npm run build
& ".\dist\Audio Deck\Audio Deck.exe"
~~~

If FFmpeg is outside PATH, place ffmpeg.exe in Tools next to the Source folder before building. The build packages the Electron interface, the C# audio engine and FFmpeg into dist\Audio Deck.

## Data and portability

Keep the entire Audio Deck distribution folder together. The app stores settings and absolute paths to songs in %LOCALAPPDATA%\Mixdeck\library.xml. Back up the entire %LOCALAPPDATA%\Mixdeck folder, including Covers and Interface, plus the original audio. Moving just the app will leave your saved library on the original PC.

## Tests

After building, run the following from an interactive Windows desktop with audio playback available.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tests\Run.ps1
~~~

The test harness generates tones, imports 100 test files and exercises shuffle, export, preview, seeking, folder management and the guide. It tests the planner 500 times, measures a rendered mix and runs the Electron UI with a separate profile under .tmp.

## Dependencies

FFmpeg runs as a separate process. No FFmpeg binary is included in this repository. If you distribute a build containing FFmpeg, review the [license for your FFmpeg build](https://ffmpeg.org/legal.html).

