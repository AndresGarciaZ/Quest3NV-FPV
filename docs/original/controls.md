> **This describes the original Quest NV 0.4.0, not the FPV edition.** Controls, video modes, downloads and version
> numbers differ. For the FPV edition see the [main README](../../README.md).

# NVViewer controls (Quest 3 Touch controllers)

Source of truth: `unity/NVViewer/Assets/NV/Scripts/NvControls.cs` (mapping),
`NvControlsLogic.cs` (step sizes and limits), `NvSettings.cs` (saved values and defaults).
Update this file when you change any of them.

## Quick reference

| Input | Does |
|---|---|
| **Right stick ↑/↓** | MAN: sensor gain · AUTO: brightness target |
| **Right stick ←/→** | MAN: exposure · AUTO: nothing |
| **Right GRIP + right stick** | Move the image (mount calibration) |
| **Right GRIP + right stick click** | Reset image position to centre |
| **Right TRIGGER + right stick ↑/↓** | Gain limit |
| **Right TRIGGER + right stick ←/→** | Exposure limit |
| **Left stick ↑/↓** | Digital gain (display brightness) |
| **Left stick ←/→** | Gamma (shadow lift) |
| **Left GRIP + left stick** | FOV trim (1:1 image size) |
| **Left stick click** | Frame rate 30 → 20 → 10 fps |
| **Left GRIP + left stick click** | Rotate the picture 180° |
| **Left TRIGGER + left stick ↑/↓** | Passthrough opacity (0 = off … 1) around the picture |
| **Left TRIGGER + left stick click** | Passthrough off / back to the last opacity |
| **Right stick click** | Low-light compensation on/off |
| **X** | Video mode: 1080p MJPEG ⇄ 720p YUY2 (same frame rate) |
| **A** | HUD on/off, also unlocks/locks all other controls |
| **B** | Auto gain on/off |
| **Y** | Noise filter (software 2×2 binning) on/off |
| **Menu** (left ☰) | Save settings |

Modifiers take priority in this order. **Right stick:** grip, then trigger, then the AUTO/MAN
meaning. **Left stick:** grip, then trigger, then the normal meaning. Hold only one modifier at a time.

## How sticks behave

- A stick counts once it's pushed past 60 % of its travel.
- **Hold to repeat:** the first step happens at once, the next after 0.4 s, then one every 0.08 s.
- Every value **stops at its ends**, so holding a stick never wraps from max to min. In the
  dark that would mean a sudden flash or blackout.

## Details

### Camera (right stick, no modifier)

| Mode | ↑/↓ | ←/→ |
|---|---|---|
| **MAN** (auto gain off) | Sensor gain. Each step is about 1 % of the camera's range, never finer than the camera accepts. Can't go above the gain limit. | Exposure, in steps of 0.1 · 0.2 · 0.5 · 1 · 2 · 4 · 8 · 16.6 · 33.3 · 50 · 66.6 · 100 · 200 ms. Can't go above the exposure limit. |
| **AUTO** (auto gain on) | Brightness target, 0.10 to 0.80 in steps of 0.05 (default 0.35) | — |

### Limits (right TRIGGER + right stick)

These are the most auto gain, and your own manual changes, are allowed to use.

- **↑/↓ gain limit:** 5 % of the camera's range per step. Unset means the camera's maximum.
- **←/→ exposure limit:** 1 · 2 · 4 · 8 · 16.6 · 33.3 · 50 · 66.6 · 100 · 200 ms, never above
  the hard limit. The hard limit is one frame time (33.3 ms at 30 fps, 50 ms at 20 fps, 100 ms at 10 fps). With
  low-light compensation on, it's 200 ms.
- Lowering a limit takes effect on the camera at once.

### Image position (right GRIP + right stick)

- Moves the image 0.1° per step. Stick right moves it right, stick up moves it up.
- No small limit: the image can go anywhere in your view, up to ±180° left/right and ±90°
  up/down (past ±90° it would turn upside down).
- Use this to line the picture up with the real world when the camera isn't exactly parallel to
  your eyes, or to park it somewhere else in your view.
- To reset to 0°/0°, hold right GRIP and click the right stick.

### Display (left stick, no modifier)

These change only how the picture is drawn, not the camera, so they don't change the frame rate or the noise.

