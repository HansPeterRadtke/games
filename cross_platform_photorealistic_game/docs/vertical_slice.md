# Vertical-slice contract

The first cross-engine acceptance scene is deliberately small. A single player begins on one side of a solid fence. The authoritative core owns the player transform, velocity, grounded state, fixed-step update, collision and events. Unity and Unreal only present the resulting state and submit commands.

Acceptance checks are: direct movement stops at the fence; a jump creates a physical arc; movement while airborne can clear the fence; equivalent command sequences produce equivalent core state; a snapshot can be taken and reloaded without losing transform or world geometry; and engine presentation does not mutate authoritative state independently.

The next implementation step is native Unity binding against this contract, followed by an Unreal adapter once a UE5 installation is available.
