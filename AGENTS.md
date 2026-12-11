# AGENTS.md

Guidance for AI coding agents in this repo. Loaded every session, so only essentials.

**Keep it up to date**: when you add, move or remove files/folders, change a convention, add a config option, or change how the project is built, update this file in the same change. If something is wrong, fix it. Keep it small.

## What this is

BeatRecorder: .NET 10 app for Windows and Linux (self-contained single-file builds) that auto-starts/stops recordings from Beat Saber game state, with OBS or, on Linux, GPU Screen Recorder. Connects to a Beat Saber mod over websocket (DataPuller, HttpSiraStatus/http-status, BeatSaberPlus) and to OBS over obs-websocket (v5). Renames/deletes the finished recording by config rules. Steam VR notifications via OpenVR. Avalonia GUI (status window, history, settings, setup wizard) on top of the console app; the console path still works when `DisplayUI` is off or the GUI can't start. Config is `Settings.json` next to the exe; options documented in `CONFIG.md`.

## Layout

```
BeatRecorder/                 Main app (exe)
  Program.cs                  Startup: logger, config, update check, OBS + mod handler selection
  Entities/                   Config.cs, SharedStatus (mod-independent state), per-mod payload classes (BeatSaber/), OBS messages (OBS/)
  Util/BeatSaber/             BaseBeatSaberHandler (HandleFile: rename/delete rules) + one handler per mod (+ DataPuller legacy)
  Util/OBS/                   BaseObsHandler (recording, manual start/stop, scene list), ObsHandler (obs-websocket v5), GsrHandler (GPU Screen Recorder child process, Linux; SIGINT stops, SIGUSR2 pauses), GsrTools (lists and portal picker)
  Util/OpenVR/                SteamNotifications, vendored EasyOpenVR, openvr_api.cs
  UI/                         Avalonia: App (theme resources/styles), StandardEasing (animation curve), GsrOptions (recorder options shared by wizard and settings), Ripple (button press effect), UiHost, MainWindow (status card + History/Settings tabs, hidden until the toggle button is used; close minimizes only with `DisplayUIMinimizeOnClose`), SettingsView (edits and applies config live), WizardWindow (first run or Settings button; `Util/ConnectionTester.cs` runs its connection tests), HistoryView (history tab, `Util/HistoryStore.cs` persists `history.json`, written at the end of `HandleFile`)
  Assets/Icons/               Material Icons SVGs (Apache 2.0); their paths are copied into `App.axaml` as `StreamGeometry` resources (`IconX`), used with `PathIcon`
  Enums/, Global.cs           Enums; global usings (add new shared usings here)
  Dependencies/               Git submodule Xorog.UniversalExtensions (from git.fortunevale.de; read only here, change upstream)
CONFIG.md, README.md          User docs
.github/workflows/            CI: build.sh per platform, artifacts per commit
```

## Build and run

- `dotnet build BeatRecorder.sln`. Clone with `--recurse-submodules` (or `git submodule update --init`).
- On Linux add `-p:EnableWindowsTargeting=true` when building the Windows target; the Linux build runs here.
- No tests. CI (`.github/workflows/build.yml`) publishes both platforms on every push and PR and uploads them as per-commit artifacts; CI stamps the version as `<semver>-nightly-<date>-<sha5>` (the `RC` suffix is replaced). **After changes, run the build and make sure it is clean**.
- Release: `./build.sh` publishes single-file self-contained `win-x64` and `linux-x64` builds into `publish/` as `BeatRecorder-<version>-<rid>[.exe]` (version read from `Program.Version`) and opens it (`--win`/`--linux` build one, `--no-open` skips opening). Published builds are compressed and partially trimmed (~25 MB each); if something breaks only in a published build, suspect trimming (reflection) first. Non-`win` runtimes fall back to `net10.0` in the csproj; the Linux build compiles with CA1416 warnings (System.Drawing is Windows-only at runtime). Version string lives in `Program.Version` and must match the GitHub release tag (update check compares them).

## Conventions

- C#: file-scoped namespaces `BeatRecorder.*`; nullable is **disabled**; match surrounding style (`this.` prefix, explicit braces on blocks, `_ =` to discard task results); `.editorconfig` silences several analyzers on purpose. Comments explain *why*, not *what*; don't delete existing ones.
- Logging: Serilog's static `Log` (configured by `Logging.Start` in `Util/Logging.cs`, called from `Program.MainAsync`). Use levels `Verbose/Debug/Information/Warning/Error/Fatal` with message templates and PascalCase properties (`Log.Information("Connected to {Host}", host)`, exceptions first: `Log.Error(ex, "...")`), never string interpolation. Console follows `ConsoleLogLevel` (`Logging.SetConsoleLevel`), `logs/log-<date>.log` gets everything (daily, 10 MB roll, 14 files kept). Secrets (OBS password, user/machine names) go through `Logging.AddBlacklist`, which masks all output including exceptions; never log them raw.
- Config: new option in `Entities/Config.cs` with default and `<summary>`, add to `CONFIG.md`. Config applies live: everything reads `Program.LoadedConfig` per use and `Program.ApplyConfig` copies new values in and reconnects when connection settings changed; only `DisplayUI` needs a restart. Don't cache config values in fields.
- New Beat Saber mod: payload classes in `Entities/BeatSaber/<Mod>/`, handler deriving `BaseBeatSaberHandler` that fills `SharedStatus`, register in the `Program.Mod` validation and the `switch` in `Program.cs`, document port and name in `CONFIG.md` and `README.md`.
- DataPuller payload classes mirror the WentTheFox/BSDataPuller fork (ReadieFur's repo is abandoned at 2.1.1). Newtonsoft ignores unknown fields, so only add fields the app uses. Endpoints `/BSDataPuller/MapData` and `/LiveData`, port 2946.
- Anything that talks to the outside world (update check, OBS, mod sockets) must tolerate failure and keep retrying instead of crashing.
- GUI: Avalonia owns the main thread (`Program.Main` runs the core in a background task, then `UiHost.Run`); never block the UI thread, `GetCurrentStatus()` can download images. `Global.cs` imports `System.Drawing`, so alias clashing types (`Brushes`, `Bitmap`) in `UI/` code.
- New recorder backend: derive `BaseObsHandler` (the mod handlers only use that contract) and pick it in `Program.StartObs`; recorder start-ups carry an attempt number so a stale retry can't replace a newer one (same for mod clients).
- Windows-only code (OpenVR, `Process`/path handling with `\\`) stays behind existing Windows assumptions; don't spread it into Linux-capable code.
- Commits: `type(component): what changed`, `type` one of `feat`, `fix`, `refactor`, `chore`; body explains *why*. One logical change per commit. Remote is GitHub (`TheXorog/BeatRecorder`), `gh` works. Never commit `Settings.json`, `history.json`, `gsr_portal_token`, `logs/`, `*.user`, or secrets. Don't add dependencies without good reason. No AI attribution anywhere: no `Co-Authored-By` lines, no "generated with" footers in commits, PRs or code.
- Don't edit vendored code (`Dependencies/`, `EasyOpenVR`, `openvr_api.cs`).

## Known issues

- `DataPullerHandler.cs:147` and `DataPullerLegacyHandler.cs:150`: `this.IsPaused && _status.LevelPaused` can never be true (pause scene/recording never trigger); should be `!this.IsPaused && _status.LevelPaused`. Fix when touching those files.

## Keep text lean

No bloated text anywhere: log messages, config docs, comments, commit bodies. Say once, short. Text earns its place only when it tells the reader something they couldn't see otherwise.
