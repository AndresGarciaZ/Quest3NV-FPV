# Spec Delta

## RENAMED Requirements

- FROM: `### Requirement: Frame-rate choice of 30 or 20 fps`
- TO: `### Requirement: Frame-rate choice of 30, 20 or 10 fps`

## MODIFIED Requirements

### Requirement: Frame-rate choice of 30, 20 or 10 fps
The wearer SHALL be able to cycle the camera through 30, 20 and 10 fps with one button, in the current video mode.
Switching SHALL restart the stream within about 2 seconds with the same exposure, gain and auto gain settings, and the
choice SHALL be saved. If the chosen rate is missing in the current mode, the viewer SHALL use the nearest rate below
it (else the lowest above) and the HUD SHALL say the chosen rate is not available.

#### Scenario: Switching to 20 fps
- **WHEN** the wearer presses the frame-rate button while streaming at 30 fps
- **THEN** the image restarts at 20 fps within about 2 seconds, the HUD shows about 20 fps, and the one-frame
  exposure limit becomes 50 ms

#### Scenario: Choice survives a restart
- **WHEN** the wearer chose 20 fps and later restarts the app
- **THEN** the camera opens at 20 fps

#### Scenario: One-frame exposure follows the rate
- **WHEN** the wearer switches to 10 fps with the exposure limit at one frame
- **THEN** the exposure limit becomes 100 ms
