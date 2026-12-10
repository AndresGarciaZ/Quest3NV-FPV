# Design

## Context

See proposal.md for motivation. Today `nvuvc` has one `NvCamera` that opens the **first** video-class USB device, wraps its fd with libuvc (one `uvc_context` per handle in `nvuvc_jni.c`) and publishes luma into a `FrameSlot`. Unity draws that frame on a head-locked `FovQuad`. Quest 3 has one USB-C port, so two cameras must share a hub; adb is Wi-Fi only.

**Reference project** rotorB's [InfiRay P2 Pro thermal camera viewer](https://github.com/rotorB/infiray-p2-pro-thermal-camera-viewer) (separate repository, not included here; Quest 3 + macOS P2 Pro viewers) has already proven on Quest 3 / Horizon OS: VID 0x0BDA / PID 0x5830; YUYV 256×384 at 25 fps, stable over 500 frames; bottom 192 rows = uint16 LE, °C = raw/64 − 273.15; `horizonos.permission.USB_CAMERA` + `CAMERA` needed; the kernel `uvcvideo` driver must be detached (libuvc does this when claiming); Camera2 is useless because it converts YUYV and destroys the raw half. Its capture (`android/native/raw_uvc.c`) is a single global camera that `dlopen`s UVCAndroid's `libuvc.so`, so it is mined for knowledge, not linked.

Field-of-view figures used below (*calc.*):
- NV, 16 mm lens: 38.5° × 22.3°.
- Thermal (InfiRay P2 Pro, 3.2 mm): 56° × 42.2°, 256 × 192 px, 25 fps.
- Fused view crops the thermal image to the NV field: tan(19.26°)/tan(28°) ≈ 0.66 horizontally, tan(11.2°)/tan(21.1°) ≈ 0.51 vertically. That leaves **≈ 168 × 98 thermal pixels** under the NV image, so thermal in fused view is a coarse heat cue, not detail.

## Goals / Non-Goals

**Goals:**
- Two cameras streaming concurrently through one hub without lowering NV frame rate.
- Thermal path adds no latency to the NV path (separate threads, separate textures).
- Code stays camera-model-agnostic enough to swap the thermal camera after the hardware spike.

**Non-Goals:**
- Per-pixel registration or depth-based parallax correction.
- GPU-side MJPEG decode (tracked separately; it is the NV 60 fps route).

## Decisions

**D1. One camera object per device, chosen by a role matcher.** Generalise `NvCamera` into a camera class constructed with a `CameraRole` (NV, THERMAL) and a matcher: VID/PID list first, then descriptor-based fallback (thermal = offers 256×192 or 256×384). Each instance owns its permission request, receiver filtering (react only to its own device), native handle and `FrameSlot`.
*Alternative:* one manager opening both devices in one native context — rejected: couples their failures and needs native rework; the per-handle design already isolates them.

**D2. Hub topology.** NV camera on SuperSpeed, thermal on the hub's USB 2 side. Through a USB 3 hub the two do not share isochronous bandwidth (thermal YUY2 256×384 @ 25 Hz ≈ 4.9 MB/s goes through the hub's transaction translator). Hub must be externally powered with PD pass-through so the headset can charge. The first task is a hardware spike to prove the Quest's host controller enumerates and streams both — if it cannot, the change stops there.

**D3. Temperatures travel, colours come last** (the reference repo's rule). Stream 256×384 YUYV, keep only the bottom half, convert to °C (raw/64 − 273.15) and hand Unity a 256×192 float (R16F/RFloat) texture of temperatures. Range mapping and palette run in the shader, so palette/range changes are instant and the fused overlay can threshold on real °C. The top 8-bit half is ignored. Decoding lives in pure Kotlin/C with a JVM-tested reference (same pattern as `LumaExtractor`); the hot copy stays native.
*Alternative:* use the camera's top-half 8-bit image — rejected: no temperatures, and its own AGC pumps with every scene change.

**D4. Rendering in Unity.** Second `R8` texture for thermal (256×192), uploaded at its own rate. Palettes as 256×1 LUT textures. One shader with mode keywords: NV, THERMAL, FUSED (NV luma + LUT(thermal) blended with alpha = smoothstep over the normalised heat, × strength). Picture-in-picture is a second small quad parented to the same anchor. Overlay alignment = offset + scale applied to thermal UVs; stored in `PlayerPrefs`.
*Alternative:* fuse on the CPU in Kotlin — rejected: extra copies on the NV latency path.

**D5. Colour range.** Auto = per-frame min/max (°C) smoothed with an EMA (α 0.2, as the reference viewer does; switch to 2/98 % percentiles if single hot pixels dominate), minimum span 0.5 °C. Room 15–35 °C and Wide −20–150 °C are fixed. The range end values go to the shader as uniforms; ~50 k pixels per frame on the thermal thread, negligible.

**D7. Shutter.** The P2 Pro's automatic flat-field shutter closes for 11–12 frames (~0.5 s) every ~15 s while warming up, then every ~60 s; during that time it repeats its last frame with new timestamps. Detect a repeat by comparing a cheap checksum of the raw half with the previous frame; while repeating, keep the image and show "CAL". Port the reference repo's vendor-control channel (`USBDEVFS_CONTROL` on the device fd: command 0xc214 write / 0x8214 read, switch 0) into `nvuvc` per camera handle, so the wearer can turn the auto-shutter off; apply it ~12 s after each stream start (the camera ignores it earlier and forgets it on power loss). Default stays **on**: with it off the temperatures drift as the sensor warms.

**D6. Controls.** Keep existing exposure/gain mapping. Add: mode cycle (one face button), palette cycle (other face button), overlay strength (thumbstick Y while a grip is held), alignment mode (long-press) using the thumbstick for offset and triggers for scale. Exact mapping finalised in tasks against the Task 5 control layout of the viewer plan.

**Latency / bandwidth impact:** NV path unchanged (own thread, own texture). Thermal adds ≈ 5 MB/s USB 2 traffic and one 49 KB texture upload per thermal frame. Thermal motion-to-photon is dominated by the camera's 25 Hz rate and internal processing (expect 60–100 ms, *est.*) — fine as a heat cue, noticeably laggier than NV during fast head turns.

## Risks / Trade-offs

- [Quest 3 refuses two UVC devices or the hub] → hardware spike first (task group 1); try a second hub model; fall back to thermal-only or NV-only builds.
- [Hub power: both cameras on headset battery] → powered hub with PD pass-through; measure battery drain per hour in the spike.
- [Vendor command channel misbehaves with two devices or behind a hub] → it is optional (D7); the shutter cue works without it.
- [Parallax between the two lenses] → alignment exact only at one distance; mount lenses as close together as possible; document the calibrated distance in the HUD.
- [Connected Cameras permission may be per device] → handle each permission state separately (camera-roles spec).
- [VID/PID 0x0BDA/0x5830 are generic Realtek IDs] → require the 256×384 mode too (camera-roles spec); keep model values in one `ThermalConfig`.
- [Reference repo licence is informal ("use and modify as needed", no LICENSE file)] → port ideas and protocol facts, not files, until it has a proper licence; credit it in the README.
- [Release: thermal maker's SDK licences] → use only plain UVC + public format knowledge; do not ship vendor SDKs.

## Migration Plan

Additive. Single-camera behaviour stays the default when no thermal camera is present; existing settings keep their keys. Rollback = revert the change branch; no stored data migrates.

## Open Questions

- Which hub model works reliably with Quest 3 (to be recorded in README.md).
