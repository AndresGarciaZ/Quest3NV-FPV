# nv-exposure Specification

## Purpose

How the night-vision image's brightness is controlled: auto gain that holds a target brightness inside limits the
wearer sets, an opt-in low-light compensation that trades frame rate for light, and a choice of 30 or 20 fps.

## Requirements

### Requirement: Auto gain holds a target brightness
When auto gain is on, the viewer SHALL keep the image's average brightness near a wearer-set target without the
wearer touching exposure or gain. It SHALL change brightness smoothly and leave the settings alone while the scene
stays within a small band around the target.

#### Scenario: Walking into an unlit room
- **WHEN** auto gain is on and the wearer walks from a lit hallway into an unlit room
- **THEN** within about 3 seconds the image brightens back toward the target

#### Scenario: Stepping back into light
- **WHEN** auto gain is on and the scene becomes much brighter
- **THEN** the image darkens back toward the target and does not stay clipped white for more than about 1 second

#### Scenario: Steady scene does not pump
- **WHEN** auto gain is on and the scene's brightness is steady
- **THEN** exposure and gain stay unchanged and the image brightness does not visibly oscillate

#### Scenario: Wearer changes the target
- **WHEN** auto gain is on and the wearer pushes the right stick up or down
- **THEN** the brightness target goes up or down one step, the HUD shows the new target, and the image follows it

### Requirement: Exposure is spent before gain
To brighten, auto gain SHALL lengthen exposure up to the exposure limit before raising gain, since gain adds noise.
To darken, it SHALL lower gain before shortening exposure.

#### Scenario: Dark room order
- **WHEN** auto gain brightens a dark scene
- **THEN** the HUD shows exposure reaching its limit before gain starts to rise

#### Scenario: Bright scene order
- **WHEN** auto gain darkens a bright scene while gain is above its minimum
- **THEN** gain falls to its minimum before exposure shortens

### Requirement: Auto gain can be switched on and off
The wearer SHALL be able to turn auto gain on and off with one button. Turning it off SHALL leave exposure and gain
at their current values, and the right stick then steps them by hand as before. The on/off state SHALL be saved and
restored at the next launch. On a first launch auto gain is off.

#### Scenario: Toggle to manual keeps the picture
- **WHEN** auto gain is on and the wearer presses the auto gain button
- **THEN** the HUD shows MAN, the image keeps its current brightness, and the right stick steps gain (up/down) and
  exposure (left/right) by hand

### Requirement: Wearer-set gain and exposure limits
The wearer SHALL be able to set a maximum gain and a maximum exposure in the headset. Neither auto gain nor manual
stepping SHALL go above them. While low-light compensation is off, the exposure limit SHALL never be longer than one
frame time at the active frame rate. The limits SHALL be saved. On a first launch they are the camera's maximum gain
and one frame time.

#### Scenario: Gain limit caps auto gain
- **WHEN** the wearer has lowered the gain limit and auto gain is on in a dark room
- **THEN** gain stops at the limit, the HUD shows gain at the limit, and the image stays darker than the target
  rather than becoming noisier

#### Scenario: Lowering a limit below the current value
- **WHEN** the current gain or exposure is above a limit the wearer has just lowered
- **THEN** the value is brought down to the new limit immediately

#### Scenario: Exposure limit with compensation off
- **WHEN** low-light compensation is off and the wearer tries to raise the exposure limit beyond one frame time
- **THEN** the limit stays at one frame time (33.3 ms at 30 fps, 50 ms at 20 fps)

### Requirement: Low-light compensation is opt-in
Low-light compensation SHALL be off by default and switched by the wearer with one button. While it is off, the
frame rate SHALL stay at the chosen rate whatever the exposure and gain. While it is on, the exposure limit MAY be
raised past one frame time, up to 200 ms, and the camera MAY lower its frame rate to fit the exposure. The HUD SHALL
show DIM while it is on and SHALL show the actual frame rate. The setting SHALL be saved.

#### Scenario: Default keeps the frame rate
- **WHEN** the app is launched for the first time in a dark room with auto gain on
- **THEN** low-light compensation is off and the HUD keeps showing about 30 fps (or 20 fps if chosen)

#### Scenario: Turning compensation on in the dark
- **WHEN** the wearer turns low-light compensation on and raises the exposure limit past one frame time
- **THEN** the HUD shows DIM, the image gets brighter, and the HUD's fps drops to match the longer exposure

#### Scenario: Turning compensation off
- **WHEN** low-light compensation is turned off while exposure is longer than one frame
- **THEN** exposure and the exposure limit drop to one frame time and the frame rate returns to the chosen rate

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
