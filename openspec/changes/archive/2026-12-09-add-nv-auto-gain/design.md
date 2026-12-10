# Design

## Context

- **Capture path today:** the IMX585 sends 1920×1080 MJPEG at 30 fps. libuvc receives it and AImageDecoder
  (≈20 ms) decodes it to Y. The frame goes into FrameSlot, then a direct ByteBuffer copies it into the Unity R8
  texture's CPU array, and `Apply()` uploads it.
- **Exposure and gain today:**
  - Exposure is in UVC units (100 µs). `NvCamera` clamps it to one frame time (`ExposureLadder.maxFor(fps)` = 333 at
    30 fps).
  - Gain is set in camera units within `gainRange()`, using steps of ~1% of the range.
  - AE mode is manual.
- **Camera controls:** the camera advertises AE priority (camera-terminal bit 3 of `0x262a7e`). libuvc has
  `uvc_set_ae_priority()`.
- **Mode selection:** `NvCamera.chooseMode()` picks the mode in this order: exact match, then the same size and fps
  in MJPEG, then 720p, then the first mode. There is no "nearest lower fps" step. The camera's list of 1080p MJPEG
  frame rates has not been recorded yet.
- **Placement:** the quad's size comes from `NvQuadSizer` (FOV and distance). It has no position offset.
- See proposal.md for the motivation.

## Goals / Non-Goals

**Goals:**
- Auto gain runs in Unity C# as a pure, EditMode-testable controller. It must not allocate on the frame path.
- Every limit is enforced in two places: the controller (for the wearer's limits) and `NvCamera` (the hard limits:
  one frame, or 200 ms when dim).
- The 30/20 fps choice reuses the existing stop/start path.

**Non-Goals:**
- Hardware AE tuning, histogram equalisation, and spot metering.
- Changing the MJPEG decoder.

## Decisions

### D1. Auto gain is done in software, in Unity, not by the camera's own AE
- UVC has no "maximum exposure" or "maximum gain" control for AE. The OBS test showed that the camera's AE alone
  smears.
- A software loop can honour the wearer's limits and the exposure-before-gain ordering.
- *Alternative:* camera AE plus a watchdog that clamps it. Rejected: the two loops would fight each other, and the
  camera AE does not touch gain.

### D2. Metering: centre-weighted mean luma from the texture's CPU array
- After `ReadLatest()` the frame is already in the `NativeArray<byte>` the texture uses. We sample a 64×36 grid
  (2304 bytes) over the whole frame, with the centre third counted twice. That costs ≈0.05 ms per frame, with no copy
  and no GPU readback.
- The metering is raw sensor luma, so shader digital gain, gamma and invert do not affect it.
- *Alternative:* a GPU mip-map average. Rejected: it needs an async readback and adds frames of latency.

### D3. The controller works in the log domain, with a single "brightness budget"
- Let `E` be exposure (100 µs) and `G` gain normalised so that 1 = the camera's minimum.
- The total light factor is `L = E × g(G)`. This assumes gain is roughly linear in the units the camera reports,
  which is checked on the headset in task 1.3. If it is not, the controller only needs the monotonic order, because
  it is a closed loop anyway.
- Each update computes `err = log2(target / mean)`:
  - If `|err| < 0.15` (about ±10%), it does nothing. This is the dead band.
  - Otherwise it moves by `step = clamp(err × 0.5, -0.5, +0.5)` stops. That is half the error, at most half a stop
    per update.
  - It spends the step on exposure first, up to `min(userExpLimit, hardExpLimit)`, and then on gain up to
    `userGainLimit`. When darkening it does the reverse.
- Updates run at most every 3 frames (100 ms at 30 fps), so the camera has time to apply the last change. UVC
  controls take effect in 1–2 frames.
- Clipping guard: if more than 5% of the samples are at 250 or above, `err` is forced to at most −0.5. This makes
  "stepping into light" recover quickly.
- Pure C# (`NvAutoGain.Update(mean, clippedFraction, state, limits) → new state`) with EditMode tests: dark ramp,
  bright ramp, dead band, limits, ordering, and clipping.
- *Alternative:* a PID with derivative. Rejected: a pure proportional step in log space with a dead band is enough
  at a 10 Hz update rate, and it is easier to reason about in the dark.

