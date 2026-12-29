# OpenNotch 0.5 · Visual review

The test harness renders WPF surfaces with synthetic track metadata. Measurements use a 96 DPI render target. Scale refers to OpenNotch zoom on the same display. Real mixed-DPI testing remains open. The surface is solid with optional tint. Captures show settled frames.

| Attached | 100% | 150% |
|---|---|---|
| Clock | ![Clock](phase5/idle-100.png) | ![Clock](phase5/idle-150.png) |
| Compact | ![Compact](phase5/compact-100.png) | ![Compact](phase5/compact-150.png) |
| Feedback | ![Volume](phase5/hud-100.png) | ![Volume](phase5/hud-150.png) |

| Floating · 384 × 220 DIP | Attached · shallow, long metadata |
|---|---|
| ![Paused](panel.png) | ![Long title](phase5/attached-long.png) |

| Shallow with tint and wave · 150% | Focus panel · 150% |
|---|---|
| ![Expanded](phase5/attached-150.png) | ![Timer](phase5/focus.png) |

## Taskbar preview

Sample desktop and hover state. No shell integration. Open an image for the full settings viewport.

| Bottom | Left | Right |
|---|---|---|
| ![Bottom](phase5/bar-Bottom.png) | ![Left](phase5/bar-Left.png) | ![Right](phase5/bar-Right.png) |

## Island and appearance

| Placement | Sizing and style |
|---|---|
| ![Island](phase5/island.png) | ![Appearance](appearance.png) |

[Checks](phase5/checks.txt) · [Motion](phase5/motion.csv) · [Stress](phase5/stress.csv)
