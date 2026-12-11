# TODO

## Resizable main window

Width first, height needs the expand/collapse rework.

- [ ] Width: `CanResize="True"`, `MinWidth` ~480, stop forcing `Width = BaseWidth * scale` on every update
- [ ] `DisplayUIScale`: zoom only, apply `BaseWidth * scale` once as the initial size
- [ ] Height: expanded history/settings panel fills the leftover space (star row) instead of a fixed 380
- [ ] Height: animate the window height on expand/collapse instead of the panel height
- [ ] Height: collapsed window snaps to its content height, vertical resizing locked (`MinHeight` = `MaxHeight`)
- [ ] Optional: remember the window size between runs (two new config options, documented in `CONFIG.md`)
- [ ] Check the tab pages' slide offset and clipping at small and large sizes
- [ ] Wizard stays fixed at 500x600

## SteamVR overlay (Windows and Linux)

A native in-headset window: status plus Record, Pause and scene controls. Today users pin the desktop window with OVR Toolkit, XSOverlay or WlxOverlay-S (`DisplayUIScale` ~1.2 exists for that).

Research so far, verify each before building on it:

- OpenVR overlays: `IVROverlay` (`CreateDashboardOverlay` for a dashboard tab with thumbnail, or a world overlay), image via `SetOverlayRaw` (BGRA buffer), mouse input as `VREvent_Mouse*` events. [Overview](https://github.com/ValveSoftware/openvr/wiki/IVROverlay_Overview)
- Linux: the same API through `libopenvr_api.so` (SDK ships `bin/linux64/`). Valve says to ship it with the app, not link a global copy. Steam may not put the SteamVR libs on `LD_LIBRARY_PATH`, so an app started outside Steam can fail to load them. [KittyTooth PR](https://github.com/SlushyP1e/KittyTooth/pull/11) skips linking: reads `openvrpaths.vrpath`, loads `vrclient.so`, takes `FnTable:IVROverlay_028`.
- **Known risk**: on Linux SteamVR 2.14.3 overlays can render behind the running game and are invisible in play. [SteamVR-for-Linux #849](https://github.com/ValveSoftware/SteamVR-for-Linux/issues/849). Check if still open before investing.
- Autostart with SteamVR: register a `.vrmanifest` via `IVRApplications` (`SetApplicationAutoLaunch`). Reported unreliable on SteamOS ARM64, there an absolute-path manifest launching a script worked. [FramePort notes](https://frameport.app/docs/frame-runtime/)
- Not-SteamVR runtimes on Linux (Monado, WiVRn): no OpenVR overlays there, the route is OpenXR `XR_EXTX_overlay` (Monado supports it in service mode, WiVRn support unknown) which is a separate implementation. [Phoronix](https://www.phoronix.com/news/Monado-XR_EXTX_overlay). Decide if in scope.
- Rendering: Avalonia `RenderTargetBitmap` needs the control attached to a `Window` (can stay unshown), software rendering, `Measure`/`Arrange` first. [Discussion #16299](https://github.com/AvaloniaUI/Avalonia/discussions/16299)
- Input: no supported way to inject pointer events into an unshown window found. `Avalonia.Headless` may offer `MouseDown`/`MouseMove` helpers, unverified. Safer v1: draw a dedicated overlay UI and hit-test clicks to the buttons ourselves.

Steps:

- [ ] Check #849 status on current SteamVR for Linux, test a minimal overlay on both platforms
- [ ] Load the OpenVR native library on Linux (ship `libopenvr_api.so` or resolve via `openvrpaths.vrpath`), keep Windows-only code behind its assumptions
- [ ] Read-only dashboard overlay: render the status card to a bitmap, upload on change or ~10 fps
- [ ] Controller input: hit-test mouse events to Record, Pause and the scene list
- [ ] Tolerate SteamVR not running or restarting, keep retrying like the other connections
- [ ] Config option to enable it, documented in `CONFIG.md`
- [ ] Optional: `.vrmanifest` autostart, OpenXR route for Monado/WiVRn

## Global hotkeys

Record, Pause and Stop without the window focused. Needs a per-platform approach:

- [ ] Windows: `RegisterHotKey` (or a low-level keyboard hook), behind the existing Windows-only assumptions
- [ ] Linux (Wayland only, X11 is not supported): no global key grabs by apps. Research the `org.freedesktop.portal.GlobalShortcuts` portal (compositor support varies), fallback evdev (needs the `input` group)
- [ ] Fallback for anything unsupported: a CLI/IPC command (e.g. `BeatRecorder --toggle-record`) the user binds in their desktop or in VR tools
- [ ] Config option for the key bindings, documented in `CONFIG.md`

## Tray icon

- [ ] Avalonia `TrayIcon` with state (idle, recording, paused) and Show/Quit entries
- [ ] Configurable: option to enable it, and whether closing hides to the tray (ties into `DisplayUIMinimizeOnClose`)
- [ ] Linux: needs StatusNotifier/AppIndicator support, GNOME has no tray without an extension. Fail quietly and keep the window usable

## Keep only personal bests

- [ ] New delete rule: delete a recording unless it's a new best on that map and difficulty
- [ ] Decide the measure (score, accuracy or both) and what the first play on a map counts as
- [ ] Source of past bests: `history.json` only keeps the last 100, so a separate small best-per-map store is needed
- [ ] Config option, documented in `CONFIG.md`, shown in the history as the reason for a deletion

## History filters

- [ ] Filter by outcome (Finished, Failed, Quit, Soft-failed) and by Kept/Deleted
- [ ] Text search on song, author and mapper
- [ ] Empty state for "no matches", Clear keeps working on the whole history

## Desktop notifications

For a saved or deleted recording when the window is hidden. Separate from the Windows-only Steam VR notifications.

- [ ] Windows: toast notification (research the lightest option that fits the single-file, trimmed build)
- [ ] Linux: `org.freedesktop.Notifications` over D-Bus, or `notify-send` as a fallback without a new dependency
- [ ] Configurable: on/off and which events (saved, deleted, errors)

## Tests

There are none today. Pure logic first, where a bug costs a user their recording.

- [ ] Add a test project (xunit), run `dotnet test` in `.github/workflows/build.yml`
- [ ] `BaseBeatSaberHandler.HandleFile`: rename and delete rules, each delete option, `DeleteIfShorterThan`
- [ ] File format placeholders
- [ ] `Program.IsNewer` (pre-release suffixes)
- [ ] Config loading of old files (removed keys, old numeric `ConsoleLogLevel`)
- [ ] `HistoryStore` (cap at 100, round trip)
- [ ] Update the "No tests" line in `AGENTS.md`
