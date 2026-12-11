<h1 align="center">BeatRecorder</h1>

<p align="center"><img src="./BeatRecorder/Assets/Icon.png" width=250 align="center"></p>
<p align="center" style="font-weight:bold;">Easily record your BeatSaber gameplay!</p>
<p align="center"><a href="https://github.com/TheXorog/BeatRecorder/releases"><img src="BeatRecorder/Assets/DownloadButton.svg" width="440" alt="Download the latest BeatRecorder release"></a></p>

## What is BeatRecorder?

BeatRecorder starts and stops your gameplay recording for you. It watches Beat Saber through a mod, starts the recording when a song begins, stops it when it ends, and renames or deletes the file by rules you set.

* **Recorders:** **[OBS](https://obsproject.com/)** through **[obs-websocket](https://github.com/obsproject/obs-websocket/releases/)**, or **[GPU Screen Recorder](https://git.dec05eba.com/gpu-screen-recorder/about/)** on Linux.
* **Beat Saber mods:** **[BSDataPuller](https://github.com/WentTheFox/BSDataPuller)** (recommended), **[HttpSiraStatus](https://github.com/denpadokei/HttpSiraStatus)** (**[beatsaber-http-status](https://github.com/opl-/beatsaber-http-status/)** for older Beat Saber versions) or **[BeatSaberPlus](https://github.com/hardcpp/BeatSaberPlus)** (experimental).
* **Platforms:** Windows and Linux.

**Found a bug or have a question?** Create an issue, or join my [Discord](https://discord.gg/gyCEhd2NQB) and message `xorog`.

## Features

* Starts the recording when a song begins and stops it when it ends.
* Renames or deletes the file by your rules, for example songs you quit or failed.
* Records with OBS, or with GPU Screen Recorder on Linux.
* Optional Steam VR notifications (Windows only).

## Screenshots

<p align="center"><img src="docs/images/status.png" width="420" alt="Status window"></p>

<details>
<summary>Additional screenshots</summary>
<br>
<table align="center">
  <tr><th colspan="12">History and settings</th></tr>
  <tr>
    <td align="center" colspan="4"><img src="docs/images/history.png" width="260" alt="History"></td>
    <td align="center" colspan="4"><img src="docs/images/settings-obs.png" width="260" alt="Settings with OBS"></td>
    <td align="center" colspan="4"><img src="docs/images/settings.png" width="260" alt="Settings with GPU Screen Recorder"></td>
  </tr>
  <tr>
    <td align="center" colspan="4">History</td>
    <td align="center" colspan="4">Settings (OBS)</td>
    <td align="center" colspan="4">Settings (GPU Screen Recorder)</td>
  </tr>
  <tr><th colspan="12">Setup wizard</th></tr>
  <tr>
    <td align="center" colspan="3"><img src="docs/images/wizard-welcome.png" width="200" alt="Setup wizard: welcome"></td>
    <td align="center" colspan="3"><img src="docs/images/wizard-mod.png" width="200" alt="Setup wizard: mod"></td>
    <td align="center" colspan="3"><img src="docs/images/wizard-recorder.png" width="200" alt="Setup wizard: recorder"></td>
    <td align="center" colspan="3"><img src="docs/images/wizard-done.png" width="200" alt="Setup wizard: summary"></td>
  </tr>
  <tr>
    <td align="center" colspan="3">Welcome</td>
    <td align="center" colspan="3">Mod</td>
    <td align="center" colspan="3">Recorder</td>
    <td align="center" colspan="3">Summary</td>
  </tr>
  <tr><th colspan="12">Recordings</th></tr>
  <tr>
    <td align="center" colspan="12"><img src="docs/images/files.png" width="600" alt="A recording named by the file format"></td>
  </tr>
</table>

</details>

## Requirements

* One of the Beat Saber mods above.
* **OBS:** [obs-websocket v5](https://github.com/obsproject/obs-websocket/releases/) (built into OBS 28 and newer). Turn the websocket server on under Tools > WebSocket Server Settings.
* **GPU Screen Recorder (Linux):** install `gpu-screen-recorder` so it's in your `PATH`.

## How to set up

1. Install the mod and your recorder.
2. [Download the latest release](https://github.com/TheXorog/BeatRecorder/releases) for your system and unzip it. Nothing else needs to be installed.
3. Run it. The wizard asks for the mod, the recorder and the connection details. You can find documentation on the config file here: [BeatRecorder Config Documentation](./CONFIG.md)

### Recording with GPU Screen Recorder

Pick GPU Screen Recorder in the wizard (the option only shows on Linux). Start Beat Saber, then select its window in the dialog that opens. The choice is remembered. Capture target, audio, frame rate and quality can be changed in the settings, with a manual field for each.

## Where files are saved

* **OBS:** wherever your output folder in OBS points.
* **GPU Screen Recorder:** `~/Videos/BeatRecorder`, unless you set another folder in the settings.

## BeatRecorder not connecting?

**AVG Antivirus is known to cause all kinds of issues** with connection-related things. (Credit to `Arro#6969`. They discoverd and reported this issue.)

If you have AVG Antivirus installed, please uninstall it and find a better antivirus solution.

If you ruled out your antivirus (through uninstalling it or deactivating it's protection), just create an issue or join my Discord. Setting the log level to Debug under Advanced in the settings makes the logs more useful.

## Known issues

* BeatSaberPlus can't tell a finished song from a failed one, so filenames always read as finished.

## Contributing or forking

Clone with `--recurse-submodules` (the submodules are [Xorog.Logger](https://git.fortunevale.de/Fortunevale/Xorog.Logger) and [Xorog.UniversalExtensions](https://git.fortunevale.de/Fortunevale/Xorog.UniversalExtensions)). You need the .NET 10 SDK.

```bash
dotnet build BeatRecorder.sln
```

On Linux add `-p:EnableWindowsTargeting=true`. `./build.sh` publishes single-file builds for Windows and Linux into `publish/` (`--win` or `--linux` build one, `--no-open` skips opening the folder).
