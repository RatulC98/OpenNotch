# OpenNotch 0.8 · Motion review

Open [Motion.html](Motion.html) locally with the adjacent phase8 folder. The replay shows 36 controlled progress samples from the WPF components for each edge. It plays slowly for inspection. Use the edge buttons, slider and reverse control to examine the outline. Playback timings in the viewer are independent of application timing.

## Dock magnification

| Rest | Magnified |
|---|---|
| ![Bottom resting](phase8/rest-Bottom.png) | ![Bottom enlarged](phase8/dock-Bottom.png) |
| ![Left resting](phase8/rest-Left.png) | ![Left enlarged](phase8/dock-Left.png) |
| ![Right resting](phase8/rest-Right.png) | ![Right enlarged](phase8/dock-Right.png) |

The dock grows outward from its center. The pointer determines how much each button grows. The same transform moves its hit target. At tight widths the bar limits expansion to available space. Opening overflow makes additional room when possible. Existing dock preferences carry over from the earlier sample.

## Liquid Opening

Right-click the companion Start button or press Shift+F10 when it has focus. The panel grows inward from the screen edge. The opening and closing paths share one outline for rendering and native input. The test samples below show early growth, partial expansion, a reversal and the final panel.

| Edge | Start | Midpoint | Reversal | Open |
|---|---|---|---|---|
| Bottom | ![Bottom start](phase8/menu-Bottom-start.png) | ![Bottom mid](phase8/menu-Bottom-mid.png) | ![Bottom reverse](phase8/menu-Bottom-reverse.png) | ![Bottom finish](phase8/menu-Bottom-finish.png) |
| Left | ![Left start](phase8/menu-Left-start.png) | ![Left mid](phase8/menu-Left-mid.png) | ![Left reverse](phase8/menu-Left-reverse.png) | ![Left finish](phase8/menu-Left-finish.png) |
| Right | ![Right start](phase8/menu-Right-start.png) | ![Right mid](phase8/menu-Right-mid.png) | ![Right reverse](phase8/menu-Right-reverse.png) | ![Right finish](phase8/menu-Right-finish.png) |

Windows owns its Start menu and notification flyouts. The new animation applies to OpenNotch command menus. Live app thumbnails still use the DWM chooser.

## Settings and validation

The island keeps a default hover dwell of 180 ms with a 150 ms alternative. A full expansion takes 220 ms at Normal speed. Collapse takes 160 ms. Quick uses two thirds of the Normal duration and Relaxed uses 1.35 times that duration. Interrupted movement continues from current geometry. Media interpolation stops for pause, seek, collapse and hidden surfaces.

The development PC reported 164 Hz. The suite checked synthetic 60 and 120 Hz timelines without changing the display mode. The [motion log](phase8/motion.csv) measures dispatcher layout updates, not physical presentation. [Smoke checks](phase8/checks.txt) and [stress samples](phase8/stress.csv) cover native bounds, interruptions, focus, hidden states and handle counts. Physical 60 and 120 Hz testing, mixed-DPI hot unplug and battery endurance remain open.

For reproducible frame sheets, run the smoke build with --probe --phase8 --storyboard in a writable output directory. The harness uses generated content and OpenNotch controls only.
