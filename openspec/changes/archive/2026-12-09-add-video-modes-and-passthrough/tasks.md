# Tasks

## 1. USB bandwidth (nvuvc)

- [x] 1.1 Packet-level diagnostics in libuvc `stream.c` (tag `nvuvc-diag`: alt table, chosen alt, per-packet status / size histogram / UVC ERR bit) and `debug.nvuvc.alt` override.
- [x] 1.2 (on headset) Measure YUY2 on USB 2 (720p10) and USB 3 (720p60, 1080p30, 1080p60) with alt 11/10/9; record in README "USB bandwidth".
- [x] 1.3 Alt-setting rule with the 24 576 B Android ceiling and `debug.nvuvc.maxbpi`; keep the patch as `patches/libuvc-quest3-iso-alt.patch`.

## 2. Video mode toggle

- [x] 2.1 `NvCamera.setVideoMode`, `requestedFormat/activeFormat`, format-aware `chooseMode` with JUnit cases (keep format at nearest rate; higher rate before switching format; USB 2 falls back to MJPEG). `./gradlew :nvuvc:testDebugUnitTest` passes (43 tests).
- [x] 2.2 Unity: X toggles 1080p MJPEG ⇄ 720p YUY2, saved and re-applied after reconnect; HUD label; invert removed. EditMode tests for the mode table.
- [x] 2.3 (on headset) Toggle in the viewer; user confirmed working (2026-12-09).

## 3. Passthrough background

- [x] 3.1 `NvPassthrough` (underlay layer, transparent clear, opacity 0 = hidden); `NvBuild` enables "Passthrough Support"; manifest declares `com.oculus.feature.PASSTHROUGH` (checked with aapt2).
- [x] 3.2 Left trigger + left stick ↑/↓ opacity, + click off/on; saved; HUD `PT`. EditMode tests for stepping and toggle.
- [x] 3.3 (on headset) Passthrough visible around the picture; user confirmed (2026-12-09).

## 4. Comfort controls (made in the same session)

- [x] 4.1 180° rotation toggle (left grip + left stick click), saved, default on.
- [x] 4.2 Controls lock while the HUD is hidden.

## 5. Docs

- [x] 5.1 `docs/controls.md`, `README.md` and `openspec/config.yaml` updated.