### D4. The wearer's limits live in Unity; the hard limits live in `NvCamera`
- **Unity side:** `gainLimit` and `expLimit` are in PlayerPrefs. They are clamped on load and whenever the mode or
  dim state changes.
- **`NvCamera` side:**
  - `setExposure100us` clamps to `hardMaxExposure()` = `maxFor(fps)` when dim is off, and 2000 (200 ms) when dim
    is on.
  - `setDimCompensation(on)` sets UVC AE priority (1 = the frame rate may vary).
  - Turning dim off also re-clamps the current exposure.
- Manual stepping uses the same min(user, hard) clamp, so the controller and the manual path cannot disagree.

### D5. Frame rate: a preferred fps plus a "nearest lower" fallback
- `chooseMode` gains a step after "exact": 1080p MJPEG at the highest fps that is ≤ the preferred fps.
- `NvCamera` exposes `restart(Mode)` (stop, then start), and the bridge passes the fps through.
- The fallback is JUnit-tested with mode lists that have 20, only 25/15, and only 30.

### D6. The overlay offset is an angular rotation of a pivot, not a translation of the quad
- The quad gets a parent pivot at the eye anchor. The offset is applied as a yaw/pitch rotation of the pivot:
  `localRotation = Euler(-pitch, yaw, 0)`.
- So a 1° offset means 1° of view at any distance, the quad stays perpendicular to the line of sight, and the HUD
  moves with it.
- The pure clamp/step logic goes in `NvControlsLogic.StepOffset` (EditMode-tested).
- *Alternative:* moving the quad in x/y in metres. Rejected: the result would depend on the distance, and the quad
  would be viewed obliquely.

### D7. Controller map (additions in bold)

| Input | Action |
|---|---|
| Right stick ↑/↓ | MAN: gain · **AUTO: brightness target** |
| Right stick ←/→ | MAN: exposure · AUTO: nothing |
| **Right grip + right stick** | **Overlay offset** (D6); **+ stick click = reset** |
| **Right trigger + right stick** | **↑/↓ gain limit, ←/→ exposure limit** |
| Left stick / left grip + left stick | Digital gain, gamma / FOV trim (unchanged) |
| **X** | **Auto gain on/off** |
| **Y** | **Low-light compensation on/off** |
| **Left stick click** | **30 ↔ 20 fps** (it is deliberately not on the right stick, to avoid accidental restarts) |
| A / B / Menu | HUD / invert / save (unchanged) |

- The HUD gets a third line: `AUTO tgt 0.35 · lim g 245 / e 33.3 ms · DIM · off +0.3°,-1.2°`.

### Latency and USB bandwidth
- **30 fps (default):** no change to the capture path. Metering costs about 0.05 ms per frame on the main thread.
  Control writes are about 1 ms over the control endpoint, at most 10 per second.
- **20 fps:**
  - USB payload falls to ⅔, about the same number of MJPEG bytes per frame.
  - Frame period goes from 33 to 50 ms, so the average display age rises by about 8 ms and the worst case by about
    17 ms.
  - Decode load falls.
- **Dim compensation on:** latency grows with the exposure (up to 200 ms, so 5 fps). That is the known cost the
  wearer opts into. USB bandwidth falls with the fps.

## Risks / Trade-offs

- **The camera ignores AE priority while AE mode is manual.** Some UVC firmwares only honour long exposures in
  aperture-priority mode. → Task 1.2 checks this on the headset. The fallback is to set AE mode to shutter-priority
  when dim is on, or to drop DIM and report it.
- **No 1080p20 MJPEG mode.** → D5 falls back to the nearest rate below 30, or stays at 30 and the HUD says so.
- **Gain is not linear, so the loop is slow or overshoots.** → A half-error step, a dead band and the 100 ms cadence
  keep it stable whatever the curve looks like. Tuning constants are kept in one place.
- **Metering includes a bright light in the corner.** → Centre weighting plus the clipping guard. A spot mode is
  out of scope.
- **PlayerPrefs saved by an older build** have no limit keys. → Missing keys fall back to the defaults in the spec.

## Migration Plan

- No data migration: new PlayerPrefs keys come with defaults.
- Rollback = revert the change's commits.

## Open Questions

- The camera's exact 1080p MJPEG frame-rate list and gain range. Task 1 records these. They only change constants
  and default values, not the approach.
