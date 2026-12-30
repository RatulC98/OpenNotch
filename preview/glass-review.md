# Desktop Glass · 0.10.0

## What changed after trying NotchPixel

I opened the installed NotchPixel 0.5.145.0 settings and navigated Appearance, Island and Taskbar through the Windows accessibility tree. It exposed a live player preview, segmented choices for position, motion and app scope, 150 ms hover delay, 140% dock magnification and an edge slide. Its Glass description explicitly discusses desktop sampling and disappearing from recordings. Windows returned the underlying application in captured frames, so this review cannot establish the exact easing curve, optics or screenshot parity. For visual direction I used the existing [material reference and taskbar sequence](../docs/NotchPixel-UI-study.md).

The prior OpenNotch implementation used a synthetic shader preview and one selected foreground window. Its foreground and full-coverage checks prevented a desktop-wide effect. Losing focus correctly paused single-window capture, but users could see Acrylic most of the time.

## Trying the build

- **Appearance → Glass → Allow desktop Glass** starts Windows Graphics Capture for the island display. Switch apps, move a high-contrast window under the island and vary frost. The status should show **Active Glass**. The dock and menus share this source. A second monitor outside the approved area uses fallback materials.
- **Allow window Glass** keeps the original foreground-only behavior. The two capture modes are exclusive. Without a source, selecting Glass previews the optics in Settings and uses a Windows backdrop or a solid surface elsewhere.
- **Stop capture** clears the current session. The display source is not persisted. Lock, suspension and source loss revoke it. Screen-sharing tools may omit OpenNotch overlays during desktop capture. A border may appear. Desktop frames remain in the Windows capture pool and only bounded crops transfer to WPF. This mode requires capture support, hardware rendering and Windows transparency. The source limit is 10 million pixels.
- Use the sample controls to play, skip and seek synthetic tracks without sending media commands. Scroll over the real player or dock music control to change system volume.
- **Taskbar → Auto-hide** slides toward the chosen edge and reverses from the current position. A maximized app can temporarily put the dock into edge-reveal mode. Reduced motion bypasses travel. Windows taskbar replacement still requires the separate trial.

![Settings and interactive player](glass-review/material-Glass.png)

![Taskbar controls](glass-review/bar-Bottom.png)

## Evidence

The following two images use a generated checkerboard window. No desktop capture images were saved.

![Island refraction](glass-review/glass-live.png)

![Dock refraction](glass-review/glass-bar.png)

The [in-memory display check](glass-review/desktop-test.txt) verified live island and dock rendering, switching foreground applications, resizing and revocation in a simulated lock. Run this separately only with explicit desktop capture consent using the Smoke build with --probe --interactive --desktop-glass-test. The ordinary suite never starts monitor capture.

The [190-check regression run](glass-review/checks.txt) included [200 timed transitions](glass-review/motion.csv). First layout change and physical display latency are different measurements. A [150-check focused rerun](glass-review/final-ui.txt) exercised the final segmented controls and single-window rendering. Both used --interactive to give the test host focus before task switching. Background-only attempts had been denied foreground activation by Windows.

## Remaining gaps

The settings hierarchy and player are original OpenNotch designs. Full native notification-area integration, side-mounted islands, all reference app panels and widgets, and application-wide Liquid Minimize are outside this build. Desktop Glass has been tested on one local display. Multi-display changes, battery consumption and sustained high-resolution capture still need measurements.
