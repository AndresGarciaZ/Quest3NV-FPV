# nv-view-alignment Specification

## Purpose

Where the night-vision image sits in the wearer's view and how big it is, so it can be calibrated to overlay the
real world 1:1 even when the camera mount is not aimed exactly along the headset's view.

## Requirements

### Requirement: FOV size trim
The wearer SHALL be able to trim the image's horizontal and vertical field of view by holding the left grip and
moving the left stick, in 0.1° steps, kept between 10° and 110°. The trim SHALL be saved.

#### Scenario: Trimming the size
- **WHEN** the wearer holds the left grip and pushes the left stick right
- **THEN** the image widens by 0.1° per step and the HUD shows the new field of view

### Requirement: Position offset for mount calibration
The wearer SHALL be able to move the image left/right and up/down by holding the right grip and moving the right
stick, in 0.1° steps of view angle (holding repeats), within ±180° left/right and ±90° up/down. The image SHALL keep
its size and distance and stay head-locked while it moves. While the right grip is held, the right stick SHALL NOT
change exposure, gain or the brightness target.

#### Scenario: Correcting a mount aimed slightly low
- **WHEN** the camera is mounted so the image sits below the real-world objects, and the wearer holds the right grip
  and pushes the right stick up
- **THEN** the image moves up 0.1° per step until it lines up, and the HUD shows the offset in degrees

#### Scenario: Offset is bounded
- **WHEN** the wearer keeps pushing the stick up after the offset reaches 90°
- **THEN** the image stops moving and stays at 90°

### Requirement: Offset is saved and can be reset
The position offset SHALL be saved and restored at the next launch. Holding the right grip and clicking the right
stick SHALL reset the offset to 0°, 0°.

#### Scenario: Offset survives a restart
- **WHEN** the wearer has calibrated the offset and restarts the app
- **THEN** the image appears at the same offset

#### Scenario: Reset
- **WHEN** the wearer holds the right grip and clicks the right stick
- **THEN** the image returns to the centre of the view

### Requirement: 180° rotation
The wearer SHALL be able to turn the picture by 180° (left grip + left stick click), for a camera mounted upside
down. The change SHALL be immediate, without restarting the camera, and SHALL be saved. It SHALL be on by default.

#### Scenario: Upside-down mount
- **WHEN** the camera is mounted upside down and the picture appears inverted, and the wearer holds the left grip and
  clicks the left stick
- **THEN** the picture turns upright at once and stays upright after an app restart
