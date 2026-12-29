# OpenNotch design study · NotchPixel 0.5.145.0

[Return to the build plan](NotchPixel-build-plan.md)

The largest gap in OpenNotch 0.4 is the absence of a configurable taskbar. The next two are the shape and material of the island and how the contents move as it opens. Treat **Glass**, **Liquid Opening** and **Liquid Minimize** as independent controls. A black taskbar can still have animated flyouts. A glass island should remain glass with motion disabled.

## How to read the evidence

- **Live** means the Windows accessibility tree of the installed settings window. I navigated the pages and returned to General. No preferences were changed. Several switches exposed descriptions without a readable checked state. Values below are displayed examples, with no assumption about factory defaults.
- **Visual** means the publisher's images and video linked beside each observation. Local capture returned wallpaper in place of the UI. Published views can differ from this build. Settings structure is verified locally, while local colors, spacing, frame cadence and the appearance of disabled controls remain unverified.
- **REA** identifies resources and possible platform capabilities. It cannot establish the path exercised for a specific effect. **Design** describes proposed OpenNotch behavior. All dimensions from media are pixels in that asset.

## Settings structure · live

Version and Close sit above search and a persistent navigation list. A scrollable detail pane groups rows under section headings. A short label carries the action, secondary text explains consequences, and related controls expose choices or a number with units. The 15 destinations in order are General, Accessibility, Appearance, Island, Taskbar, Panels, Widgets, Wallpaper, Calls, Streaming, Gaming, AI agents, Tools, Keys and About.

**Design.** Keep Playback and System. Give Taskbar, Island, Appearance and Accessibility their own searchable pages. Put a live synthetic preview above each page, keep the master switch visible while scrolling and explain disabled dependencies inline. Preview changing placement or shell mode before applying it. Provide per-page reset, keyboard navigation and a way to restore Windows from the tray even when the bar is hidden.

## Taskbar · live control inventory

| Group | Choices and behavior described by the installed app | OpenNotch decision |
|---|---|---|
| Ownership | Optional Windows taskbar replacement. Restore on disable or exit. Separate options concern hiding the Windows bar and side placement. | Preview locally, then offer an additive bar. Gate replacement separately behind recovery tests. |
| Shape and location | Attached Notch or floating Island. Bottom, left or right. If both surfaces share a side, the island occupies the top and the bar sits below. | Use one layout calculation for collision, clipping and pointer targets. |
| Screens | Optional bar on each display. Tray on primary only. Own screen shares pins but filters running windows and targets launches to that screen. As Windows and All apps are alternatives. | Start with one display, add filtering by window monitor. Explain any limitations on where external apps launch. |
| Visibility | Auto-hide on leave, reveal by pushing against the edge, reclaim the work area. Independently hide under maximized apps. A persistent bar can reserve space. | Test maximized and fullscreen independently. Keep open during menus, pointer capture and keyboard use. |
| Motion | Hide speed Slow / Normal / Fast / Off. Reduced motion makes the transition immediate. Dock magnification grows nearby icons and moves neighbors. Dock size read 140%. | Give reveal speed and magnification separate controls. Keep the hovered target stable as neighbors move. |
| Contents | Minimal leaves Start and apps. Other items include song and artwork, timer or stopwatch, network, sound, battery and percent, two-line clock and date, notifications. | Keep item choices when temporarily switching to Minimal. Collapse low-priority items into overflow on narrow screens. |
| App windows | Hover shows live thumbnails with titles and close actions. Click activates. Groups open a chooser. With previews off, show a label and cycle windows on click. | Handle closing, minimized and unavailable windows. Use a text fallback and an explicit close button. |
| Start and keys | Optional Start with pins, app list, search, power and context pinning. Optional Windows key handling, Win+1 through Win+0 and input language switching. | Start with normal system entry points. Defer global key reassignment and a custom launcher. |
| Tray | Show all icons or respect Windows visibility choices with an overflow arrow. | Validate available integration first. Keep the system tray reachable when any essential item cannot be represented. |
| Widgets | Up to three slots between apps and tray. Full song displaces the small song item. Transport, lyrics, seek and wheel volume are described. Other examples include storage, device battery, microphone, Recycle Bin and service activity. | First supply playback, timer and battery using existing providers. Prevent duplicate song controls. Defer account-backed items. |
| Liquid Opening | Start, overflow and menus emerge from the particular button that invoked them. | Prototype on OpenNotch-owned flyouts. Transform the origin for side bars. |
| Liquid Minimize | Window flows toward its own app icon. Restore reverses the path. | Independent feasibility study. Keep native minimize and restore available. |
| Switcher | Optional Alt+Tab with Ring, Fan and Flip 3D choices shown disabled during inspection. Alt release commits, Escape cancels, games excluded. | Defer. No evidence that each choice was usable in this session. |

