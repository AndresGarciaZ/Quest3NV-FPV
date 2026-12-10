# Spec Delta

## Purpose

Defines what the wearer sees when one or both cameras are attached, how they switch between views, and how the thermal image lines up with the NV image.

## ADDED Requirements

### Requirement: Selectable view modes
The app SHALL offer NV only, thermal only, picture-in-picture (thermal inset on NV) and fused (thermal over NV) views, cycled by one controller button; modes that need a missing camera SHALL be skipped.

#### Scenario: Cycle with both cameras
- **WHEN** both cameras stream and the wearer presses the mode button four times
- **THEN** the view goes NV → thermal → picture-in-picture → fused → NV

#### Scenario: Cycle with NV only
- **WHEN** only the NV camera streams and the wearer presses the mode button
- **THEN** the view stays NV only and the HUD briefly shows "thermal camera not attached"

### Requirement: True-scale views
Each full-view image SHALL be head-locked and drawn at its own camera's measured FOV (1:1), over the passthrough background (or black when passthrough is off), with tracking on or off.

#### Scenario: Thermal only view size
- **WHEN** the thermal-only view is shown with the assumed 56°×42.2° camera
- **THEN** the image subtends 56° horizontally in the headset

#### Scenario: Tracking lost
- **WHEN** headset tracking is lost in darkness
- **THEN** every view stays fixed in front of the eyes

### Requirement: Fused overlay
In fused view the NV image SHALL be the base and thermal SHALL be drawn over it, cropped to the NV field, with hot areas coloured and cool areas transparent; the wearer SHALL be able to change the overlay strength.

#### Scenario: Warm target in fused view
- **WHEN** a warm animal stands in an NV-lit field in fused view
- **THEN** the animal is tinted with the palette's hot colour and the surrounding NV detail remains visible

### Requirement: Overlay alignment
The wearer SHALL be able to nudge the thermal overlay's horizontal and vertical offset and scale with the controller; the values SHALL persist on the headset and be resettable.

#### Scenario: Align at a set distance
- **WHEN** the wearer aligns a warm object at 25 m and restarts the app
- **THEN** the thermal overlay still sits on that object at 25 m

### Requirement: Picture-in-picture
In picture-in-picture view the thermal image SHALL appear as an inset in a corner of the NV view without covering its centre.

#### Scenario: Inset placement
- **WHEN** picture-in-picture is selected
- **THEN** the NV centre stays unobstructed and the thermal inset shows the full thermal frame
