# OpenNotch 0.10.0

Windows x64 · [Desktop Glass and interaction review](preview/glass-review.md)

[Replacement, recovery and Liquid Minimize](preview/phase9.md) · [Dock and Liquid Opening](preview/phase8.md) · [Liquid Glass and Acrylic](preview/phase7.md) · [Companion taskbar](preview/phase6.md) · [Phase 5 visual review](preview/phase5.md) · [Phase 4 performance report](Performance.html)  ·  [Playback](preview/settings.png)  ·  [Appearance](preview/glass-review/material-Glass.png)  ·  [System](preview/system.png)

[Roadmap for Phases 5–9](docs/NotchPixel-build-plan.md) · [UI study and motion measurements](docs/NotchPixel-UI-study.md)

## Run the portable app

Download the **win-x64.zip**, extract the entire folder, then start **OpenNotch.exe**. Keep the runtime files beside the executable. The portable build bundles .NET 10 and requires no installer or administrator rights. The build targets Windows 10 version 2004 or later. The pilot was measured only on the development PC.

For an upgrade, disable replacement and quit the old instance from Settings → System and extract the new ZIP into a clean folder. Disable login startup before moving a portable copy. Launch the new build and enable that preference again only if you want it. Preferences and timer state persist independently of the release folder. Do not merge old runtime files into a new release. To uninstall, disable replacement, turn off startup, quit from Settings → System, then remove the extracted folder. The local preferences folder can be kept for a future installation.

## Controls

- **Ctrl+Alt+N** opens settings when the shortcut is available. Right-click the island, left-click the tray icon or launch the program again for other ways in. Escape and Done close settings. Right-click the tray icon to hide, restore or quit.
- New profiles use the attached top-center shape and a 150 ms delay. Existing placement choices are retained. When NotchPixel is running on first launch, OpenNotch shifts 390 DIP to the right. Island → Center and attach to top applies the centered preset. Hover for the configured delay (150 or 180 ms) or click to open the island. Move away or click its chevron to collapse.
- **Playback** follows the current Windows player or pins a selected source while connected. Unsupported controls are disabled. The full-width timeline seeks and the centered volume slider changes the default audio output volume. The speaker toggles mute. Track art falls back to the original mountain illustration. OpenNotch does not record audio.
- **Focus timer** offers presets from 1 to 120 minutes. The default is 25 minutes. Start, pause, resume or reset in Playback. The clock button on the expanded island opens the focus panel to start, pause, reset or dismiss the timer. A running timer uses a UTC deadline across sleep and restarts. Completion waits for an active seek and is cleared when hidden. Timer notifications are visual.
- **Ctrl+F** filters settings pages. Reset page affects the selected customization page only. The app migrates older preferences on load. Solid remains the default.
- **Taskbar → Enable desktop taskbar** turns on the optional companion. The sample remains available when the companion is off. Turn on **Replace Windows taskbar on OpenNotch displays** to start a 20-second trial. This hides the Windows bar and notification area only where OpenNotch runs. Select **Keep replacement** before the countdown ends to persist it. Earlier versions need a fresh trial. To restore them, uncheck replacement, disable the bar or quit. Reopen OpenNotch or use Ctrl+Alt+N for settings. A helper restores hidden bars if the app exits unexpectedly. Explorer keeps its work-area reservation, so moving the dock to a side can leave an unused strip at the bottom. See [companion controls and limitations](preview/phase6.md).
- **Restore Windows taskbar and tray** is beside Start and in its right-click menu. Run `OpenNotch.exe --restore-taskbar` from the same build for recovery without using the tray.
- **Taskbar → Try Liquid Minimize** opens a synthetic window with a reversible transition, moving icon and grouped-window example. External applications keep their Windows minimize behavior.
- **Appearance** controls overall and expanded scale, corner rounding, accent, shallow layout, album tint and wave progress. Album tint uses cover colors. Choose Solid, Acrylic or experimental Glass.
- **Accessibility** offers fixed-width digits, animation speed, frame pacing and reduced motion. Windows animation preferences also apply.
- **Island** sets display, attachment, offset, floating gap, hover and visibility. Fullscreen apps default to Hide on the selected display. Slim leaves a small clock, and Show keeps the island available. Hiding or locking clears media previews and releases the current player pin.
- **System** shows local health information and provides Refresh and Reconnect devices. Startup is off by default. Only explicit interaction enables it. Portable startup uses the current user's Run entry named OpenNotch. The MSIX uses its declared Windows startup task. An existing startup entry owned by a different location is left alone.

