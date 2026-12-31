# Engine and toolchain compatibility snapshot

ThinkStation was directly inspected on 2026-12-27. Verified installs: Unreal Engine 5.5 at D:/Games/UE_5.5, Unreal Engine 5.2 at C:/Games/UE_5.2, Unity 6000.7.0f1 and 6000.0.3f1, Quixel Bridge 5.5/5.2 and Fab 5.5 integration. Unreal launcher registration was checked in C:/ProgramData/Epic/UnrealEngineLauncher/LauncherInstalled.dat. ThinkStation GPU was reported as RTX 2080 8 GB with about 28 GB RAM. These are historical verified findings, not a fresh 2026-12-29 inspection.

The ThinkStation Unity 6000.7.0f1 batch-mode native adapter contract previously passed twice, proving the x64 GameCore.dll loaded and the shared C++ movement/collision/jump contract executed. The current expanded runtime scene and interaction/save-load contract have not yet been rerun in Unity.

Nitro has Unity Hub but no discoverable Unity editor binary. Nitro's prior UE5 search found no editor, but the latest full Nitro filesystem inventory has not been completed. Do not claim a current Nitro UE5 absence based only on that older search.

The portable core is C++14-compatible. ThinkStation's Strawberry GCC 4.9.2 is 32-bit and cannot produce the x64 Unity plugin; the Windows native adapter uses the installed Visual Studio x64 toolchain. The base portable core was previously tested on Nitro. The expanded interaction/C ABI contract in this increment was run on Raspi (ARM64), not Nitro; a fresh Nitro run is still pending authorized machine access.

Neither UE5 adapter compilation nor a UE5 playable scene has yet been run. The Unreal plugin is source scaffolding only.

The shared C ABI contract is owned by core/game_core_c.h and is consumed by both engine adapters; Unity exports the implementation and Unreal can include the same neutral header without depending on the Unity adapter directory. The shared C ABI exposes GameCorePlayerState and an interactable-state query for engine-neutral consumers. The Unity native bridge exports these functions. The current Unreal plugin instead compiles the same authoritative C++ core directly and reads its player state; the separate Unreal adapter header declares a compatible C ABI state boundary, but that header is not yet wired into the Unreal plugin. The C ABI contract tests verify bridge values, null-argument rejection, and airborne state. Actual Unreal editor compilation and runtime verification remain pending.

Coordinate contract: the portable core stores world positions in meters using Y-up, Z-forward, right-handed neutral coordinates. Unity consumes the numeric position directly; Unreal uses the shared conversion utility to map neutral (X,Y,Z) to engine (X,Z,Y), and Unreal ground-plane X/Y input is converted back to neutral X/Z. These conversions are unit-tested in the portable core.


The workshop's forty-five visual-only box elements are now defined once by `gamecore::workshop_presentation_boxes()` in the shared C++ core. Unity consumes the same entries through `gamecore_presentation_box_count` and `gamecore_presentation_box`; Unreal consumes the C++ table directly. Both therefore share neutral-space names, centers and dimensions without maintaining separate engine-side geometry constants. The C ABI rejects invalid indices, null buffers and undersized name/geometry buffers. This is verified by the portable C ABI contract test and source checks, not by a fresh Unity or Unreal graphical build.
