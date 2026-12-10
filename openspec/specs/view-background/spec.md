# view-background Specification

## Purpose

What the wearer sees around the camera picture: the Quest's own passthrough view of the surroundings, or black.

## Requirements

### Requirement: Passthrough around the picture
The viewer SHALL show the Quest passthrough view in the area around the camera picture. The camera picture and the
HUD SHALL always be drawn on top of the passthrough, and the passthrough SHALL NOT show through the camera picture.
Passthrough SHALL be on at full opacity on first launch.

#### Scenario: Room visible around the NV picture
- **WHEN** the viewer starts in a lit room with passthrough on
- **THEN** the wearer sees the room around the head-locked NV picture, and the NV picture stays opaque

### Requirement: Passthrough opacity and off switch
The wearer SHALL be able to change the passthrough opacity from 0 to 1 in 0.1 steps (left trigger + left stick
up/down) and switch it off and back to the last opacity with one click (left trigger + left stick click). At
opacity 0 the surround SHALL be black and passthrough SHALL be paused. The setting SHALL be saved. The HUD SHALL show
the opacity, "off", or that passthrough is not available.

#### Scenario: Going dark
- **WHEN** the wearer clicks the left stick while holding the left trigger with passthrough at 0.7
- **THEN** the surround turns black and the HUD shows "PT off"

#### Scenario: Back on
- **WHEN** the wearer clicks again
- **THEN** passthrough returns at 0.7