- **↑/↓ digital gain:** ×1.1 per step (÷1.1 down), from 1 to 16.
- **←/→ gamma:** 0.05 per step, from 0.2 to 3. Right lifts the shadows (lower exponent), left deepens them.

### FOV trim (left GRIP + left stick)

- **←/→** horizontal FOV, **↑/↓** vertical FOV, 0.1° per step, from 10° to 110°.
- The defaults are 38.52° × 22.35°, worked out from the sensor and lens. Trim until an
  object looks the same size through the viewer as it does in real life.

### Buttons

- **B: auto gain.** When you switch it on, it starts from the current picture, so there's no jump. Default: off.
- **Right stick click: low-light compensation** (UVC AE priority). Lets exposure go past one frame, up to
  200 ms, so the frame rate **drops** in the dark. Default: off. Turning it off brings the
  exposure limit back to one frame at once.
- **Left stick click: 30 → 20 → 10 → 30 fps.** Restarts the camera stream, so the picture blanks briefly.
  At 20 fps, exposure can go up to 50 ms; at 10 fps, 100 ms. An exposure limit set at "one frame"
  follows the new frame time.
- **A: HUD and controls lock.** HUD visible = controls work. HUD hidden = everything is locked
  except **A** (show the HUD again to unlock) and **Menu** (save), so a bumped stick or button
  in the dark can't change the picture. The HUD is always on when the app starts.
- **HUD contents.** Three lines of dim red text below the image, showing camera state, fps,
  exposure, gain, display settings, video mode, the last control used, AUTO/MAN, limits, DIM, fps and offset.
- **X: video mode.** Switches between **1920×1080 MJPEG** and **1280×720 YUY2** at the current frame rate,
  restarting the stream (the picture blanks for about a second). YUY2 is uncompressed: no JPEG decode, so less
  latency and CPU, but 720p. 1080p YUY2 at 60 fps doesn't fit the Quest's USB bandwidth (see README "USB bandwidth"),
  so the YUY2 mode is 720p. If the camera lacks 720p YUY2 at the chosen rate it uses the nearest one
  (on a USB 2 link only 10 fps, so it falls back to 720p MJPEG). The HUD shows `1080p MJPEG` / `720p YUY2`,
  and line 1 shows the mode actually streaming. Default: 1080p MJPEG. Invert was removed.
- **Y: noise filter** (software binning). Averages neighbouring camera pixels in the shader:
  random noise drops about 2.7×, and the picture gets very slightly softer. It changes only
  the display, not the camera, so exposure, frame rate and auto gain are unaffected. HUD shows
  `BIN`. Default: off.
- **Left TRIGGER + left stick: passthrough.** The Quest's own camera view fills the area around the
  NV picture (the NV picture always stays on top). ↑/↓ changes its opacity in 0.1 steps from 0 (off)
  to 1; click the left stick (trigger held) to switch it off and back to the last opacity. Off also
  pauses the passthrough cameras and keeps the display dark for night use. HUD shows `PT 0.7` /
  `PT off` (`PT n/a` if the headset can't). Default: 1 (on). In real darkness passthrough is dim and grainy.
- **Left GRIP + left stick click: rotate 180°.** Turns the picture upside down or back, at once,
  without restarting the camera. Default: on, because the camera sits upside down in the Quest 3
  mount. Saved like the other settings.
- **Menu: save.** Settings also save themselves when the app pauses, for example when you take the headset off.

## Saved settings and defaults

Everything above is saved in PlayerPrefs and loaded at startup. When the camera (re)connects,
the saved exposure, gain, frame rate and low-light setting are sent to it again.

| Setting | Default |
|---|---|
| Auto gain | off |
| Brightness target | 0.35 |
| Low-light compensation | off |
| Frame rate | 30 fps |
| Gain / exposure limit | camera max / one frame |
| Video mode | 1080p MJPEG |
| Digital gain / gamma / noise filter | 1 / 1 / off |
| FOV | 38.52° × 22.35° |
| Image position | 0° / 0° |
| 180° rotation | on (the camera sits upside down in the mount) |
| Passthrough | on, opacity 1 |

## Not on the controller

- **Camera permission:** Settings → Privacy & Safety → App Permissions → Connected Cameras.
