# OpenNotch · Windows island and configurable taskbar

**Product and engineering plan · Reference build NotchPixel 0.5.145.0 x64 · REA 7.2.0**

**Current baseline · OpenNotch 0.4.0, Phase 4 pilot.** Phases 0–4 below preserve the original scope and estimates. The pilot has a WPF island, playback, volume feedback, timer, settings, recovery and packaging. The original plan treated the taskbar as an experiment and left material and motion design underspecified. **Phases 5–9 are new work.** Start with a usable Taskbar settings page and preview, island geometry and playback layout. Follow with the working bar, live glass, motion and optional shell integration. These take priority over the earlier R1 and R2 ideas.

[Read the UI study](NotchPixel-UI-study.md) for the installed controls, annotated visual observations, demo frame measurements and REA findings. The publisher's [taskbar image](https://notchpixel.com/assets/press/notchpixel-24-taskbar.jpg) and [glass close-up](https://notchpixel.com/assets/press/notchpixel-01-liquid-glass.jpg) are visual references. Use original code, artwork and controls throughout.

## 1. What the installed app tells us

| Evidence | Finding | Design consequence |
|---|---|---|
| Live process and window inspection | Two NotchPixel processes. The larger had a Win32 overlay and two offscreen WPF windows. Combined working sets were about 116 MiB at one instant. | One process is enough to start. Keep rendering separate from settings. The second process's function is unknown. |
| Live geometry | A 678 × 302 window started at x=941, y=0 on a 2560 × 1440 display at 96 DPI. Its center was exactly x=1280. | The host can cover room for expansion. The visible idle shape was not measured. |
| Window flags and point sampling | A visible popup with topmost, layered, tool-window, no-activate, transparent and no-redirection flags. None of ten sampled rows returned its handle. | Prototype input independently from paint. A large invisible rectangle must never block browser tabs or window controls. |
| Package and runtime files | MSIX full-trust desktop app, startup task, .NET Desktop 10.0.14. Notification access, graphics capture without border, camera, location and microphone are declared. | Package early for identity testing. Only request capabilities required by enabled features. Declaration does not establish access or use. |
| REA assembly and boundary inspection | ReadyToRun app, 2,130 app types, 1,109 core types, 659 native import declarations across 30 module references. Many names shortened. | Managed metadata is more informative here than decompiling the small executable launcher. The two assemblies suggest separating platform code from policy. |
| Loaded modules and type references | SkiaSharp, HarfBuzz, Vortice, DXGI, DirectComposition, D3D11/12, WPF, WebView2, ManagedShell and NAudio. References include GPU-backed Skia surfaces, swap chains and composition visuals. | A custom GPU scene is plausible. Exact renderer selection, fallback order and frame cadence are unverified. |
| Managed API references | Windows media sessions and timeline, Core Audio devices, notification listener, Bluetooth watchers, graphics capture frames and media transcoder. | Implement adapters with explicit unavailable, denied and disconnected states. Presence does not prove a feature was running. |

**Limits.** The original REA survey examined metadata without loading target code. The follow-up inspected the live settings tree and navigated its pages without changing preferences. Local capture showed wallpaper. Published visuals supply the geometry and motion examples. Neither metadata nor the edited demo establishes defaults, exact easing, rendering algorithms or shell recovery behavior.

## 2. Product map and release boundaries

The app metadata separates seven modes, fourteen card panels, five nonempty live activities and seventeen transient event types. Preserve these distinctions in our design. A song is ongoing state, a volume change is temporary, and adjusting a playback slider is a user task. They should not overwrite each other.

