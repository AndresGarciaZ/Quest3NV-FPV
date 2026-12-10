# Proposal

## Why

Low-light NV (IMX585) shows terrain and objects in detail but cannot tell a warm animal or person from its background; a thermal camera does that instantly but at only 256×192 px. Showing both in the headset, alone or overlaid, gives detection from thermal and identification from NV. Doing it now, while the single-camera capture layer is still small, avoids building a second app later.

## What Changes

- The app opens **two UVC cameras at once** through a powered USB-C hub on the Quest 3's single port, and tells them apart (NV vs thermal) without relying on plug order.
- Each camera runs independently: unplugging or failing one keeps the other on screen with a clear status message.
- New **thermal stream**: 256×192 temperatures (°C) at the camera's 25 fps, rendered with selectable palettes and range modes (auto, room, wide); centre-spot temperature; a visible cue while the camera's shutter recalibrates, and a setting to turn the automatic shutter off.
- New **view modes**, cycled from the controller: NV only, thermal only, NV with thermal picture-in-picture, and fused (thermal hot spots coloured over the NV image). Each stays head-locked at its true 1:1 FOV.
- A one-time **overlay alignment** (offset/scale saved on the headset) so thermal sits on top of the matching NV detail at a set distance.
- No breaking change: with only the NV camera attached, the app behaves exactly as today.

**New hardware:** an **InfiRay P2 Pro** thermal camera and a powered USB 3 USB-C hub with PD pass-through.

**Prior art:** rotorB's [InfiRay P2 Pro thermal camera viewer](https://github.com/rotorB/infiray-p2-pro-thermal-camera-viewer) (separate repository, not included here) already streams the P2 Pro on Quest 3 at 25 fps with a verified raw → °C decode, palettes, and a vendor-command channel for the camera's shutter. This change reuses its findings and ports the needed parts into `nvuvc`; it does not take over its room-scan / passthrough features.

**Out of scope:** stereo or depth; per-pixel parallax correction; recording or streaming video; radiometric accuracy beyond what the camera reports; GitHub release packaging (separate change).

**Sequencing:** builds on the single-camera viewer (Unity quad, bridge and controls), which is done.

## Capabilities

### New Capabilities
- `camera-roles`: discovering the attached cameras, assigning each the NV or thermal role, and running each camera's lifecycle (permission, open, stream, unplug, re-attach) independently.
- `thermal-imaging`: capturing thermal frames and turning them into a viewable image (palette, auto-contrast) plus optional temperature readout.
- `view-modes`: what the wearer sees — NV only, thermal only, picture-in-picture, fused overlay — how modes switch, how each keeps 1:1 FOV, and the overlay alignment.

### Modified Capabilities
- (none — `openspec/specs/` has no baseline yet; current single-camera behaviour is unchanged)

## Impact

- `android/nvuvc`: camera selection moves from "first video-class device" to role matching; a second camera instance; thermal frame decoding; the P2 Pro vendor-command channel (auto-shutter switch) ported from the reference repo's `raw_uvc.c`. Native layer is already per-handle, so two open devices need no global-state changes (the reference repo's capture is one-camera-only, so its native code is not reused as is).
- `android/sample-app`: shows both feeds for on-headset bring-up.
- `unity/NVViewer`: second texture, palette LUT, mode state, fused shader, PiP quad, alignment storage, controller mapping, HUD lines per camera.
- Manifest: `device_filter.xml` gains the thermal camera's VID/PID once known.
- USB: thermal adds roughly 2.5–5 MB/s on the hub's USB 2 side; the NV stream stays on SuperSpeed.
- Docs: hub model, thermal modes and alignment values recorded in `README.md`.
