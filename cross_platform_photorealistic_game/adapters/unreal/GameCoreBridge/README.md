# Unreal Engine adapter plugin

Copy/enable this plugin in a UE5 project under Plugins/GameCoreBridge. Add UGameCoreWorldComponent to a player Pawn or Character, forward movement/jump/interact input to its public methods, and let the component advance the shared C++ world at sixty fixed steps per second. It synchronizes the authoritative core transform to its owning actor and persists the shared snapshot under the project's Saved directory.

This is source scaffolding only. No UE5 editor/toolchain was found and this module has not yet been compiled or run in Unreal.