| Area | Signals in the reference | Independent implementation and release |
|---|---|---|
| Island and rules | Idle, compact, expanded, slim, HUD, overlay, hidden. Positions, shapes, screen edges, covered/fullscreen and app rules. | **MVP** top center, adjustable offset, idle clock, compact playback, expanded card, temporary feedback and fullscreen suppression. Add side docking and per-app profiles in R1. |
| Media | Play/pause, next, previous, seek, source, lyrics, artwork and audio level. | **MVP** follow active Windows session with manual pin, timeline and supported commands. Add lyrics only with a permitted provider. |
| Widgets | Time, weather, timers, tasks, notes, photos, pet, stats, calculator, countdown, screen time, air quality and more. | **MVP** clock and focus timer. **R1** tasks, notes and battery. Later provide optional weather with manually selected city and original illustrations. |
| Clipboard | Pinning, snippets and text, link and image filters. | **R1** opt-in clipboard history with pause, expiry and clear. Keep snippets separate. |
| System controls and notices | Volume, brightness, power, lock keys, device changes, microphone, battery, notification stacks, input/output picker. | **MVP** audio and power. **R1** Bluetooth, accessible brightness, output selection and optional redacted notices. Link to Windows Settings when a control is unavailable. |
| Capture and calls | Screenshot, region, recording, preview, device check, microphone and camera state. | **R2** user-selected capture with visible indicator, stop action, local output and explicit device selection. No automatic camera or microphone access. |
| Launcher, web, chat, agents | Launch slots, web tiles, Twitch/YouTube, agent working/waiting/done/error states. | **R2** pinned shortcuts and a read-only local activity interface first. Isolate optional web content. Accept events from opt-in tools only. Defer remote actions. |
| Taskbar | Shape, edge, displays, hiding, app groups, thumbnails, Start, tray, widgets, dock effect and recovery. | **5–6** preview and working companion bar. **8** motion. **9** opt-in replacement after recovery tests. |
| Materials and motion | Attached shoulders, floating pill, live distortion, blur, contour, album tint, wave progress, anchored menus and window transitions. | **5** geometry and media. **7** Solid, Acrylic and Glass. **8** animation. **9** investigate external window transitions separately. |
| Game strip and wallpaper | FPS, GPU metrics and wallpaper playback. | Deferred experiments outside the current sequence. |

## 3. Architecture

**Implementation baseline.** Keep the existing .NET 10 x64 WPF app and Windows 10 2004+ pilot target. Test advanced effects on Windows 11 and feature-detect each backend. Retain a WPF solid path. Prototype DirectComposition and GPU rendering behind a material interface in Phase 7. Adopt additional dependencies only after testing the existing transparent window, input, power and packaging constraints. The original project names below describe responsibilities within the current app.

| Project | Responsibility | Boundary |
|---|---|---|
| Island.Domain | Immutable state, event priority, timers, rules, widget descriptors | Pure C#, injected clock, no HWNDs or device handles |
| Island.Windows | Monitor enumeration, DPI, foreground changes, tray, hotkeys, power and session events | Own and dispose native handles on their required threads |
| Island.Scene | Measure cards, animate geometry, render, expose accessible control bounds | Consume immutable snapshots. Return hit regions in the same coordinate space as paint |
| Island.Providers | Media sessions, volume, battery, later notifications and capture | Publish typed snapshots through a bounded channel. Cancel work on disconnect |
| Island.App | Single-instance host, settings window, command routing, startup choice and recovery | Own application lifetime and explicit user permissions |
| Island.Tests | Fake providers, deterministic time, layout snapshots, Windows integration harness | Replay sequences without touching personal data |

### Interaction contract

1. Build one host on the chosen display. Use monitor-relative device-independent pixels. Convert to physical pixels once at the window boundary, including monitors with negative origins. Recompute on DPI, work-area, rotation and monitor changes.
2. Prototype a non-activating popup clipped to the current interactive shape with a window region. Keep decorative shadow in a separate click-through surface if necessary. Compare against a dedicated small input window over a transparent visual host. Choose the simplest design that passes cross-process click tests. A non-activating window still needs an explicit keyboard path.
3. Start with an original 156 × 34 DIP capsule, 244 × 40 playback strip and 384 × 220 expanded panel. Try 180 ms hover dwell, 220 ms expansion, 160 ms collapse and 350 ms exit grace. These are tuning proposals. Provide click-only, motion-reduced and always-hidden options.
4. When opening from a pointer, preserve the foreground app. An explicit keyboard shortcut opens a focusable companion panel with Tab order, accessible names and Escape to return. Never collapse during pointer capture, keyboard interaction or open menu.
5. Compute layout, animation and hit geometry from the same frame. Animate from the current interpolated bounds if the user reverses direction. Stop the frame clock at rest. Cap artwork size and clear cached images when the source changes.

### State and event routing

Keep visibility, selected panel, ongoing activities, transient feedback and pending commands in separate fields. Every event carries source, sequence, monotonic timestamp and optional expiry. A single reducer emits a new snapshot and requested effects. Providers acknowledge or reject effects asynchronously. Drop late results from old sessions.