### What fits on the bar · visual

In the [taskbar image](https://notchpixel.com/assets/press/notchpixel-24-taskbar.jpg), the black surface occupies approximately x=531–1069 and y=842–900 of a 1600 × 900 frame. It hugs the bottom center, has a fine edge and flares into the screen boundary. Start and the first two apps are about 55 px apart center to center. The hovered icon sits on a rounded gray plate. Its label clears the bar by about 10 px. A narrow separator marks the transition to media. The two clock lines share one column.

    [Start] [pins and running apps] │ [cover, pause] [overflow] [network, audio] [time/date] [bell]

The [published taskbar walkthrough](https://notchpixel.com/features/taskbar-replacement-for-windows) shows the purpose of the spacing. Inspect the [video](https://notchpixel.com/assets/video/taskbar.mp4?v=bba34b19f3) around 2.5 s for Start, 5 s for the app label, 7.5 s for the song label, 10–13 s for tray expansion, 15 s for the date and 17.5 s for a right-side system flyout. Content changes the width of the entire surface. Reserve only the visible interactive area for input.

## Island, material and playback

**Live geometry.** Appearance separates edge-attached shoulders from a floating pill. The disabled gap read 6 px. Overall size, expanded size and corner rounding each read 100%. Text scales with the layout. Font choices include Geist, Inter, Roboto, Noto Sans, Manrope and Nunito, plus fixed-width digits. The idle face is configurable. The closed song can show cover, title, artist if space permits and a pixel or smooth visualizer.

**Live positioning.** Top left, center or right and left or right vertical edges are exposed. Side panels open inward. An obstructed shared edge can fall back to the top. Disabled fields displayed 24 px edge margin and 50% side height. Users can choose primary, one display or all displays with recovery when a display returns. Hidden-until-hover can still show event feedback. General offers a slim mode under maximized windows to protect browser tabs. Island includes reverse scrolling and hover delay.

**Live surfaces.** Black, OLED black, white and graphite are solid choices. Glass describes bending and softening the live backdrop. Acrylic describes conventional blur. Chroma and Chroma black are metallic treatments. Other choices include Rosé, Lavender, Peach, Sakura, Candy glass and Christmas. Glass and Candy glass expose blur strength, shown at 50%, extending to drawers and widgets. There are 13 accent choices for levels, playback and visualizers. Music can use album-derived streaks or a plain background. Progress styles include a wave that flattens on pause, pixels with a bright head, a comet with sparks, song-shaped bars, simple and hearts.

**Visual composition.** The [Liquid Glass image](https://notchpixel.com/assets/press/notchpixel-01-liquid-glass.jpg) is a close-up. The dark translucent card meets the top edge, with a fine pale contour around curved lower corners. Background bands change direction and soften inside the boundary. The rainbow also exists outside the card, so it does not establish a built-in rainbow gradient. Icons, text and artwork stay sharp.

| Layer, back to front | OpenNotch implementation target |
|---|---|
| Backdrop | Use synthetic stripes initially. Sample a bounded area with padding for displacement and blur. Displace more near the rim, soften behind text and clip to the current silhouette. |
| Surface | Apply a dark contrast tint, restrained edge highlight and optional artwork color. Separate blur amount from distortion. Keep foreground opacity independent. |
| Navigation | A quiet icon rail with a bright selected glyph and short marker. Separate the palette action from panel navigation. Supply names and keyboard focus indicators. |
| Media | Rounded square art, small overlapping source badge, strong title above a quieter accent artist. Group previous, prominent pause and next opposite the text. Truncate metadata before shrinking transport targets. |
| Timeline | Wide played waveform, contrasting playhead and subdued remaining track. Put elapsed and remaining times at opposite ends below it with compact volume between. Keep an accessible range control under the custom drawing. |

**Capture limits.** The installed help distinguishes screenshots from streaming and mentions simpler glass or black output with some recorders. I did not test recorder compatibility. For OpenNotch, show the active material and any fallback reason. Require explicit permission for live sampling, avoid storing frames, stop on lock and never silently change recording visibility. If the island feeds back into the sample, fall back to Acrylic or Solid. A translucent fill alone does not meet the Glass criterion.

## Motion · frame observations and controls

The [30 fps demo](https://notchpixel.com/assets/video/taskbar.mp4?v=bba34b19f3) is edited. These approximate dark silhouette bounds come from decoded 1400 × 700 frames. I thresholded RGB channels below 22, tracked the central runs in the bottom 45 rows for the bar and sampled the top 19-row band and central 300 columns for the island. Foreground glyphs break runs. Ignore isolated background runs, camera pans and individual pixel differences. Frame spacing is about 33 ms.

| Demo time | Observable change | Design implication |
|---|---|---|
| 11.33 → 11.63 → 11.83 → 12.50 s | Taskbar spans roughly 429 → 523 → 609 → 609 px. Its center stays near x=700. | Expand both ends as overflow enters. Keep the pointer path to overflow open while the row reflows. |
| 23.03 → 23.10 → 23.17 s | Compact top strip roughly 249 × 35 grows to 306 × 65 then 354 × 116. | Keep the upper boundary fixed. Animate width and depth together. |
| 23.20 → 23.27 → 23.47 s | Roughly 391 × 156, 400 × 166, then 398 × 165. | Most growth occurs in about 0.2 s. The final difference is too small to identify a spring or infer exact easing. |

**Live motion controls.** Hover delay read 150 ms with longer delays described for browser tabs and games. Relaxed, Normal and Quick affect island and taskbar motion, with Quick described as about a third shorter. Hide speed is separate. Fluid follows refresh, Balanced limits on battery and Battery saver targets below 60 fps. Static scenes should stop drawing. Accessibility adds text scale, high contrast, reduced motion following Windows, suppression of bounce and pulse, and an option for longer notices.

**Design.** Keep OpenNotch's current 180 ms dwell, 220 ms open and 160 ms close as comparison presets. Test 150 ms dwell separately from travel time. Drive shape, hit mask and content opacity from one elapsed-time model. Introduce the detailed card as room becomes available, keep artwork anchored, and reverse from the currently painted geometry. Test reduced motion with no magnification, stretching, pulse or bounce. The demo establishes expansion, while the exact menu deformation and minimize trajectory remain unmeasured.

## REA cross-check

- Managed native boundaries, record `ev_e6955152bedcd6722801ef6fcdda5b7135a07c939f76c0e199d657f80a6e4d83`. Among 659 declarations across 30 module references are SHAppBarMessage, the DWM thumbnail registration/update/release family, region operations, DCompositionCreateDevice2, DwmFlush, composition and display-affinity setters and waitable timers. These support investigating work-area reservation, live previews, shaped input and frame scheduling. They do not establish the active capture or rendering technique.
- Managed artifact, record `ev_e5306fe892b86963b8b65dc82a5de92e233b88c43bfc320caf1b34d87a0649e4`. The English localization resource and chroma.ps and chromablack.ps resources are present. Their names give no evidence of the Glass shader formula.
- Recovery metadata includes TaskbarPutBack reasons for disabling, quitting, session end, a prior run and package changes. Use these as failure cases. No recovery operation was triggered on this computer.
