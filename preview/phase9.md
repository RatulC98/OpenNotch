# Phase 9 pilot · Windows taskbar and Liquid Minimize

## Trying replacement

Under **Taskbar**, enable the desktop taskbar and check **Replace Windows taskbar on OpenNotch displays**. Check Start, running apps and keyboard access while the trial counts down. **Keep replacement** becomes available after the Windows bar is hidden. Escape, closing the trial, or waiting 20 seconds restores Windows. A saved 0.8.1 choice alone cannot authorize a new replacement.

Windows still owns Start, Explorer, system flyouts and notification icons. While replacement is active the native notification area is hidden. Use the restore control beside Start, right-click Start and choose **Restore Windows taskbar and tray**, or open settings with Ctrl+Alt+N. Each restore ends replacement. Keep companion mode if you need constant tray access. OpenNotch preserves Explorer’s original work area. A side dock can leave a gap along the bottom.

## Recovery

From the extracted portable directory run the following in PowerShell if the app stops responding.

~~~powershell
.\OpenNotch.exe --restore-taskbar
~~~

The restore command signals the current guard and tries to show the recorded Explorer windows. The guard also watches for a closed pipe, five seconds without a heartbeat, or a trial that expires. Before hiding anything, OpenNotch records visible window handles, Explorer identity and auto-hide state in a session-specific journal. It never writes the shell auto-hide setting. A guard failure, a change to the selected taskbars or a change in auto-hide stops the session. Next startup checks any interrupted lease before loading the island. A hidden target, unavailable settings shortcut or detected NotchPixel instance prevents a new trial.

Before upgrading or removing a portable build, restore Windows and quit from **System**. Do not remove a running build. If both processes are terminated together, run the restore command or restart OpenNotch. The helper cannot run after both processes have been killed.

## Liquid Minimize

Choose **Taskbar → Try Liquid Minimize**. The sample uses generated vector artwork in an owned window. Click **Minimize**, then **Restore** mid-transition to reverse. **Group windows** keeps a second card behind the moving one. **Move icon** changes the destination in flight. **Hide icon** or reduced motion makes the change instant. Close the sample with Escape. The prototype never reads other windows or changes their minimize behavior.

| Bottom | Left | Right |
| --- | --- | --- |
| ![Bottom edge](phase9/minimize-Bottom-mid.png) | ![Left edge](phase9/minimize-Left-mid.png) | ![Right edge](phase9/minimize-Right-mid.png) |

## Validation scope

The smoke build tests preference migration, reversal, grouped and moving targets, focus preservation, idle clocks, missing targets and reduced motion. Its normal probe never replaces the Windows taskbar. The separate desktop integration test requires a visible Windows taskbar and temporarily hides it. Run it only in a test session after building with Smoke enabled.

~~~powershell
./tests/Replacement.ps1 -Executable (Resolve-Path src/bin/smoke/OpenNotch.exe)
~~~

The desktop test covers the restore command, 20-second timeout, unchanged work area, disable, loss of heartbeat, termination of the disposable helper and parent exit without cleanup. These are local pilot checks. Release validation still needs a separate Windows account, forced interruption across every trial stage, real Explorer restart, changed shell preferences, display unplug, mixed DPI, system flyouts, failed upgrades and uninstall. The full AC/battery performance matrix and eight-hour soak remain open. External-window animation, custom Start and Alt+Tab remain outside this pilot.

## Local results

[Smoke checks](phase9/checks.txt) covered 189 passing assertions. The live replacement test passed on the primary desktop. In the extracted portable build, Keep was disabled at first, became available after takeover, then the untouched trial returned to companion mode after the countdown. ZIP and unsigned MSIX verification matched all 480 payload files and archive checksums.