| Event | Proposed behavior | Regression check |
|---|---|---|
| Session locked, display disconnected or app hidden by rule | Remove sensitive content, revoke interactive regions and suspend optional work | No stale artwork or names on unlock. Re-enumerate displays before showing |
| Music starts while idle | Show compact title and play state. Prefer pinned session, then playing, then last active | Closing one player switches cleanly without sending commands to the old session |
| Volume changes rapidly | Replace previous volume event and extend expiry to 1.2 seconds after last update | Ten updates produce one HUD. Return to current playback state |
| Timer expires while seeking through a track | Show a small dismissible badge, preserve the seek position and queue a completion card | Playback control retains focus. Expired events never replay after unlock |
| Game goes fullscreen | Default to hidden on that monitor. Offer slim mode by explicit rule | Borderless game on monitor A leaves monitor B unchanged |
| Renderer fails | Release device resources and switch to raster at most once per failure burst | Tray and quit remain accessible. No relaunch loop |

## 4. Implementation backlog

Estimates assume one experienced Windows desktop engineer, an x64 test machine, two displays and no custom backend. Ranges are engineering days, including implementation and local tests. Store review, branding, localization and broad hardware certification are excluded.

| Sequence | Work and dependencies | Exit criteria | Days |
|---|---|---|---|
| 0 · Input experiment | Create tray host, one popup and synthetic idle/expanded states. Compare clipped and split input windows. | Underlying browser tabs work outside the shape during transition. No focus theft. Escape and tray quit work. | 2–4 |
| 1 · Shell and scene | After 0, add per-monitor DPI handling, settings, layout, theme tokens, animations and keyboard access. | Move between mixed-scale displays, unplug one, sleep/resume and restart Explorer. Overlay remains reachable and correctly placed. | 5–8 |
| 2 · State and rules | After 0, implement reducer, priority, timer, foreground detection, fullscreen suppression and replay tests. | Deterministic results for all six sequences above with a fake clock. No idle animation loop. | 4–6 |
| 3 · Media and feedback | After 1–2, connect Windows media session manager, audio endpoint events and power notifications. | Works with a browser and a second media player. Unsupported seek is disabled. Changing speakers restores feedback. | 5–8 |
| 4 · Hardening and pilot | Package MSIX, add startup opt-in, permission states, local diagnostics, reset, accessibility audit and performance soak. | Clean install, upgrade, uninstall and crash recovery on a fresh user account. Pass the release matrix below. | 5–8 |

**Original MVP estimate — 21–34 engineering days.** This historical estimate excludes the new phases. Re-estimate live rendering and replacement after the prototypes below. A phase number describes scope and does not certify that all release tests have passed.

### Phase 5 · Settings, silhouette and media

1. Extend Settings.xaml and its code-behind with searchable Taskbar, Island, Appearance and Accessibility pages. Preserve Playback and System. Version preferences, migrate existing offsets, accent, hover and motion values, and keep the new bar off until enabled. Test an upgrade using a 0.4 settings fixture.
2. Build a working in-settings preview with synthetic icons and artwork. Group taskbar controls by placement, displays, visibility, contents, app previews and motion. Make unsupported choices visibly unavailable with a reason. Keep preview state separate from applied shell settings.
3. Replace the single rounded rectangle assumption in Model.cs and Island.xaml.cs with one outline shared by drawing and input. Support an edge-attached silhouette with concave shoulders and a floating capsule with adjustable gap. Add overall scale, expanded scale, corner rounding and fixed-width digits. Preserve existing placements on upgrade. Offer a centered attached preset.
4. Recompose the expanded card around a panel rail, artwork with source badge, title and artist, transport, timeline and volume. Provide plain and artwork-tinted treatments, simple and wave progress, and a compact playback strip. Test a shallower expanded preset alongside the current 384 × 220 DIP card. Keep the timer reachable on its own panel.

**Exit** — Switching shape, scale or bar edge updates the preview immediately. No Windows taskbar changes. Compare idle, compact, expanded and HUD at 100% and 150% with long titles, missing art, paused music and keyboard interaction. Shoulder cutouts pass clicks through.

### Phase 6 · Working companion taskbar

