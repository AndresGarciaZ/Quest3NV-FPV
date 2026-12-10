# Design

## D1. Isochronous alt-setting rule (capture path)

**Finding (2026-12-09, Quest 3, Horizon OS v204, USB 3.2 link):** the IMX585 camera's SuperSpeed alt settings are
1–6: 192–944 B (no burst) · 7: 4 096 (burst 4) · 8: 10 240 (burst 10) · 9: 16 384 (burst 8 × mult 2) ·
10: 24 576 (burst 8 × mult 3) · 11: 49 152 (burst 16 × mult 3). The camera reports `dwMaxPayloadTransferSize`
= 39 936 B for every mode, so stock libuvc picked alt 11. On alt 11 no packet larger than 13 308 B arrived, packets
failed, the camera set the UVC ERR bit and YUY2 frames came through with 5–11 KB of 1.8 MB. Forced alt 10 or 9:
720p60 YUY2 complete, 60 fps, 0 drops; alt 10: 1080p30 YUY2 complete, 30 fps, 0 drops; 1080p60 YUY2 (needs ~31 KB
per interval) fails on alt 10. Windows/OBS receive alt 11 fine, so this is a Quest host-controller limit.

**Rule:** `need = frameBytes × fps / 8000 × 1.25 + 64`; pick the smallest alt ≥ min(need, dwMaxPayloadTransferSize)
that is ≤ the ceiling (24 576 B on Android). If none fits, use the largest under the ceiling and log that the mode
will lose data. `debug.nvuvc.maxbpi` (−1 = no ceiling) and `debug.nvuvc.alt` (force) override it.

**Latency / bandwidth:** YUY2 removes the ~20 ms JPEG decode from the callback thread. 720p60 YUY2 ≈ 110 MB/s,
1080p30 ≈ 124 MB/s, both under the alt-10 ceiling of 196 MB/s. MJPEG moves from alt 11 to alt 9/10 with no visible
change (its data per interval is a few KB).

## D2. Video mode toggle

Two fixed modes: 1920×1080 MJPEG (sharper; decode cost) and 1280×720 YUY2 (uncompressed; no decode). Both run at the
chosen frame rate. The mode is part of the saved settings and is re-applied after a reconnect, like the frame rate.
`chooseMode` keeps the requested format at the nearest rate (highest below but ≥ half the request, else lowest above)
before falling back to MJPEG at the same size. On USB 2 (720p YUY2 only at 10 fps) a 30 fps request therefore falls
back to 720p MJPEG.

Assumption to verify: the camera's 720p mode scales the full sensor (same FOV as 1080p). If it crops, 720p needs its
own FOV.

## D3. Passthrough background

`OVRPassthroughLayer` in this SDK (Meta XR Core 210) is always an underlay. The eye camera clears to (0,0,0,0) so
passthrough shows wherever nothing opaque is drawn; the NV shader writes alpha 1, so the picture is never see-through.
Opacity 0 hides the layer, which pauses passthrough and leaves a black surround as before. The layer and
`OVRManager.isInsightPassthroughEnabled` are set up at runtime, so the scene only needs `OVRCameraRig`.
Passthrough needs the manifest feature; `NvBuild` sets `OculusProjectConfig._insightPassthroughSupport = Supported`
by asset path (the editor script keeps no compile-time Meta SDK dependency). No extra permission is needed (this is
not the Passthrough Camera API).

## D4. Comfort controls

- 180° rotation is a GPU texture tiling change; the zero-copy frame upload is untouched.
- Controls lock = HUD hidden. A and Menu always work; held sticks are forgotten while locked so nothing repeats.
