# nv-controls Specification

## Purpose

Controller behaviour that applies to every control.

## Requirements

### Requirement: Controls lock with the HUD
Hiding the HUD SHALL lock every control except the HUD button and the save button, so a bumped stick or button in
the dark cannot change the picture. Showing the HUD SHALL unlock them. A stick held while locked SHALL NOT act when
the controls unlock. The HUD SHALL be visible (unlocked) when the app starts.

#### Scenario: Bump while locked
- **WHEN** the HUD is hidden and the wearer accidentally pushes the right stick
- **THEN** exposure and gain do not change

#### Scenario: Unlock
- **WHEN** the wearer presses the HUD button
- **THEN** the HUD appears and the controls work again
