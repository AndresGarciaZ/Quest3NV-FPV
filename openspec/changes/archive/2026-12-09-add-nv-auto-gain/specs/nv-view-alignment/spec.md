# Spec Delta

## Purpose

Where the night-vision image sits in the wearer's view and how big it is, so it can be calibrated to overlay the
real world 1:1 even when the camera mount is not aimed exactly along the headset's view.

## ADDED Requirements

### Requirement: FOV size trim
The wearer SHALL be able to trim the image's horizontal and vertical field of view by holding the left grip and
moving the left stick, in 0.1° steps, kept between 10° and 110°. The trim SHALL be saved.

#### Scenario: Trimming the size
- **WHEN** the wearer holds the left grip and pushes the left stick right
- **THEN** the image widens by 0.1° per step and the HUD shows the new field of view

### Requirement: Position offset for mount calibration
The wearer SHALL be able to move the image left/right and up/down by holding the right grip and moving the right
stick. The image moves in 0.1° steps of view angle, holding the stick repeats the step, and the offset is kept within
±10° on each axis. The image SHALL keep its size and distance while it moves, and SHALL stay head-locked. While the
right grip is held, the right stick SHALL NOT change exposure, gain or the brightness target.

#### Scenario: Correcting a mount aimed slightly low
- **WHEN** the camera is mounted so the image sits below the real-world objects, and the wearer holds the right grip
  and pushes the right stick up
- **THEN** the image moves up 0.1° per step until it lines up, and the HUD shows the offset in degrees

#### Scenario: Offset is bounded
- **WHEN** the wearer keeps pushing the stick after the offset reaches 10°
- **THEN** the image stops moving and stays at 10°

### Requirement: Offset is saved and can be reset
The position offset SHALL be saved and restored at the next launch. Holding the right grip and clicking the right
stick SHALL reset the offset to 0°, 0°.

#### Scenario: Offset survives a restart
- **WHEN** the wearer has calibrated the offset and restarts the app
- **THEN** the image appears at the same offset

#### Scenario: Reset
- **WHEN** the wearer holds the right grip and clicks the right stick
- **THEN** the image returns to the centre of the view
