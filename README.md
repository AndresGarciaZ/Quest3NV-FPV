# Quest NV, FPV edition

Watch an analog FPV drone on a **Meta Quest 3**: plug a USB (UVC) 5.8 GHz receiver or capture card into the headset
and the picture stays centred in front of your eyes, wherever you look. No PC needed.

This is an unofficial, noncommercial modification of [Quest NV](https://github.com/KaiSuomi-hub/Quest3NV) 0.4.0 by the
Quest NV contributors. All credit for the original app goes to them; please report problems with this edition here,
not there. Instrucciones en español: [LEEME-FPV.md](LEEME-FPV.md).

| Drone picture through the 5.8 GHz receiver | Another moment |
|---|---|
| <img src="docs/Media/fpv/drone-1.jpg" width="400" alt="Drone camera picture with flight data overlay"> | <img src="docs/Media/fpv/drone-2.jpg" width="400" alt="Drone camera picture with flight data overlay"> |

*Recorded on the bench with the camera's protective cover still on, so the picture is less sharp than normal.*

<img src="docs/Media/fpv/headset-black-background.png" width="600" alt="View in the headset: blue no-signal screen on a black background, recording, 60 fps">

*In the headset: black background, recording, 60 fps received. The blue picture is the receiver's no-signal screen.*

### What this edition changes

- **Colour** picture instead of black and white.
- **720x480 MJPEG at 60 fps** by default, which fits USB 2 receivers. Falls back to 720x576 or 720p at 60 fps.
- **Recording** of the drone picture only (H.264, no sound) to `Movies/QuestFPV`, in 2-minute files.
- **Right controller only**: everything needed in flight is on it.
- Black background or adjustable passthrough, resizable picture, one-press reset.
- Lower latency path and an on-screen `app=` figure: time from the USB frame arriving to the app picking it up.
- Asks the headset to hide the boundary, and silences the receiver's USB audio.

### Controls (right controller)

| Control | Action |
|---|---|
| B | Start / stop recording |
| A | Hide the data and lock the controls / unlock |
| Stick up/down | Picture size |
| Stick left/right | Darken / brighten the surroundings |
| Stick click | Black background / surroundings |
| Hold stick click 1 s | Reset position, size, rotation, digital gain and 60 fps |
| Grip + stick, grip + click | Move the picture, centre it |
| Trigger + stick | Brightness (camera gain / exposure, if the device has them) |
| Trigger + click | Frame rate 60 / 30 / 20 / 10 |

### Tested so far

One Quest headset and one generic MacroSilicon "OTG" 5.8 GHz receiver over USB 2: 60 fps received, 5 to 8 ms `app=`,
recording and hidden boundary working, with a drone picture on the bench. **Not flown yet, total latency has not been
measured** and other receivers are untested.

> **Safety.** The boundary is hidden, also with a black background: use it **seated**. Follow your local rules, keep a
> spotter with direct sight of the drone, and measure the latency of your own setup before flying with it. The Meta
> button opens the system menu and can interrupt the picture.

### Licence

[PolyForm Noncommercial 1.0.0](LICENSE), like the original: free to use, change and share, **not to sell**.

### Building

As described in [Building from source](#building-from-source) below, after
`git submodule update --init` and `scripts/apply-patches`. Run `SetupScene` before `BuildApk`.

---

*The original Quest NV README follows. Its controls, video modes, download link and version numbers describe the original
app, not this edition.*

# Quest NV: night-vision and thermal AR for Meta Quest 3

An open, sideloaded Quest 3 app that turns a USB camera into **head-worn night vision** (and, next, **thermal
vision**). The camera picture is shown **head-locked and at true scale (1:1)**: an object in the picture is exactly
as big as it is in real life. The Quest's own **passthrough** fills the view around it, and you can dim it or turn it
off when it's really dark. Everything runs on the headset, with no PC, Raspberry Pi or capture dongle, and the
picture keeps working when the headset loses tracking in the dark.

The reference camera is a mono Sony IMX585 (STARVIS 2) USB 3 module, which sees well into the near-infrared. Any
standard UVC camera should work with a VID/PID entry. A thermal camera (InfiRay P2 Pro) is the next planned step.

> Use it with care. A single camera has no depth, the picture lags real life by tens of milliseconds, and passthrough
> at night is dim. Don't walk near hazards, drive or operate machinery while wearing it.

---

## This is an AI developed project

Claude Opus 5.5 is the main contributor of the codebase's development. I just had the camera laying around and wanted to see what can be done in a weekend.

<img width="640" height="360" alt="image" src="https://github.com/KaiSuomi-hub/Quest3NV/blob/main/docs/Media/1.jpg?raw=true" />

---

## Contents

1. [Status](#status)
2. [Hardware](#hardware)
3. [Using the app](#using-the-app)
4. [How it works](#how-it-works)
5. [What we learned (measurements)](#what-we-learned-measurements)
6. [Building from source](#building-from-source)
7. [Working with the headset (adb, logs)](#working-with-the-headset-adb-logs)
8. [Repository layout](#repository-layout)
9. [How the project is run: OpenSpec](#how-the-project-is-run)
10. [Continuing the project: what you need](#continuing-the-project-what-you-need)
11. [Roadmap](#roadmap)
12. [Licences and credits](#licences-and-credits)

---

## Status

| Area | State |
|---|---|
| NV camera → Quest 3 over USB, own app (libusb + libuvc built with the NDK) | ✅ working |
| Head-locked 1:1 picture, FOV trim, position offset for mount calibration, 180° rotation | ✅ |
| Video modes: **1080p MJPEG** ⇄ **720p uncompressed YUY2** (X button), 30 / 20 / 10 fps | ✅ |
| Manual exposure/gain, **auto gain with wearer-set limits**, low-light compensation | ✅ |
| Display: digital gain, gamma, 2×2 noise filter (shader) | ✅ |
| **Passthrough** around the picture, opacity 0–1 / off | ✅ |
| HUD (dim red), controls lock, settings saved, unplug/replug recovery | ✅ |
| Thermal camera, view modes (NV / thermal / picture-in-picture / fused) | 📝 specified (`openspec/changes/add-thermal-camera`), not started |
| Dark-use checks, latency measurement (LED test), measured true FOV | ⏳ open (see [Roadmap](#roadmap)) |
| Licence | ✅ PolyForm Noncommercial 1.0.0 (code), CC BY-NC-SA 4.0 (mount designs) |
| Public release: APK on GitHub Releases | ✅ 0.4.0 (debug-signed; see [Download](#download)) |

Current app version: **0.4.0** (`unity/NVViewer/Assets/NV/Scripts/NvVersion.cs`). Unit tests: 43 JUnit (nvuvc),
44 Unity EditMode.

### Download

The ready-built APK is attached to the GitHub release: **`NVViewer-0.4.0.apk`** (package `com.nv.viewer`,
versionCode 400, arm64, Quest 3). Release notes: [`docs/releases/v0.4.0.md`](docs/releases/v0.4.0.md). Check it against `SHA256SUMS.txt` from the same release, then sideload it with
`adb install -r -g NVViewer-0.4.0.apk` (developer mode needed). The APK is signed with a generic Android debug key, so
uninstall it before installing a copy you built yourself (the signatures differ).

The 3D-printable camera mount ships in this repo as **STEP files** (three parts) in
[`hardware/mount/`](hardware/mount/). See [Mount (3D print)](#mount-3d-print) below.

---

## Hardware

| Item | Reference choice | Notes |
|---|---|---|
| Headset | **Meta Quest 3**, Horizon OS v204+ | Developer mode on. One USB-C port: with a camera attached, adb runs over Wi-Fi. |
| NV camera | **DECXIN IMX585 8MP USB 3.0 module**, monochrome (board C3240V1), [AliExpress listing](https://www.aliexpress.com/item/1005010524815463.html) | UVC, VID `0x1BCF` / PID `0x2D50` ("TSTC USB3.0 Camera"). MJPEG up to 4K60; YUY2 up to 1080p60 (on the Quest: 720p60 / 1080p30, see below). |
| Lens | Stock 102° M16 lens, **650 nm IR-cut filter removed**; or a **16 mm f/1.4 C-mount** lens with no IR filter | The 16 mm lens gathers ~3× more light than a typical f/2.4 wide lens. With the filter out, the sensor sees 700–950 nm (and an 850 nm illuminator). Focus under the light you'll use (NIR focus shifts). |
| Cable | **USB 3 (SuperSpeed) USB-C ↔ USB-C**, certified | A USB 2 or charge-only cable, or a plug not fully seated, puts the camera on USB 2: then only 720p10 / 1080p5 YUY2 and MJPEG ≤ 30 fps exist. |
| Mount | 3D-printed head mount, **STEP files in [`hardware/mount/`](hardware/mount/)** | The lens base uses a 28 × 28 mm M2 hole pattern; the C-mount adapter plate uses the same holes. The camera sits upside down (the app rotates 180° by default). |
| Thermal (planned) | **InfiRay P2 Pro** (256×192, 25 Hz, ~56° × 42°) | Plus a **powered USB 3 USB-C hub with PD pass-through** for two cameras. |
| Optional | 850 nm IR illuminator | Invisible to people/most animals, bright to the mono sensor. |

### Mount (3D print)

The mount is included as three **STEP** (AP214) solids in [`hardware/mount/`](hardware/mount/). There are no STL files
in the repo: open a STEP file in your slicer (PrusaSlicer, OrcaSlicer and Bambu Studio import STEP directly) or export
STL/3MF from any CAD program.

| File | Part |
|---|---|
| `imx585SensorMount_LensHolder1of3.STEP` | 1 of 3: holds the 38 × 38 mm sensor board and the C-mount lens (printed C-mount thread) |
| `questMount2of3.STEP` | 2 of 3: carries the sensor and lens on the front of the Quest 3 |
| `lockBracket3of3.STEP` | 3 of 3: locks the parts together and attaches to the head strap for rigidity |
| `mountDimensions.JPG` | Drawing with the main measurements |

Print and fitting notes are in [`hardware/mount/README.md`](hardware/mount/README.md). The designs are licensed
CC BY-NC-SA 4.0 ([`hardware/LICENSE.md`](hardware/LICENSE.md)).

### Field of view (1:1)

Sensor active area 3856 × 2180 px × 2.9 µm = 11.18 × 6.32 mm. *(calc.)*

| Lens | Horizontal | Vertical |
|---|---|---|
| 16 mm | 38.5° | 22.3° |
| 12 mm | 50° | 29.5° |
| 8 mm | 70° | 43° |
| 6 mm | 86° | 55.5° |
| Stock 102° | ~102° (to measure) | – |

The viewer's default quad is 38.52° × 22.35° (16 mm). Trim it in the headset (left grip + left stick) until an
object looks the same size through the viewer as in real life. That trim is the measurement.

---

## Using the app

1. Install the APK (`adb install -r -g NVViewer-<version>.apk`).
2. In the headset: **Settings → Privacy & Safety → App Permissions → Connected Cameras** → allow *NV Viewer*.
3. Plug the camera into the headset. In the USB prompt, choose NV Viewer and accept the USB access dialog.
4. The picture appears head-locked in front of you, with passthrough around it. The HUD (three dim red lines under
   the picture) shows the state, fps, mode, exposure, gain and settings.

### Controls (Touch controllers)

Full reference with step sizes and limits: [`docs/controls.md`](docs/controls.md).

| Input | Does |
|---|---|
| **Right stick ↑/↓** | MAN: sensor gain · AUTO: brightness target |
| **Right stick ←/→** | MAN: exposure · AUTO: nothing |
| **Right GRIP + right stick** | Move the picture (mount calibration, 0.1° steps, ±180° / ±90°) |
| **Right GRIP + right stick click** | Reset the picture position |
| **Right TRIGGER + right stick ↑/↓ / ←/→** | Gain limit / exposure limit |
| **Left stick ↑/↓, ←/→** | Digital gain, gamma (display only) |
| **Left GRIP + left stick** | FOV trim (1:1 size) |
| **Left GRIP + left stick click** | Rotate the picture 180° |
| **Left TRIGGER + left stick ↑/↓** | Passthrough opacity (0 = off … 1) |
| **Left TRIGGER + left stick click** | Passthrough off / back to the last opacity |
| **Left stick click** | Frame rate 30 → 20 → 10 fps |
| **Right stick click** | Low-light compensation (lets exposure exceed one frame; fps drops) |
| **X** | Video mode: 1080p MJPEG ⇄ 720p YUY2 |
| **B** | Auto gain on/off |
| **Y** | Noise filter (2×2 binning in the shader) |
| **A** | HUD on/off. HUD hidden = **all other controls locked** (a bumped stick in the dark can't change anything) |
| **Menu** | Save (settings also save when the headset is taken off) |

Defaults: MAN, 30 fps, 1080p MJPEG, low-light compensation off, passthrough 1.0, rotation on, limits = camera max /
one frame time.

**Which video mode?** *1080p MJPEG* is sharper but each frame is a JPEG the headset must decode (~20 ms per frame,
which is why it's capped at 30 fps). *720p YUY2* is uncompressed: no decode and less latency, at 720p. 1080p
uncompressed at 60 fps is impossible on the Quest 3 (see below).

**At night:** use auto gain with sensible limits (an exposure limit of one frame keeps the frame rate), turn
passthrough down or off to keep the display dark, and keep low-light compensation off unless you accept smear and a
lower frame rate.

---

## How it works

```
 IMX585 UVC camera ──USB 3 iso──► libusb + libuvc (patched, NDK)            android/nvuvc  (Kotlin + C, AAR)
                                   │ on_frame: reject incomplete frames,
                                   │ MJPEG → AImageDecoder, YUY2 → Y bytes
                                   ▼
                          FrameSlot (latest-frame double buffer, Kotlin)
                                   │ readLatest(direct ByteBuffer) – one copy, zero allocation
                                   ▼
          Unity R8 texture (CPU memory = the ByteBuffer) ─► NV/Mono shader (gain, gamma, binning)
                                   ▼
          head-locked quad under CenterEyeAnchor, sized to the lens FOV        unity/NVViewer  (C#)
          + HUD, controls, auto gain (metering on the luma buffer)
          + NvPassthrough: OVRPassthroughLayer underlay, camera clears to alpha 0
```

- **Why a native UVC stack:** the camera's video endpoint is *isochronous*, which Android's Java USB API can't read.
  Ready-made Android UVC libraries bundle an old libuvc that converts every frame to RGBX and ignores USB 3 bursts.
  So libusb 1.0.30 and libuvc are built from source (git submodules) with the NDK. Android opens the device and
  passes the file descriptor; libusb wraps it (`LIBUSB_OPTION_NO_DEVICE_DISCOVERY`).
- **Luma only:** the sensor is mono, so only Y carries data (YUY2 bytes 0, 2, 4…; the G channel of decoded MJPEG).
  The C copy loop is ~10× faster than Kotlin; `LumaExtractor.kt` is the unit-tested reference.
- **Zero-allocation frame path:** Kotlin writes the newest frame straight into the Unity texture's own memory via a
  direct `ByteBuffer`; JNI method IDs and argument arrays are cached, so there's no per-frame garbage.
- **Head-locked, tracking-independent:** the quad is a child of the eye camera (no world anchors), so it stays put when
  tracking is lost in the dark. A pivot at the eye applies the calibration offset as an angle.
- **Passthrough:** Meta XR Core 210's `OVRPassthroughLayer` is always an underlay. The eye camera clears to
  transparent, and the NV shader writes alpha 1, so passthrough shows only around the picture. Opacity 0 hides the
  layer and pauses passthrough. The APK declares `com.oculus.feature.PASSTHROUGH` (set by `NvBuild` in the Meta project
  config). No camera permission is needed for this (it isn't the Passthrough Camera API).
- **Permissions on Horizon OS:** `android.permission.CAMERA` + `horizonos.permission.USB_CAMERA` (runtime, shown as
  *Connected Cameras*; without it the USB dialog is denied silently) + per-device USB access.
- **Graphics:** GLES3 (keeps a future MediaCodec → external-texture path open). Meta's Vulkan-only OpenXR options
  (SpaceWarp, subsampled layout, buffer discards) are switched off by `NvBuild`.

---

## What we learned (measurements)

All measurements were taken in 2026-12 on a Quest 3 (Horizon OS v204) with the reference camera.

### USB bandwidth: why uncompressed video failed and how it was fixed

The camera's SuperSpeed isochronous alt settings:

| Alt | Bytes per 125 µs | Burst × mult |
|---|---|---|
| 1–6 | 192–944 | – |
| 7 | 4 096 | 4 × 1 |
| 8 | 10 240 | 10 × 1 |
| 9 | 16 384 | 8 × 2 |
| 10 | 24 576 | 8 × 3 |
| 11 | 49 152 | 16 × 3 |

The camera reports `dwMaxPayloadTransferSize` = 39 936 B for every mode, so stock libuvc always took **alt 11**.
The Quest 3's USB host controller can't receive those 16-packet bursts. No packet over 13 308 B arrived, packets
failed, the camera set the UVC error bit, and YUY2 frames came through with 5–11 KB of 1.8–4.1 MB. Windows and OBS
handle alt 11 fine, which is why the camera looked healthy on a PC. MJPEG worked only because its data per
interval is tiny.

| YUY2 mode (USB 3) | Needs B/interval | Alt 11 | Alt 10 | Alt 9 |
|---|---|---|---|---|
| 1280×720 @60 | 13 824 | ❌ | ✅ complete, 60 fps, 0 drops | ✅ complete, 60 fps, 0 drops |
| 1920×1080 @30 | 15 552 | ❌ | ✅ complete, 30 fps, 0 drops | – |
| 1920×1080 @60 | 31 104 | ❌ | ❌ (too small) | – |
| 1280×720 @10 (USB 2 link) | 3 060 (HS) | ✅ | | |

**Fix:** the patched libuvc (`patches/libuvc-quest3-iso-alt.patch`) picks the smallest alt that covers the real
data rate (frame bytes × fps / 8000 × 1.25) and never one above **24 576 B** on Android. Diagnostics log under the tag
`nvuvc-diag`. On a debuggable headset you can experiment without rebuilding:

```
adb shell setprop debug.nvuvc.maxbpi 49152   # raise/lower the ceiling (-1 = none, 0/unset = default)
adb shell setprop debug.nvuvc.alt 10         # force an alt setting (0 = automatic)
```

### Other findings

- **MJPEG decode** (Android `AImageDecoder`, single callback thread) takes ~20 ms per 1080p frame. At 60 fps that
  dropped ~25 % of frames (48 fps); at 30 fps it delivered 300/300 frames with 0 drops, hence the 30 fps default.
- **Exposure:** the UVC unit is 100 µs. The ceiling is one frame time (333 at 30 fps, 500 at 20, 1000 at 10). The
  camera's "low-light compensation" (UVC AE priority) lets exposure run past one frame (up to 200 ms) and the frame
  rate drops. With OBS's "max dim-light" settings (gain 245, auto exposure + low-light compensation) the image was
  bright but very laggy and smeared, which is why auto gain has wearer-set limits.
- **UVC controls advertised:** camera terminal `0x262a7e` (AE mode, AE priority, exposure, focus); processing unit
  `0x177f` (brightness, contrast, hue, saturation, sharpness, gamma, white balance, backlight comp, gain, power-line).
  Gain range 0–255, step 1.
- **arm64 tagged pointers:** a valid native handle can be a negative `Long` (top byte `0xB4`). Treat only `-128..0`
  as an error code (`NvCamera.isOpenError`).
- **Close before clearing the handle:** zeroing the handle before stopping the stream let an in-flight frame call
  `copyLuma(0)` (native crash on pause/unplug).
- **Latency estimate** (to be measured): exposure + readout 10–17 ms, camera processing 3–10 ms, USB 1–5 ms,
  decode + render 5–15 ms, display 8–11 ms, about **30–60 ms** glass-to-glass in total.
- **Plugging the camera in** can switch the headset's adb from Wi-Fi to USB mode (port 5555 refused). Re-enable it with
  a cable: `adb tcpip 5555`.

---

## Building from source

### Prerequisites

| Tool | Version used | Notes |
|---|---|---|
| Unity | **6000.6.12f1** (≥ 6000.0.66f2) with **Android Build Support + OpenJDK + Android SDK & NDK** | The Android plugin is built with Unity's bundled JDK 17 / SDK / NDK; Android Studio isn't needed. |
| Unity packages | Meta XR Core SDK **210.0.0**, OpenXR **1.16.1**, XR Management 4.7.0 | Resolved from `unity/NVViewer/Packages/manifest.json` (not committed as binaries). |
| Gradle | wrapper **9.6.0**, AGP 9.5.3 (built-in Kotlin) | `android/gradlew`. |
| Android SDK | platforms 34/36/37, build-tools 36.0.0, platform-tools ≥ 37.0.1 | Unity's bundled SDK. |
| Meta Quest Developer Hub | current | Ships adb (optional; any recent platform-tools adb works). |
| OpenSpec CLI | 2.3.0 | `npm i -g @fission-ai/openspec` (Node 24). Only for spec work. |

### Steps

```sh
git clone --recurse-submodules <repo-url> quest3NV && cd quest3NV
scripts/apply-patches.sh            # Windows: pwsh scripts/apply-patches.ps1  (libuvc USB fix; safe to re-run)

# Android side (nvuvc AAR + sample app). JAVA_HOME = Unity's OpenJDK:
#   AP="<Unity>/Editor/Data/PlaybackEngines/AndroidPlayer"; JAVA_HOME=$AP/OpenJDK
#   android/local.properties (forward slashes; git-ignored):
#     sdk.dir=<AP>/SDK
#     nv.ndk.dir=<AP>/NDK
cd android
./gradlew :nvuvc:testDebugUnitTest            # 43 JUnit tests
./gradlew :nvuvc:assembleRelease              # → nvuvc/build/outputs/aar/nvuvc-release.aar
cp nvuvc/build/outputs/aar/nvuvc-release.aar ../unity/NVViewer/Assets/Plugins/Android/
cd ..

# Unity side (close the Editor first; batch mode):
Unity -batchmode -projectPath unity/NVViewer -runTests -testPlatform EditMode -testResults results.xml
Unity -batchmode -quit -projectPath unity/NVViewer -executeMethod NV.EditorTools.NvBuild.SetupScene
Unity -batchmode -quit -projectPath unity/NVViewer -executeMethod NV.EditorTools.NvBuild.BuildApk
#   → unity/NVViewer/Builds/NVViewer-<version>.apk   (package com.nv.viewer)
```

- `SetupScene` regenerates the whole scene (OVRCameraRig + quad + HUD + controls) and the player settings (IL2CPP,
  ARM64, min API 32, GLES3, passthrough support). Run it after changing scene wiring; `BuildApk` alone otherwise.
- Bump `NvVersion.Current` for every APK that goes to a headset: it's in the app name, the APK name and the HUD.
- **Sample app** (flat 2D window, `android/sample-app`): proves the camera path without Unity. Force a mode from adb:
  `adb shell am start -n com.nv.sample/.MainActivity --ei w 1280 --ei h 720 --ei fps 60 --es fmt YUY2`.
- **Windows gotcha:** if the machine `PATH` is very long (tens of thousands of characters of duplicates), `cmd.exe`
  stops finding `System32` tools. Unity then reports *"Detected outdated SDK Platform Tools version 0.0 … Failed to update
  Android SDK"* and `sdkmanager` fails. Fix the PATH, or start Unity from a shell with a de-duplicated PATH that begins
  with `C:\Windows\System32`. Also close any adb server running from Unity's SDK folder before a build that updates
  platform-tools.
- The Meta XR project setup is already committed (`ProjectSettings/`, `Assets/Oculus/`, `Assets/XR/`); you don't
  need to run Meta's project setup tool again.
- `NvStripDevAgent` (Editor) clears the build PC's LAN address and the Immersive Debugger access token that Meta XR
  Core writes into `Assets/Resources/DevAgentSettings.asset` before every build, so they don't end up in the APK.

---

## Working with the headset (adb, logs)

- Wi-Fi adb (the USB-C port belongs to the camera): once over a cable `adb tcpip 5555`, then
  `adb connect <quest-ip>:5555`.
- **Never let adb block:** check `adb devices` first (with a timeout) and put a timeout on every call. logcat is
  always a dump, never a stream:
  `adb logcat -c` before launching, then `adb logcat -d -s NvCamera:V nvuvc:V nvuvc-diag:V Unity:I AndroidRuntime:E`.
  Don't combine `-t N` with `-s` (the line count is taken before the filter).
- Useful log lines: `NvCamera` (state, `bcdUSB`, offered modes, chosen mode), `nvuvc` (frame health every 300
  frames), `nvuvc-diag` (alt table, chosen alt, packet statistics every 1000 transfers), Unity `[NV]` (uploads/s).
- Judge a stream by the later `xfer#1000` line: the first ~10 transfers are always header-only (normal start-up).

---

## Repository layout

```
android/                     Gradle root
  nvuvc/                     camera library → AAR (Kotlin API, JNI glue, CMake for libusb + libuvc)
    src/main/cpp/nvuvc_jni.c   frame callback, MJPEG decode, luma copy, UVC controls
    src/main/cpp/third_party/  libusb, libuvc (git submodules; libuvc patched, see patches/)
    src/main/kotlin/com/nv/uvc/ NvCamera (lifecycle, modes, controls), FrameSlot, ExposureLadder, …
  sample-app/                flat 2D test app with adb launch extras
unity/NVViewer/              Unity 6 project (Meta XR Core SDK, OpenXR, GLES3)
  Assets/NV/Scripts/         NvCameraBridge, NvFeedRenderer, NvControls(+Logic), NvAutoGain, NvMetering,
                             NvPassthrough, NvHud, NvSettings, NvQuadSizer, NvVersion
  Assets/NV/Shaders/NvMono.shader
  Assets/NV/Editor/NvBuild.cs  batch SetupScene / BuildApk (+ NvStripDevAgent build step)
  Assets/NV/Tests/Editor/    EditMode tests
openspec/                    specs (living requirements) and changes (proposals, designs, tasks)
.claude/skills/, .agents/skills/  OpenSpec workflow skills for coding agents (generated by `openspec init`)
docs/controls.md             full controller reference
docs/040Preview.mp4          short video of 0.4.0 in the headset
docs/releases/                release notes per version
patches/                     local patches to submodules
scripts/apply-patches.*      apply them after cloning
hardware/mount/              3D-printable camera mount (3 STEP parts + dimension drawing)
```

---

## How the project is run

### OpenSpec (requirements and changes)

New features go through [OpenSpec](https://github.com/Fission-AI/OpenSpec): `openspec/config.yaml` holds the
project context and rules (for example "describe what the wearer sees", "mark headset steps *(on headset)*", "give
latency and USB bandwidth impact").

| Living spec (`openspec/specs/`) | Covers |
|---|---|
| `nv-capture` | Video mode toggle; complete frames within the Quest's USB limit |
| `nv-exposure` | Auto gain, limits, low-light compensation, 30/20/10 fps |
| `nv-view-alignment` | FOV trim, position offset, 180° rotation |
| `view-background` | Passthrough around the picture, opacity/off |
| `nv-controls` | Controls lock with the HUD |

| Change | State |
|---|---|
| `archive/2026-12-09-add-nv-auto-gain` | done |
| `archive/2026-12-09-add-video-modes-and-passthrough` | done |
| `add-thermal-camera` | proposed, 0/24 tasks; starts with a go/no-go hub spike |

CLI: `openspec list`, `openspec show <change>`, `openspec validate --strict` (OpenSpec CLI, `npm i -g
@fission-ai/openspec`).

OpenSpec is baked into the repo: `openspec/config.yaml` (project context and rules), the living specs, the open and
archived changes, and the generated workflow skills for coding agents in `.claude/skills/` and `.agents/skills/`
(`openspec-explore`, `openspec-propose`, `openspec-apply-change`, `openspec-update-change`, `openspec-sync-specs`,
`openspec-archive-change`). To regenerate the skills for another tool, run `openspec init` or `openspec update`.

Typical flow for a new feature:

1. **Explore** the idea and its constraints (`openspec-explore`).
2. **Propose** a change: `openspec/changes/<name>/` with `proposal.md`, spec deltas, `design.md` and `tasks.md`.
3. **Apply** it task by task; every task group lands its own unit tests. Steps that need the headset, a camera or
   darkness are marked *(on headset)*.
4. **Archive** it when done: the spec deltas merge into `openspec/specs/`.

Keep `README.md`, `docs/controls.md` and the specs in sync when behaviour changes.

---

## Continuing the project: what you need

**Accounts and devices**
- A Meta Quest 3 in **developer mode** (Meta developer account + Meta Horizon phone app).
- The NV camera (or any UVC camera; add its VID/PID to `android/nvuvc/src/main/res/xml/device_filter.xml` and
  `NvCamera.VENDOR_ID/PRODUCT_ID`), a certified USB 3 C-to-C cable, and a printed mount.
- For thermal work: an InfiRay P2 Pro and a powered USB 3 USB-C hub with PD pass-through.
- A dark room (and ideally an 850 nm illuminator) for the night tests.

**Software:** see [Prerequisites](#prerequisites). Windows was used throughout; macOS/Linux should work for the
Android part (`gradlew`) and Unity, but the batch commands in this README assume Windows.

**Optional:** the OpenSpec CLI (2.3.0) for spec work; Meta Quest Developer Hub for adb, logs and screenshots.

**Where to start reading:** this README → `docs/controls.md` → `openspec/specs/` → `openspec/changes/add-thermal-camera/`
→ `openspec/changes/archive/` (why) → `android/nvuvc/src/main/cpp/nvuvc_jni.c` and
`unity/NVViewer/Assets/NV/Scripts/NvControls.cs` (how).

**Not in the repo** (by design or not yet): the Meta SDK binaries (restored by Unity's package manager), signing
keys, `android/local.properties` (machine-specific), and STL exports of the mount (the STEP files are the source).

---

## Roadmap

1. **Thermal camera** (`openspec/changes/add-thermal-camera`): two cameras through a hub with independent
   lifecycles, P2 Pro decode to °C, palettes and range modes, shutter (CAL) cue, and view modes NV / thermal /
   picture-in-picture / fused with saved overlay alignment. Prior art: rotorB's [InfiRay P2 Pro thermal camera
   viewer](https://github.com/rotorB/infiray-p2-pro-thermal-camera-viewer) streams the P2 Pro on Quest 3.
2. **Dark-use checks:** keep rendering with tracking lost; HUD brightness; stock lens vs 16 mm f/1.4,
   with and without an 850 nm illuminator.
3. **Latency:** internal timing (`NVLAT` log), glass-to-glass LED test, MJPEG vs YUY2.
4. **Measure the true FOV** of each lens and check whether the camera's 720p mode crops (then 720p needs its own FOV).
5. **Rotational reprojection** of the head-locked picture using the head pose at capture time (works on the IMU even
   without 6DOF tracking), to hide most of the lag during head turns.
6. **Hardware MJPEG decode** (MediaCodec → external texture) for 1080p60 MJPEG.
7. **Release hardening:** build libusb as a separate shared library (simpler LGPL relinking) and sign release APKs
   with a dedicated release key instead of the debug key.

---

## Licences and credits

**Free for noncommercial use, not for resale.**

- **Code and docs:** [PolyForm Noncommercial License 1.0.0](LICENSE). Anyone may use, study, change and share Quest NV
  for personal use, hobby projects, research and education, and so may charities, schools, public research and
  public-safety organisations. **Selling it or anything made from it** (for example a re-skinned copy on the Meta
  Horizon Store, App Lab or SideQuest), charging for access, or using it in a paid product or service needs separate
  written permission from the copyright holder. Ask through the project's GitHub page.
- **Mount designs** (`hardware/`): [CC BY-NC-SA 4.0](hardware/LICENSE.md). Print and remix freely for noncommercial
  use; share remixes under the same licence; no selling prints or kits without permission.
- **Third-party components** keep their own licences: libusb LGPL-2.1, libuvc BSD-3-Clause (our patch to it is under
  the same BSD terms), Meta XR Core SDK under Meta's terms (not redistributed here). Details and what a distributor has
  to do: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- Thanks to rotorB's [InfiRay P2 Pro thermal camera viewer](https://github.com/rotorB/infiray-p2-pro-thermal-camera-viewer) for the thermal findings the thermal plan
  builds on. It is a separate project and is not included in this repository.

Note: noncommercial licences are not "open source" in the OSI sense, so GitHub shows the licence as "Other".

### Contributing

Contributions are welcome. By submitting a contribution you agree that it is licensed under the same terms as the
file you change (PolyForm Noncommercial 1.0.0, or CC BY-NC-SA 4.0 under `hardware/`). You also allow the copyright
holder to include it in separately granted commercial licences, so a commercial licence for the whole project stays
possible.
