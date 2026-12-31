# Unreal Engine adapter plugin

From the canonical repository, run `python3 scripts/stage_unreal_plugin.py /path/to/UEProject/Plugins/GameCoreBridge` (the destination must not exist). This stages an independent plugin with exact copies of the three shared C++ source headers/translation unit; the build rules select the bundled core when the canonical checkout is unavailable. Do not copy the plugin directory alone: its original source layout refers to the sibling `core` directory. Add UGameCoreWorldComponent to a player Pawn or Character, forward movement/jump/interact input to its public methods, and let the component advance the shared C++ world at sixty fixed steps per second. It synchronizes the authoritative core transform to its owning actor and persists the shared snapshot under the project's Saved directory.

This is source scaffolding only. No UE5 editor/toolchain was found and this module has not yet been compiled or run in Unreal.

The UnrealBuildTool-owned `Private/GameCoreCore.cpp` translation unit already includes `game_core.cpp` from the selected include directory. Merely copying the source is insufficient: the staged plugin test now actually compiles this wrapper and verifies that the shared world symbols are defined. UE5 Header Tool and engine linking still require an authorized target-host build.
