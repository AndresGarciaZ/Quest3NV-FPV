# Tasks

## 1. Hardware spike (go / no-go)

- [ ] 1.1 (on headset) Connect NV camera + thermal camera through the powered USB-C hub; run `timeout 10 adb shell dumpsys usb` over Wi-Fi and verify both devices are listed with VID/PID; record hub model and IDs in `README.md`
- [ ] 1.2 (on headset) Add a sample-app launch extra to pick a device by VID/PID, stream the P2 Pro alone through `nvuvc`'s own libuvc at 256×384 YUYV, and verify frames arrive complete at ~25 fps in the health log (the reference repo's numbers are the baseline)
- [ ] 1.3 (on headset) Stream NV and thermal at the same time (two sample-app instances or a temporary second camera object) and verify NV still reaches its current fps with 0 extra drops over 300 frames; record results. Stop the change here if this fails
- [ ] 1.4 (on headset) Log the centre raw word with a palm in view and verify raw/64 − 273.15 gives 30–36 °C; record the result

## 2. Camera roles in nvuvc

- [ ] 2.1 Add `CameraRole` and a pure-Kotlin role matcher (VID/PID list, then mode-based thermal fallback) with JUnit tests for: NV match, thermal by ID, thermal by mode, unknown device ignored, order independence; verify `./gradlew :nvuvc:testDebugUnitTest` passes
- [ ] 2.2 Generalise `NvCamera` into a per-role camera (own device, permission receiver filtered to its own device, handle, FrameSlot, state/message); keep `NvCamera` behaviour for the NV role; verify existing unit tests still pass
- [ ] 2.3 Add thermal VID/PID to `device_filter.xml` and a `ThermalConfig` object (VID/PID, raw scale, FOV); verify the AAR builds with `./gradlew :nvuvc:assembleRelease`
- [ ] 2.4 (on headset) Verify in the sample app: unplug/replug each camera while the other streams; the other never stops and the re-attached one resumes within 5 s

## 3. Thermal decoding

- [ ] 3.1 Implement thermal decoding (bottom-half uint16 LE → °C float array, short-frame rejection) as a pure-Kotlin reference plus the native copy, with JUnit tests on a synthetic 256×384 buffer (known raw values → expected °C, little-endian order, short frame rejected); verify tests pass
- [ ] 3.2 Implement colour-range logic (Auto min/max + EMA with 0.5 °C minimum span, Room, Wide) with JUnit tests for flat scene, hot spot, no-flicker over a step change, and fixed ranges; verify tests pass
- [ ] 3.3 Implement spot temperature (centre 3×3 mean) and shutter-repeat detection (raw-half checksum equal to previous frame) with JUnit tests; expose latest °C frame, range, spot and `recalibrating` through the camera API; verify tests pass
- [ ] 3.4 Port the P2 Pro vendor-control channel (auto-shutter set 0xc214 / read 0x8214) into `nvuvc` per handle, applied ~12 s after stream start; JUnit-test the command byte layout against the reference repo's `vc_long` packing; verify tests pass
- [ ] 3.5 Show the thermal image, centre temperature and CAL marker in the sample app; (on headset) verify a palm reads 30–36 °C, CAL appears when the shutter clicks, and auto-shutter off stops the clicks

## 4. Unity view modes

- [ ] 4.1 Extend the bridge to a second camera (thermal 256×192 RFloat °C texture + range uniforms, its own poll rate) and verify in EditMode tests that a missing thermal camera leaves NV state untouched
- [ ] 4.2 Add palette LUT textures (white-hot, black-hot, ironbow; port further palettes from the reference repo's `Palettes.kt` if wanted) and palette/range persistence in PlayerPrefs; EditMode test that palette and range cycle and persist
- [ ] 4.3 Add view-mode state machine (NV, thermal, PiP, fused; skip modes without a camera) with EditMode tests for both-camera and NV-only cycles
- [ ] 4.4 Extend the shader with THERMAL and FUSED keywords (LUT, alpha from normalised heat × strength, UV offset/scale) and verify in a test scene with the test pattern that fused output keeps NV where thermal is cold
- [ ] 4.5 Size the thermal quad from the thermal FOV via `FovQuad` and add the PiP inset quad; EditMode test for 56° × 42.2° quad size at 2 m
- [ ] 4.6 Map controller buttons (mode, palette, overlay strength, alignment mode) and add per-camera HUD lines; EditMode tests for alignment offset/scale clamping and reset
- [ ] 4.7 Store alignment in PlayerPrefs; EditMode test that values survive a reload

## 5. Integration checks

- [ ] 5.1 (on headset) Run the Unity build with both cameras: cycle all modes, change palettes, verify HUD per-camera fps and that NV fps matches the single-camera baseline
- [ ] 5.2 (on headset) Align the overlay on a warm object at 25 m, restart the app, verify it still lines up; record the offset/scale and distance in `README.md`
- [ ] 5.3 (on headset, darkness) Night test with tracking lost: all modes stay head-locked; record observations and battery drain per hour with the powered hub
- [ ] 5.4 Update `README.md` (two-camera layout, thermal rules, measurements); verify `openspec validate add-thermal-camera --strict` passes

## Workflow follow-up

- Archive the change with `/openspec-archive-change` after 5.1–5.3 pass, so the three capabilities become the first baseline specs in `openspec/specs/`.