## Reliability and privacy

Preferences and timer state are kept in `%LOCALAPPDATA%\OpenNotch` for portable builds. Windows may redirect packaged app data. Writes flush a staging file before replacement. Valid backups are tried when a file cannot be read. Preferences are saved after a short delay and on exit. Recovery mode opens settings with media and audio providers paused if the previous startup was interrupted or an unhandled exception was recorded. Use Reconnect devices to resume. Page resets preserve your timer and login selection.

System diagnostics are local. No telemetry service, camera, microphone, clipboard, network account or administrator permission is required by the portable overlay. The performance tools in tests are separate from the shipping executable. They log counters without media titles, artwork or window names. The media thumbnail reader limits encoded input to 4 MiB and retains a detached 168 × 168 image. Rapid media events are coalesced. Obsolete requests are canceled.

## Motion

![Magnified companion bar](preview/phase8/dock-Bottom.png)

- **Taskbar → Magnify nearby icons on hover** turns on distance-based dock magnification. Try 140% first. The companion needs to be enabled for the effect on the desktop.
- **Taskbar → Liquid Opening** controls the companion’s quick actions, app context menus and overflow. Right-click Start to try it. A normal click still invokes Windows Start. Use arrows and Enter in a menu, or Escape to close.
- **Accessibility** separates Relaxed, Normal and Quick from the taskbar’s own hide speed. Fluid follows WPF rendering, Balanced caps updates on battery, and Power saver limits motion to 30 updates per second. Reduce motion disables magnification and makes transitions instant.
- **Island → Hover delay** is independent of animation speed. The playback timeline now moves between media updates while visible and yields to pointer seeking.

[Motion frames and testing notes](preview/phase8.md) · [Interactive local replay](preview/Motion.html)

## Liquid Glass and Acrylic

![Interactive preview](preview/glass-review/material-Glass.png)

1. Open **Appearance**. Select **Acrylic** for the Windows backdrop or **Glass** for experimental refraction. Hover over the synthetic sample to animate it. Blur and frost starts at 50%.
2. Choose **Allow desktop Glass** to sample the island display for this session, including other apps. Live refraction follows the island, dock and menus on that display when you switch windows. OpenNotch excludes these overlay windows from capture to prevent feedback. They can disappear from recordings and screen sharing. Only the cropped overlay regions are copied into WPF.
3. For a narrower permission, use **List windows** and **Allow window Glass**. The chosen window must be in front and fully cover the island or dock. With no active source, the surface falls back to Acrylic or Solid.
4. Click **Stop capture** or use **Stop live Glass** in the tray to withdraw permission. Consent ends on lock, suspend, source closure or exit. Settings persist the surface preference and blur amount only. Windows may show a recording border. No desktop frames are written to disk.

[Desktop Glass limits and test results](preview/glass-review.md) · [Earlier single-window comparison](preview/phase7.md).

## Companion taskbar

![Companion with a test app](preview/phase6/companion-Bottom.png)

1. Choose **Bottom**, **Left** or **Right** and optionally **Floating bar**. A single bar follows the island display. Turn on **Show on all displays** for multiple bars. With auto-hide, rest the pointer near the middle of the selected work-area edge, just inside the native taskbar if it occupies that edge.
2. Click a running app to activate it. Hover for a live preview. Multiple windows share a chooser. With previews off, click repeatedly to cycle. Right-click a desktop app for pinning, launching and closing individual windows. Pins belong to OpenNotch and are shared across screens. Windows chooses where an app launches.
3. **Minimal** leaves Start and apps. The three optional widgets are playback, focus timer and battery. The primary bar can also show network, sound, time/date and notifications. Scroll over sound to adjust volume. Windows handles system settings and the notification area.
4. Use the tray menu to focus or disable the companion. Tab moves between buttons, Enter activates, Shift+F10 opens an app menu and Escape dismisses the chooser or auto-hides the bar. Click **More** on a narrow display for the overflow menu.

