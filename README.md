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

> **Curious about the original?** This app comes from **[Quest NV by KaiSuomi-hub](https://github.com/KaiSuomi-hub/Quest3NV)**,
> which turns the Quest 3 into head-worn night vision. Go and have a look!

## Download

**[NVViewer-FPV-0.6.3.apk](https://github.com/AndresGarciaZ/Quest3NV-FPV/releases/tag/v0.6.3-fpv)** (test build). Install it
with SideQuest, allow it under *Settings > Privacy & Safety > App Permissions > Connected Cameras*, open it and then
plug in the receiver.

## What this edition changes

- **Colour** picture instead of black and white.
- **720x480 MJPEG at 60 fps** by default, which fits USB 2 receivers. Falls back to 720x576 or 720p at 60 fps.
- **Recording** of the drone picture only (H.264, no sound) to `Movies/QuestFPV`, in 2-minute files.
- **Right controller only**: everything needed in flight is on it.
- Black background or adjustable passthrough, resizable picture, one-press reset.
- Lower latency path and an on-screen `app=` figure: time from the USB frame arriving to the app picking it up.
- Asks the headset to hide the boundary, and silences the receiver's USB audio.

## Controls (right controller)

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

Settings are saved when you leave the app. The full list, with the optional left-controller extras, is in
[LEEME-FPV.md](LEEME-FPV.md) (Spanish).

## What has been tested

By one person, with one Quest headset and one generic MacroSilicon "OTG" 5.8 GHz receiver (USB 2, analog NTSC drone).

| Seen working in the headset | Details |
|---|---|
| Receiver detected, colour picture | no-signal screen and live drone picture on the bench |
| 720x480 MJPEG at 60 fps | 60.0 fps received on the no-signal screen |
| App delay (`app=`) | 5 to 8 ms, without the receiver and the display |
| Picture stays centred when turning the head | |
| Black background and darkened surroundings | |
| Resize, change width, move and reset the picture | |
| Headset boundary hidden | also with a black background |
| Recording | short clips, saved and played back |
| Right controller only | |

| Not tested yet |
|---|
| **Flying with it** |
| **Total latency**, from drone camera to eye (the receiver was sold as about 100 ms) |
| Recordings longer than 2 minutes, which are split into several files |
| Other receivers, headset models, PAL cameras and digital systems |
| Fallback to 720x576 / 720p, and uncompressed YUY2 |
| Camera gain, exposure and auto gain: this receiver has no gain control |
| Unplugging and reconnecting during use |
| Whether silencing the receiver's USB audio removes its noise in every case |

Automatic tests on the PC, without a headset: 48 for the Android library and 50 for the Unity app, all passing.

> **Safety.** The boundary is hidden, also with a black background: use it **seated**. Follow your local rules, keep a
> spotter with direct sight of the drone, and measure the latency of your own setup before flying with it. The Meta
> button opens the system menu and can interrupt the picture.

## Licence

[PolyForm Noncommercial 1.0.0](LICENSE), like the original: free to use, change and share, **not to sell**. Third-party
components keep their own licences: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Building from source

You need Unity **6000.6.12f1** with Android Build Support, OpenJDK, SDK and NDK. On Windows, clone to a short path.

```sh
git clone --recurse-submodules https://github.com/AndresGarciaZ/Quest3NV-FPV.git quest-fpv && cd quest-fpv
scripts/apply-patches.sh        # Windows: scripts/apply-patches.ps1

# AP = <Unity>/Editor/Data/PlaybackEngines/AndroidPlayer, JAVA_HOME = $AP/OpenJDK
# android/local.properties:  sdk.dir=<AP>/SDK   and   nv.ndk.dir=<AP>/NDK   (one per line, forward slashes)
cd android
./gradlew :nvuvc:testDebugUnitTest :nvuvc:assembleRelease
cp nvuvc/build/outputs/aar/nvuvc-release.aar ../unity/NVViewer/Assets/Plugins/Android/
cd ..

Unity -batchmode -projectPath unity/NVViewer -buildTarget Android -runTests -testPlatform EditMode -testResults results.xml
Unity -batchmode -quit -projectPath unity/NVViewer -buildTarget Android -executeMethod NV.EditorTools.NvBuild.SetupScene
Unity -batchmode -quit -projectPath unity/NVViewer -buildTarget Android -executeMethod NV.EditorTools.NvBuild.BuildApk
# -> unity/NVViewer/Builds/NVViewer-FPV-<version>.apk
```

## About the original project

The app is built on Quest NV, a night-vision viewer, so its code is here too. Its documentation was moved to
[docs/original](docs/original/README.md). `hardware/` (camera mount) and `openspec/` (design notes) also belong to the
original and are not needed for FPV.
