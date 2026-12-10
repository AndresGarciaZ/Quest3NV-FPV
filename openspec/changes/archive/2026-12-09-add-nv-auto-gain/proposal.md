# Proposal

## Why

Today the wearer sets sensor gain and exposure by hand. Walking from a lit area into an unlit room leaves the
image black until they adjust both. The camera's own auto exposure does brighten the image, but it has no limits:
in the OBS test (2026-12-06: gain 245, auto exposure on, low-light compensation on) it stretched the shutter so far
that the image smeared and lagged. We need auto brightness that **stays inside limits the wearer sets**, plus an
opt-in way to trade frame rate for light. These are the main things this build is meant to test.

## What Changes

- **Auto gain.** A software loop keeps the image at a target brightness. It raises exposure first (up to the
  exposure limit) and then gain (up to the gain limit), and lowers them in reverse order. It changes things smoothly,
  with a dead band so the image doesn't pump. It can be switched on and off. Manual control still works when it is
  off.
- **Wearer-set limits.** A maximum gain and a maximum exposure, adjustable in the headset and saved. Auto gain never
  goes past them. Manual stepping never goes past them either.
- **Low-light compensation (dim compensation)** is a manual toggle and **off by default**. It is the UVC "AE
  priority" control, which Windows and OBS label "Low light compensation". When it is on, exposure may run longer
  than one frame, up to a separate dim-exposure limit, so the frame rate drops. When it is off, the frame rate stays
  constant (the existing rule).
- **20 fps frame-rate option** next to the default 30 fps. At 20 fps the one-frame exposure ceiling rises from
  33.3 ms to 50 ms. Switching restarts the stream, and the choice is saved.
- The **HUD** shows: AUTO or MAN, the brightness target, the gain and exposure limits, DIM when low-light
  compensation is on, and the actual fps.
- **Overlay position calibration.** Holding the right grip and moving the right stick shifts the image left/right
  and up/down (as an angle, in 0.1° steps, at most ±10°). This corrects a camera mount that isn't aimed exactly
  along the view. The offset is saved, and right grip + right stick click resets it. It complements the existing
  left grip FOV trim.
- The OBS "max dim-light" values are kept in the project notes as a reference. They are not applied automatically.

## Capabilities

### New Capabilities
- `nv-exposure`: how the night-vision image's brightness is controlled: auto gain, the wearer's gain and exposure
  limits, the low-light-compensation toggle, and the frame-rate choice (30 or 20 fps).
- `nv-view-alignment`: where the image sits in view and how big it is: the 1:1 FOV size trim (exists, now
  specified) and the new left/right and up/down position offset for calibrating the camera mount.

### Modified Capabilities
<!-- None: no specs exist yet in openspec/specs/. -->

## Impact

- `android/nvuvc`: native and Kotlin setter for UVC AE priority. Mode selection gains the fps preference with a
  fallback when the camera doesn't offer 1080p20. The exposure clamp depends on the dim-compensation state. JUnit
  tests.
- `unity/NVViewer/Assets/NV`: pure C# auto-gain controller (EditMode tests); luma sampling from the texture's CPU
  buffer that already exists; new controller mappings; PlayerPrefs keys; HUD lines.
- No new dependency. The USB bandwidth stays the same or less (20 fps is two thirds of the 30 fps traffic).
- **Hardware:** no new hardware. The existing IMX585 camera on the Quest 3 is enough. The device tests need a dark
  room.

## Out of scope

- Applying the other OBS processing-unit values (brightness, contrast, sharpness, gamma, backlight compensation,
  white balance) as a preset. They are recorded only.
- Hardware auto exposure tuning, and per-region (spot or centre-weighted) metering beyond a simple centre-weighted
  mean.
- 60 fps or any decoder change (hardware MJPEG decode stays a separate later item).
- The thermal camera (`add-thermal-camera`).