## Build and packaging

Use x64 PowerShell 7, .NET 10 SDK and the x64 Windows SDK build tools. The pilot used SDK 10.0.405 and Windows SDK BuildTools 10.0.26100.9457. Locked NuGet restore covers NAudio.Wasapi and NAudio.Core 2.2.1. Run from the source directory.

```powershell
dotnet restore src --locked-mode --configfile NuGet.Config
dotnet build src -c Release --no-restore
./tests/Run.ps1
$tools = 'C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64'
./packaging/Build.ps1 -Tools $tools -Destination ./artifacts
```

Use a new destination per build. Build.ps1 publishes into a fresh subfolder of src/bin, includes third-party notices and builds both ZIP and MSIX. Packaging validates the manifest and compares every release file after extracting both archives. The build staging subdirectory contains verification copies and is not part of the distribution. To recheck an existing pair, call `./tests/Verify-Packages.ps1 -Packages ./artifacts -Release <published-folder>` with the exact corresponding publish folder.

The **unsigned MSIX** is a Windows 11 lab package with a distinct unsigned identity. It is not a public installer. See [Microsoft's unsigned MSIX instructions](https://learn.microsoft.com/windows/msix/package/unsigned-package) for the Windows test environment. Do not install on a shared machine without authorization. For a signed build, use Build.ps1 with -CertificateThumbprint and a suitable trusted code-signing certificate in CurrentUser/My. That path uses the certificate subject and a separate signed identity. It cannot upgrade the unsigned identity. Verify signing and timestamp policies before public distribution. No signing key or certificate is included.

## Verification

- **tests/Run.ps1** runs on an unlocked Windows desktop. It uses its own temporary preferences and test windows. It tests backup and recovery logic, deterministic event routing, hit areas, focus and accessibility names. It uses Windows Graphics Capture on a generated checkerboard window and the test island. It launches and closes a second disposable test window to check the companion and briefly changes foreground focus. It opens the Windows media manager, selects available sources internally and queries the default output without issuing transport or audio changes. It then runs 1,000 accelerated offscreen cycles and 100 normal-duration motion cycles. Results and synthetic previews go to src/bin/smoke.
- **tests/Measure.ps1** accepts -ProcessId and -Output for the running release. By default it samples every 10 seconds for a 5-minute warm-up followed by 10 minutes of measurement. It does not forcibly trim memory or trigger garbage collection.
- **tests/Soak.cs** is an optional separate .NET Framework counter sampler. Compile with the Windows Framework64 v4.0.30319 C# compiler. Run the resulting program with four arguments in order, the 0.10.0 process ID, a new CSV filename, duration in seconds up to 28800 and sampling interval in seconds. It stops on process exit or at the deadline. A final row marked Complete indicates that the period finished. It is not installed at sign-in.
- See [Phase 8 checks](preview/phase8/checks.txt), [Phase 7 checks](preview/phase7/checks.txt), [Phase 6 checks](preview/phase6/checks.txt), [Phase 5 checks](preview/phase5/checks.txt), [stress samples](preview/phase5/stress.csv) and [motion samples](preview/phase5/motion.csv). The previews use synthetic track information. The test process deliberately does not register a second global shortcut.

Run `./tests/Report.ps1` to regenerate the historical 0.4 Performance.html from the included idle, media, motion and stress samples. The live endurance log stays in the workspace outside source snapshots.

## Remaining pilot gates

A disposable Windows environment is still needed for MSIX clean install, upgrade and removal, packaged startup permission behavior and a real crash/relaunch check. Verify Narrator, high contrast, mixed-DPI hot unplug, wake, device replacement and actual media commands on controlled hardware. First layout-update times do not measure input-to-photon latency. The accelerated test uses immediate transitions and separate process point queries, not physical pointer input. Long-term resource growth requires the completed endurance run.
