# Tasks

## 1. Camera facts (short spike)

- [x] 1.1 Make the native open path log every 1080p MJPEG frame rate the camera offers (one line). JUnit-test the formatter of the line. (on headset) Read it with `timeout 10 adb logcat -d -s nvuvc`, then record the list and the gain range (min/max/res) in the project notes.
- [x] 1.2 Add the native and Kotlin `setAePriority` (`uvc_set_ae_priority`) and `NvCamera.setDimCompensation(on)` with the hard exposure clamp from design D4 (one frame, or 2000 when dim is on, plus a re-clamp when dim turns off). JUnit tests for `hardMaxExposure(fps, dim)`. Verify with `./gradlew :nvuvc:testDebugUnitTest`.
- [x] 1.3 (on headset, darkness) In the sample app, set exposure 1000 (100 ms) with dim off and then with dim on, and check the fps in the health log. Expected: fps unchanged with dim off and about 10 fps with dim on. If dim has no effect, repeat with AE mode = shutter priority. Record the result and whether gain looks roughly linear (2× gain → about 2× mean).

## 2. Frame-rate choice in nvuvc

- [x] 2.1 Extend `chooseMode` with "1080p MJPEG at the highest fps ≤ preferred" (design D5). JUnit cases: 20 listed; only 25/15 listed (→ 15); only 30 listed (→ 30, plus a flag that the request wasn't met); the existing cases still pass. Verify with `./gradlew :nvuvc:testDebugUnitTest`.
- [x] 2.2 Add `NvCamera.restart(mode)` and `requestedFpsUnavailable()` for the HUD. Rebuild the AAR and copy it to `unity/NVViewer/Assets/Plugins/Android/`. Verify the unit tests pass and `./gradlew :nvuvc:assembleRelease` succeeds.
- [x] 2.3 Commit the task group.

## 3. Auto-gain controller (Unity, pure C#)

- [x] 3.1 Add `NvMetering.Measure(NativeArray<byte>, w, h)` → (centre-weighted mean, clipped fraction), using a 64×36 grid (design D2). EditMode tests: a flat 128 image → 128/0; a frame with a bright centre outweighs the corners; 6% clipped samples → 0.06. Verify with the Unity EditMode run of `NV.Tests`.
- [x] 3.2 Add `NvAutoGain` (design D3): dead band, half-error step capped at ±0.5 stop, exposure before gain when brightening and gain before exposure when darkening, the user limits, the clipping guard, and a 3-frame cadence. EditMode tests: a dark scene ramps exposure to its limit before raising gain; a bright scene lowers gain first; inside the dead band nothing changes; the limits are never exceeded; clipping forces darkening; and a simulated scene converges in ≤ 30 updates without oscillating. Verify with the EditMode run.
- [x] 3.3 Commit the task group.

## 4. Limits, toggles and controls (Unity)

- [x] 4.1 Add limit logic to `NvControlsLogic` (`StepLimit`, plus `ClampToLimits` when a limit is lowered or dim turns off) and `StepOffset` (0.1°, ±10°). EditMode tests for each, including "lowering the gain limit pulls the current gain down" and "dim off pulls the exposure limit back to one frame". Verify with the EditMode run.
- [x] 4.2 Add the bridge calls (`SetDimCompensation`, `Restart(fps)`, `HardMaxExposure100us`, `RequestedFpsUnavailable`). Wire `NvControls` to the design D7 map: X auto, Y dim, left stick click fps, right trigger + right stick limits, right grip + right stick offset, grip + stick click reset, and AUTO mode where the right stick ↑/↓ changes the target. Run metering and auto gain each frame after `ReadLatest`. Verify the EditMode suite passes and the APK builds (`NvBuild.BuildApk`).
- [x] 4.3 Add the overlay pivot in `NvBuild.SetupScene` (the quad and HUD go under a pivot at the eye anchor, rotated by the offset, design D6). Persist the new keys (`nv.auto`, `nv.target`, `nv.gainLimit`, `nv.expLimit`, `nv.dim`, `nv.fps`, `nv.offX`, `nv.offY`) and reapply them after reconnect. EditMode test: the PlayerPrefs round trip of the new keys. Verify with the suite and that the scene is regenerated.
- [x] 4.4 Add HUD line 3 (AUTO/MAN, target, limits, DIM, offset, "20 fps n/a" when unavailable). Verify the EditMode suite passes and build the APK.
- [x] 4.5 Commit the task group.

## 5. Headset checks

- [x] 5.1 (on headset, darkness) Auto gain: walk from a lit room into a dark one and back. Verify it brightens within about 3 s, the exposure reaches its limit before gain rises, there is no visible pumping in a steady scene, and recovery from a bright light takes about 1 s or less.
- [x] 5.2 (on headset, darkness) Limits: lower the gain limit and verify gain stops there. With dim off, try to raise the exposure limit past one frame and verify the HUD stays at 33.3 ms (or 50 ms at 20 fps).
- [x] 5.3 (on headset, darkness) Low-light compensation: toggle Y, raise the exposure limit, and verify DIM is shown, the image brightens and fps drops. Toggle it off and verify fps returns.
- [x] 5.4 (on headset) Frame rate: toggle 30 ↔ 20 and verify the restart takes about 2 s or less, the HUD fps matches, and the choice survives an app restart.
- [x] 5.5 (on headset) Overlay offset: hold the right grip and move the image onto a distant object; verify it survives an app restart and that grip + click resets it. Record the calibrated offset in the project notes.
- [x] 5.6 Record the measured fps, the auto-gain behaviour and the preferred limits in the project notes. Verify `openspec validate add-nv-auto-gain --strict` passes, then commit.

## Sign-off

- 2026-12-09: the user confirmed the change is done after using it in the headset. Measured values asked for in 1.1, 1.3, 5.1 and 5.6 were not all written down; the project notes keep what was recorded.

## Workflow follow-up

- Archive with `/openspec-archive-change add-nv-auto-gain` after the headset checks pass.
- Then continue with the dark-use settings. Its scope may shrink because auto gain covers part of it.
