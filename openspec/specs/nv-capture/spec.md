# nv-capture Specification

## Purpose

Which video modes the night-vision camera streams in, and how the USB transfer is sized so every frame arrives
complete on the Quest 3.

## Requirements

### Requirement: Video mode toggle
The wearer SHALL be able to switch, with one button, between a sharp mode (1920×1080 MJPEG) and a low-latency mode
(1280×720 uncompressed YUY2), both at the chosen frame rate. Switching SHALL restart the stream within about
2 seconds with the same exposure, gain and auto gain settings. The choice SHALL be saved and re-applied after the
camera reconnects. The HUD SHALL show which mode is selected and which mode is actually streaming.

#### Scenario: Switching to the low-latency mode
- **WHEN** the viewer streams 1080p MJPEG at 30 fps and the wearer presses the video mode button
- **THEN** the picture blanks briefly and returns as 720p YUY2 at 30 fps, and the HUD shows "720p YUY2"

#### Scenario: Requested rate missing in that format
- **WHEN** the camera offers 720p YUY2 only at 10 fps (USB 2 link) and the wearer asks for 720p YUY2 at 30 fps
- **THEN** the viewer streams 720p MJPEG at 30 fps instead of 720p YUY2 at 10 fps

### Requirement: Complete frames within the headset's USB limit
The viewer SHALL size the isochronous USB transfer to the mode's real data rate and SHALL NOT use a transfer setting
larger than the Quest 3 can receive (24 576 bytes per 125 µs interval), so uncompressed frames arrive complete. Modes
that need more than that (1920×1080 YUY2 at 60 fps) SHALL NOT be offered by the video mode toggle.

#### Scenario: 720p60 uncompressed
- **WHEN** the camera is on a USB 3 link and the viewer streams 1280×720 YUY2 at 60 fps
- **THEN** every frame arrives with all 1 843 200 bytes and none are dropped for lack of bandwidth

#### Scenario: MJPEG unaffected
- **WHEN** the viewer streams 1080p MJPEG
- **THEN** frames arrive complete as before, using a smaller transfer setting