1. Add a separate bar host per enabled monitor. Keep native Windows controls accessible. Support bottom, left and right, attached and floating, one or all displays, primary-only tray area and same-edge island avoidance. Adapt the width to content and provide overflow before clipping. Anchor to available space when Explorer occupies the chosen edge.
2. Track eligible application windows by stable identity. Separate shared pins from per-monitor running groups. Support screen-local, all-app and Windows-following modes where detectable. Click to activate, group chooser for multiple windows, label and cycle when previews are disabled. Register thumbnails on hover and release on dismissal, closure, lock or display loss.
3. Add Start, pinned and running apps, optional song, timer, battery percentage, clock/date, sound, network and notification entry points. Include Minimal and up to three widget slots. Use existing providers. Route unavailable tray functions to Windows and describe any limitations.
4. Model hidden, revealing, visible, held and hiding states. Separate auto-hide, hide under maximized windows and fullscreen rules. Reclaim any reserved space in auto-hide mode. Add slow, normal, fast and instant reveal. Handle edge dwell, pointer exit, menus, drag across displays, focus and Escape.

**Exit** — App launch, grouping, close, activation, hover preview, overflow and visibility survive Explorer restart, DPI change and monitor removal. Verify there is no invisible strip blocking input or double reservation. Disabling the bar leaves the Phase 4 island usable.

### Phase 7 · Liquid Glass and Acrylic

1. Implement Solid, Acrylic and Glass as independent surface options shared by island, bar, flyouts and widgets. Provide blur strength with a 50% preview and a separate accent. Keep text, art and icons in a sharp foreground layer. High contrast forces a legible solid surface.
2. Prototype a GPU backdrop on a synthetic moving grid. Compare the existing WPF host with a composition-backed surface. Evaluate bounded live sampling only with permission and a feedback-free source. Clip edge-weighted displacement, blur, tint and a fine rim to the animated outline. Do not persist backdrop pixels. Release resources on hide, session lock or device loss.
3. Show requested and active material in settings. Fall back to Acrylic then Solid for unsupported devices, denied access, capture recursion, remote sessions or power restrictions. Verify recording behavior visibly and document limitations. Defer metallic and seasonal themes until the core materials pass.

**Exit** — In a moving checkerboard test, Acrylic softens straight lines and Glass visibly bends them near the edge. Text stays sharp, the exterior remains unchanged and there is no recursive image. Test against light, dark and busy backgrounds. If only synthetic distortion works, label Glass experimental and ship the verified fallbacks.

### Phase 8 · Motion and interaction

| Interaction | Implementation and acceptance |
|---|---|
| Island morph | Compare 150 and 180 ms dwell independently of 220 ms open and 160 ms close. Anchor to the selected edge. Retarget mid-flight without a jump. Keep artwork stable and reveal controls only when they fit. |
| Tray and app row | Reflow around the center as overflow opens. Use a continuous distance-based dock scale with a 140% example. Neighbors make space. Hover must stay on the intended icon. |
| Liquid Opening | Grow an OpenNotch menu from the invoking button through a narrow connection into the final rounded panel. Reverse on dismissal. Test Start-style preview, overflow and context menus on all three edges. Use ordinary system motion for OS-owned surfaces. |
| Media | Smooth the playhead from provider timestamps, flatten the wave on pause, stop decorative work when hidden and honor seek capture. |
| Settings | Separate Relaxed / Normal / Quick from bar hide speed. Test Quick at two thirds of normal duration. Support refresh-paced, battery-balanced and power-saving policies. Windows or user reduced motion disables stretch, bounce, pulse and magnification and makes reveal instant. |

**Exit** — Replay the [study frame sequence](NotchPixel-UI-study.md) with synthetic data. Save start, midpoint, reversal and finish frames for each edge. Verify stable anchors, uninterrupted keyboard focus, aligned hit regions and zero animation ticks at rest. Test at 60 and 120 Hz where available. The published clip supplies shape and sequence only.

### Phase 9 · Optional replacement and Liquid Minimize

**0.9 pilot.** [Implementation, desktop checks and remaining release gates](../preview/phase9.md). Keep the replacement trial opt-in and Liquid Minimize confined to the sample until the exit criteria below are met.

1. In an isolated Windows test account, verify work-area reservation, shell access, notification area, Start, system flyouts and keyboard reachability. Keep the companion mode available. Defer a custom Start menu, global shortcuts and Alt+Tab until their interactions can be validated independently.
2. Require an explicit trial with timed rollback before persisting replacement. Record original bar state and owned changes before applying them. Provide an independent recovery path and a restore command. Restore only owned changes on cancellation, disable, exit, crash, Explorer restart, session end, upgrade or uninstall. Reconcile interrupted runs before showing the island. Avoid competing with another active replacement.
3. Prototype Liquid Minimize on an app-owned sample window. Animate toward the matching icon and reverse on restore. Test grouped apps, moving targets and missing icons. Evaluate external windows separately with supported OS facilities. Preserve native behavior whenever reliable targeting, accessibility or cancellation cannot be guaranteed.

