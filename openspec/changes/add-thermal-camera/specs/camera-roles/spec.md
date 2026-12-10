# Spec Delta

## Purpose

Lets the app use an NV camera and a thermal camera at the same time on one headset port, identifying each by what it is rather than by plug order, and keeping each running independently.

## ADDED Requirements

### Requirement: Identify camera roles
The app SHALL assign the NV role to a UVC device matching the NV camera's VID/PID (0x1BCF/0x2D50), and the thermal role to a UVC device matching the P2 Pro's VID/PID (0x0BDA/0x5830) that also offers a 256×384 mode. Assignment SHALL NOT depend on plug or enumeration order.

#### Scenario: Both cameras behind a hub
- **WHEN** the NV and thermal cameras are attached through a hub in either order
- **THEN** the NV feed is the 1920×1080 camera and the thermal feed is the 256×192 camera

#### Scenario: Unknown extra video device
- **WHEN** a third UVC device that matches neither role is attached
- **THEN** the app ignores it and the HUD does not list it as a camera

#### Scenario: Generic webcam with the same Realtek IDs
- **WHEN** a webcam reporting VID 0x0BDA / PID 0x5830 but without a 256×384 mode is attached
- **THEN** the app does not treat it as the thermal camera

### Requirement: Independent camera lifecycle
Each camera SHALL request permission, open, stream, and recover from unplug on its own; a failure or absence of one camera MUST NOT stop or stall the other.

#### Scenario: Thermal unplugged while viewing
- **WHEN** the thermal camera is unplugged while both are streaming
- **THEN** the NV image keeps updating without a pause longer than one frame and the HUD shows "THERMAL: NO CAMERA"

#### Scenario: Camera re-attached
- **WHEN** a previously unplugged camera is plugged back in
- **THEN** it resumes streaming within 5 seconds without restarting the app

### Requirement: Single-camera compatibility
With only the NV camera attached, the app SHALL behave as the single-camera viewer does, with no thermal-related errors shown.

#### Scenario: NV only, no hub
- **WHEN** only the NV camera is plugged directly into the headset
- **THEN** the app starts in NV-only view and the HUD shows "THERMAL: not attached" in the status line, not as an error

### Requirement: Per-camera status
The HUD SHALL show each camera's state (streaming with measured fps, no permission, no camera, error) on its own line.

#### Scenario: Permission missing for one camera
- **WHEN** Connected Cameras permission covers the NV camera but the thermal camera's USB permission was declined
- **THEN** the NV feed streams and the thermal line names the permission the wearer must grant
