# OpenNotch 0.6 · Companion taskbar

Turn on **Taskbar → Enable desktop taskbar** or use the OpenNotch tray menu. The bar starts off, including on upgrade from a saved 0.5 preview. Disabling it closes every companion window. Recovery mode suspends it until Reconnect.

![Bottom bar with a disposable app](phase6/companion-Bottom.png)

| Attached left | Floating right | Settings and synthetic preview |
|---|---|---|
| ![Left](phase6/companion-Left.png) | ![Right](phase6/companion-Right.png) | ![Settings](phase6/bar-Bottom.png) |

## Behavior and limits

- The bar overlays the work area and can cover the edge of a maximized window. Select auto-hide or hide under maximized windows if that matters. The work area stays under Windows control. Fullscreen suppression is independent, per foreground display. A hidden companion has no input strip. Hold the pointer at the middle of the available edge to reveal it. The bar pauses hiding during menus, keyboard navigation and pointer capture.
- **Own screen** filters windows by monitor. **All apps** combines them. **As Windows** reads the Explorer multi-monitor mode when recognized and otherwise uses screen-local filtering. Shared pins store up to 16 local desktop executable paths in preferences. Unpinning removes the matching entry. Arguments, window titles and thumbnails are never saved as pins. Protected and packaged apps may have generic icons, limited grouping or no pin action.
- A hover preview uses Windows DWM. A large group that would run offscreen gets a scrollable text list. A protected or unavailable surface may show a blank image or fallback. Windows can deny activation or close requests to another app. Close requests use normal window close handling. OpenNotch does not terminate other processes.
- Music, timer and battery are independent slots. Playback follows the island's active media provider and pauses when that provider is suspended. Clock, sound, network and notifications appear on the primary bar only. Start and notifications invoke Windows keyboard shortcuts. Network, sound, power and date buttons open Windows settings. Explorer keeps managing tray icons. Icon magnification remains a simulation until Phase 8.
- Windows are rediscovered about once a second when the bar is enabled. On lock, companion windows and thumbnail handles are released. No desktop image capture or extra background process is required by the companion.

## Verification

The [test log](phase6/checks.txt) covers the isolated Windows test run. It includes two disposable app windows, live thumbnail registration and release, launch, foreground switching, normal close, stale-window rejection, overflow, work-area checks, simulated lock teardown and restore, and all three placements. The side-bar captures and bottom capture use a test app. The settings illustration uses generated shapes.

The [accelerated stress samples](phase6/stress.csv) and [animation timings](phase6/motion.csv) cover the island regression suite. They do not establish long-run companion memory use. Physical monitor removal, mixed-DPI transitions, real lock/unlock, Explorer restart, protected apps, Start and notification flyouts, and a full companion soak still need a dedicated desktop validation pass.
