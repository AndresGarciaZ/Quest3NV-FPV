# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: 180° rotation
The wearer SHALL be able to turn the picture by 180° (left grip + left stick click), for a camera mounted upside
down. The change SHALL be immediate, without restarting the camera, and SHALL be saved. It SHALL be on by default.

#### Scenario: Upside-down mount
- **WHEN** the camera is mounted upside down and the picture appears inverted, and the wearer holds the left grip and
  clicks the left stick
- **THEN** the picture turns upright at once and stays upright after an app restart
