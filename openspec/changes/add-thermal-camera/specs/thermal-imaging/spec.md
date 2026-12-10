# Spec Delta

## Purpose

Turns the InfiRay P2 Pro's temperature stream into a clear image the wearer can read at a glance, with a choice of palettes and colour ranges, a temperature readout, and honest behaviour while the camera recalibrates.

## ADDED Requirements

### Requirement: Thermal capture
The app SHALL stream the thermal camera's 256×384 raw mode at its native rate (25 fps for the P2 Pro) and SHALL convert the 256×192 raw half to temperatures in °C before any colouring.

#### Scenario: Normal streaming
- **WHEN** the P2 Pro is attached and permitted
- **THEN** the HUD shows the thermal feed at about 25 fps and the decoded room temperatures lie in a plausible range (for example 15–30 °C indoors)

#### Scenario: Wrong frame size
- **WHEN** a frame arrives shorter than 256×384×2 bytes
- **THEN** the app discards it, keeps showing the last good thermal frame, and counts it in the HUD drop counter

### Requirement: Thermal palettes
The wearer SHALL be able to choose at least white-hot, black-hot and ironbow palettes; the choice SHALL persist across app restarts.

#### Scenario: Cycle palette
- **WHEN** the wearer presses the palette control
- **THEN** the thermal image switches to the next palette within one thermal frame

#### Scenario: Palette remembered
- **WHEN** the app is restarted
- **THEN** the thermal image uses the last chosen palette

### Requirement: Thermal colour range
The wearer SHALL be able to choose Auto (follows the scene's coldest and hottest values, smoothed so it does not flicker), Room (15–35 °C) or Wide (−20–150 °C) range; the HUD SHALL show the current range end values.

#### Scenario: Hot object enters view in Auto
- **WHEN** a person walks into a cool night scene with Auto range
- **THEN** the person appears at the hot end of the palette and the background stays visible, without the image flashing

#### Scenario: Fixed range
- **WHEN** Room range is selected
- **THEN** the palette maps 15 °C to its cold end and 35 °C to its hot end regardless of the scene

### Requirement: Spot temperature
The HUD SHALL show the temperature at the centre of the thermal image in °C, labelled as approximate.

#### Scenario: Reading a warm object
- **WHEN** the centre of the thermal view is on a palm
- **THEN** the HUD shows a value between 30 and 36 °C

### Requirement: Shutter recalibration
While the camera's automatic shutter is closed (the camera repeats its last frame for about half a second), the app SHALL mark the thermal image as recalibrating; the wearer SHALL be able to turn the automatic shutter off and back on.

#### Scenario: Shutter clicks
- **WHEN** the camera runs its periodic flat-field calibration
- **THEN** the HUD shows a "CAL" marker on the thermal line until fresh frames resume

#### Scenario: Auto-shutter off
- **WHEN** the wearer switches the automatic shutter off in settings
- **THEN** the camera stops its periodic calibration within 15 seconds of the switch, and the setting is re-applied each time the camera reconnects