**Exit** — Force termination at each trial step and verify normal Windows access returns without relying on OpenNotch's own tray. Repeat with hot unplug, changed shell preferences and failed upgrades. Block replacement if recovery or essential tray access fails. Ship window animation independently only if there are no duplicate transitions, stale previews or focus changes.

### Provider details

- **Media.** Subscribe to session changes, metadata, timeline and playback events. Cache only the latest small artwork per session. Interpolate position from the last known timestamp while playing. Resync on seek or playback rate change. Disable actions the source does not advertise.
- **Audio.** Follow the default playback endpoint and unsubscribe before reconnecting. Use the endpoint callback to reconcile slider changes. Prevent a feedback loop when our own slider generates a system event. Leave the OS volume flyout intact.
- **Timer.** Persist a target instant and phase. Drive the visible countdown from elapsed time. On wake, resolve a missed deadline once. Persist settings as versioned, atomically replaced JSON under local app data. Keep a last-known-good copy.
- **Privacy.** Default clipboard, notification content, capture, network services and telemetry to off. Honor clipboard history exclusion markers. Clear ephemeral previews on lock. Avoid logging paths, titles, message text or audio. Make each optional integration removable without disabling the overlay.

## 5. Release matrix

These are proposed targets for our app. The observed NotchPixel working set is only a comparison point.

| Test | Method and pass condition |
|---|---|
| Focus and input | Use two unrelated apps with controls beneath the overlay. Perform 100 open/close cycles, including fast reversals and slider cancellation. Zero unintended activations or blocked clicks outside the shape. |
| Displays | Test 100%, 125%, 150%, 200%, negative coordinates, portrait, taskbar auto-hide and hot unplug. No clipped controls. Anchor error within two physical pixels after settling. |
| Responsiveness | Record timestamped input, reducer commit and presentation. Target p95 first visual response below 50 ms after deliberate activation. At 60 Hz target p95 frame work below 16.7 ms. |
| Idle and memory | Release build, debugger detached. Measure after five minutes of warm-up over ten idle minutes. Target below 0.5% total machine CPU and 120 MiB working set for the base feature set. Separate WebView and capture measurements. |
| Reliability | Eight-hour soak plus 1,000 expand/collapse cycles. Track private bytes, GDI/USER handles, subscriptions and GPU memory. Investigate continued growth after warm-up or more than 10% retained growth after settling. |
| Accessibility | Keyboard-only operation, Narrator, high contrast, text scaling, reduced motion and no reliance on color alone. Expose play status and timer completion without announcing every animation frame. |
| Failure recovery | Deny permissions, stop the media source, disconnect audio, lock/unlock, change display topology and simulate renderer loss. No hanging invisible window or inaccessible quit action. |

## 6. What to validate next

**Phase 5 review.** Capture a side-by-side design sheet with synthetic data for the settings preview, attached and floating islands, compact and expanded playback, and the three bar edges. Record viewport, DPI, selected material and motion policy. Review geometry before spending time on shaders.

**Performance through Phases 6–9.** Re-run the Phase 4 soak and package checks per phase. Keep the original base budget. Report incremental CPU, working set, private bytes, GPU memory and p95 presentation time separately for one and two bars, live previews, static Glass and moving Glass. Compare on AC and battery. Stop animation clocks when settled and redraw a live material only when its source or geometry changes. Verify resource release after 1,000 preview and flyout cycles.

1. On a clean test desktop, record only the overlay with synthetic media and timer events. Measure idle/compact/expanded visual bounds, activation threshold, hover delay and dismissal in frames. Repeat at two scale factors. Do not infer these from the host rectangle.
2. Compare three interruptions in both directions — playback during a timer, a volume burst while expanded, and fullscreen during playback. Decide which behaviors users actually prefer before locking the priority table.
3. With an appropriate local recording, measure menu opening, window minimize and restore, dock falloff and reduced-motion behavior. Confirm disabled choices and active material separately. Keep unverified capabilities outside release promises.
4. Compare the prototype with the base pilot under the same workload. Retain a renderer only when it passes the visual, power, memory and recovery gates.

