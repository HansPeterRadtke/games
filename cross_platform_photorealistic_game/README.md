# Canonical cross-platform photorealistic game foundation

The core directory is the authoritative engine-neutral simulation. Unity and Unreal consume it through adapters; rendering is never the source of game truth.

The low-detail Unity scene is now authored as a procedural runtime slice with a capsule character, follow camera, ground, low fence, workshop, workbench, interactable artifact, keyboard movement/jump, and save/load controls. The portable core owns movement, gravity, collision, interaction range and persistent state. The new expanded scene and interaction/save-load path still need an authorized Unity rerun; the earlier ThinkStation Unity native bridge test verified movement, collision and jumping only.

The stable project layout is core/, adapters/, assets/, tests/, scripts/, docs/, and engine-unity/. Unreal has a UE5 plugin adapter source scaffold; it has not yet been compiled or run in UE5.

A small genuinely interactive **text-only** workshop game is available as
`portable_game_cli` in the portable CMake build. Run the executable in a
terminal and enter `help` for commands. `move X Z TICKS` advances the same
shared C++ simulation as Unity and Unreal; `jump`, `interact`, `save PATH`,
`load PATH` and `status` exercise the real workshop world and its collectible.
The executable can also read a script from standard input. Its integration
test performs movement, jumping, actual artifact collection, saving, moving
away and restoration. This is a usable native text interface, **not** a
Unity/Unreal graphical build or evidence of target-host acceptance.
