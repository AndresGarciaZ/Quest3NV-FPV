# Proposal

## Why

Three things came up while using the viewer in the headset (2026-12-09):

1. **Uncompressed video never worked on Quest 3.** YUY2 frames arrived almost empty, so the viewer was stuck on
   MJPEG, which costs a ~20 ms JPEG decode per frame and caps the useful rate at 30 fps. The cause was found with
   packet-level logging: libuvc picks the camera's largest isochronous setting (49 152 B per 125 µs: 16-packet
   bursts × 3), and the Quest 3's USB host controller cannot receive bursts that big. Settings up to 24 576 B
   (8-packet bursts × 3) stream complete frames.
2. The **Invert** button was not used, while switching between "sharp 1080p MJPEG" and "low-latency 720p YUY2" is
   wanted in the field.
3. The black surround hides the room. For a general NV / thermal **AR** viewer the Quest's own passthrough should
   fill the area around the picture, and be easy to dim or turn off for real darkness.

Two wearer-comfort items made in the same session are recorded here too: a 180° picture rotation toggle (camera
mounted upside down) and a controls lock tied to the HUD (no accidental changes in the dark).

## What Changes

- **USB bandwidth rule (nvuvc / libuvc patch):** choose the smallest isochronous setting that covers the mode's real
  data rate (frame bytes × fps, +25 %), never above 24 576 B per interval on Android. Measured: 720p60 and 1080p30
  YUY2 stream complete frames with 0 drops; 1080p60 YUY2 does not fit and is not offered by the viewer. Overridable on
  the headset with `debug.nvuvc.maxbpi` / `debug.nvuvc.alt` system properties for experiments.
- **Video mode toggle:** X switches between 1920×1080 MJPEG and 1280×720 YUY2 at the current frame rate. Saved.
  Mode choice keeps the format at the nearest frame rate before falling back to MJPEG.
- **Passthrough background:** the Quest passthrough is shown around the NV picture (never over it). Left trigger +
  left stick ↑/↓ sets its opacity 0–1; left trigger + left stick click turns it off / back on. Saved, default on.
- **Frame-rate choice** is now 30 → 20 → 10 fps (the 10 fps step existed in code but not in the spec).
- **Position offset** range widened to ±180° yaw / ±90° pitch (free placement), as already built.
- **180° rotation** toggle (left grip + left stick click), saved, default on.
- **Controls lock:** with the HUD hidden (A), every control except A and Menu is ignored.
- Invert is removed from the controls.

## Capabilities

### New Capabilities
- `nv-capture`: which video modes the NV camera streams in and how the USB transfer is sized so frames arrive complete.
- `view-background`: what the wearer sees around the picture (passthrough or black).
- `nv-controls`: controller-wide behaviour that is not tied to one feature (the controls lock).

### Modified Capabilities
- `nv-exposure`: frame-rate choice becomes 30, 20 or 10 fps.
- `nv-view-alignment`: wider position offset range; new 180° rotation.

## Impact

- `android/nvuvc`: `setVideoMode`, format-aware `chooseMode` (JUnit), libuvc `stream.c` alt-setting rule and
  diagnostics (kept as `patches/libuvc-quest3-iso-alt.patch` because libuvc is a git submodule).
- `unity/NVViewer`: `NvPassthrough` (OVRPassthroughLayer underlay, transparent camera clear), controls, settings,
  HUD, `NvBuild` sets the Meta project config "Passthrough Support" so the manifest declares
  `com.oculus.feature.PASSTHROUGH`. EditMode tests.
- USB: YUY2 720p60 ≈ 110 MB/s, 1080p30 ≈ 124 MB/s on the SuperSpeed link; MJPEG unchanged.
- **Hardware:** none new. A USB 3 (SuperSpeed) cable is required for YUY2; on a USB 2 link only 720p10 YUY2 exists.

## Out of scope

- 1080p60 uncompressed (needs a burst size the Quest can't receive).
- Hardware MJPEG decode, latency measurement (viewer plan Task 7).
- Passthrough colour/brightness styling beyond opacity; passthrough camera access (raw camera API).
- Thermal camera (`add-thermal-camera`).
