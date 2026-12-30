# Engine and toolchain compatibility snapshot

ThinkStation was directly inspected on 2026-12-27. Verified installs: Unreal Engine 5.5 at D:/Games/UE_5.5, Unreal Engine 5.2 at C:/Games/UE_5.2, Unity 6000.7.0f1 and 6000.0.3f1, Quixel Bridge 5.5/5.2 and Fab 5.5 integration. Unreal launcher registration was checked in C:/ProgramData/Epic/UnrealEngineLauncher/LauncherInstalled.dat. ThinkStation GPU was reported as RTX 2080 8 GB with about 28 GB RAM. These are historical verified findings, not a fresh 2026-12-29 inspection.

The ThinkStation Unity 6000.7.0f1 batch-mode native adapter contract previously passed twice, proving the x64 GameCore.dll loaded and the shared C++ movement/collision/jump contract executed. The current expanded runtime scene and interaction/save-load contract have not yet been rerun in Unity.

Nitro has Unity Hub but no discoverable Unity editor binary. Nitro's prior UE5 search found no editor, but the latest full Nitro filesystem inventory has not been completed. Do not claim a current Nitro UE5 absence based only on that older search.

The portable core is C++14-compatible. ThinkStation's Strawberry GCC 4.9.2 is 32-bit and cannot produce the x64 Unity plugin; the Windows native adapter uses the installed Visual Studio x64 toolchain. The base portable core was previously tested on Nitro. The expanded interaction/C ABI contract in this increment was run on Raspi (ARM64), not Nitro; a fresh Nitro run is still pending authorized machine access.

Neither UE5 adapter compilation nor a UE5 playable scene has yet been run. The Unreal plugin is source scaffolding only.

The shared C ABI now exposes GameCorePlayerState plus a stable interactable-state query. Unity and Unreal adapters can consume the same authoritative transform, velocity and grounded state without reimplementing simulation logic. The C ABI contract test verifies these bridge values against the existing authoritative getters.
