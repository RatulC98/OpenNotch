# OpenNotch 0.7 · Material review

**Solid** is the default. **Acrylic** requests a system-composited backdrop on the existing window. Its blur kernel depends on Windows. The slider controls the density of the tint. **Glass** is an experimental shader with explicit single-window capture. The same surface layer sits behind island content, companion widgets and the window chooser. Menus owned by Windows keep their system appearance.

## Rendered output

| WPF rendering of the test island | Windows recording of the test island |
|---|---|
| ![WPF test island](phase7/glass-live.png) | ![Windows capture](phase7/glass-recording.png) |

![Companion over the same live source](phase7/glass-bar.png)

The test source is a generated blue checkerboard. Text, controls, artwork and the progress bar stay sharp. Both captures measured 384 × 220 pixels. The mean absolute channel difference was about 0.57 on a 0–255 scale across BGRA. The result applies to Windows Graphics Capture on the test PC. Other recording apps and protected surfaces are unverified.

## Settings samples

| Solid | Acrylic simulation | Glass simulation |
|---|---|---|
| ![Solid](phase7/material-Solid.png) | ![Acrylic](phase7/material-Acrylic.png) | ![Glass](phase7/material-Glass.png) |

| Sample | Acrylic | Glass |
|---|---|---|
| Checkerboard | ![Softened](phase7/checker-Acrylic.png) | ![Refracted](phase7/checker-Glass.png) |
| After a 12-unit shift | ![Softened](phase7/shift-Acrylic.png) | ![Refracted](phase7/shift-Glass.png) |
| Contrast | ![Dark test](phase7/glass-Dark.png) | ![Light test](phase7/glass-Light.png) |

The preview uses original generated pixels and the same blur and lens pipeline with displacement toggled. Windows controls live Acrylic. In the 790 × 740 test captures, compare the left rim near x=337–350, y=180–237. The mean absolute RGB difference between the two materials was 10.44 before the shift and 14.94 after it. The exterior sample at x=258–320, y=160–250 was identical at both positions.

## Rendering and privacy

- WPF can use hardware rendering. The test PC reported rendering tier 2. The app creates a hardware D3D11 device for capture and compiles its own HLSL pixel shader. WPF can choose software for individual effects. The code keeps the existing window and hit mask and uses Windows composition for Acrylic. It does not include a separate DirectComposition swap chain.
- **List windows** populates the list locally. Only **Allow live capture** authorizes a source for the session. OpenNotch excludes its own process and binds to one window and process ID. It pauses capture on foreground loss and requires full coverage per surface. The global selector stays on Glass while the active status can change. Opening Settings takes focus and can therefore show the fallback.
- Windows supplies two window-sized GPU buffers, capped at 10 million pixels per source. While active, one frame remains available so the bar and island can resample static content. OpenNotch copies only covered regions of up to 1.2 million pixels each through reusable staging textures into WPF. Unchanged pixel buffers skip bitmap writes. This is a bounded GPU-to-CPU transfer, with a maximum sampling rate of 20 Hz.
- The app never saves captured pixels. The smoke harness alone writes evidence from its generated windows. The Windows recording indicator is left intact. Use the tray stop command before sharing a sensitive screen.
- High contrast, remote sessions, power saver, disabled Windows transparency and graphics recovery favor Solid. An unavailable Glass source falls back to native Acrylic when accepted, otherwise Solid. Windows may decline a capture, return black content or vary its handling of the native backdrop. A source resize may require reselection.

## Verification scope

[Checks](phase7/checks.txt) · [Island stress samples](phase7/stress.csv) · [Motion samples](phase7/motion.csv)

The tests use generated content and disposable windows. They cover a real foreground change, resume, simulated lock, thumbnail cleanup, material migration and island input. The stress run includes WPF rendering and capture test overhead. It is not an idle memory measurement. Dedicated battery, integrated-GPU, remote-desktop, mixed-DPI and extended live capture measurements remain open.
