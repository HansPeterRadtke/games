# Canonical host setup — updated 2026-12-29

Nitro canonical games repository: /data/src/github/games, remote https://github.com/HansPeterRadtke/games, branch main. Project: cross_platform_photorealistic_game/.

ThinkStation canonical games repository: D:\data\src\github\games, cloned from the same remote on main. The last verified canonical ThinkStation checkout passed the shared native Unity contract.

ThinkStation Unity: 6000.7.0f1 is the verified engine. The project was verified to load the authoritative native C++ core through an x64 GameCore.dll compiled with the installed Visual Studio 2022 Community x64 C++ toolchain. The Unity contract passed twice, including native DLL loading, movement, collision, jump and jump-over-fence behavior.

ThinkStation Strawberry GCC 4.9.2 is 32-bit and is not suitable for the Unity x64 native plugin. The project uses the installed Visual Studio x64 compiler for the Windows Unity adapter while retaining C++14 compatibility for the shared core.

Nitro has GCC 13 and the portable core passes there. Nitro still has no discoverable Unity editor binary. ThinkStation Unreal Engine 5.5 and 5.2 were previously verified at D:/Games/UE_5.5 and C:/Games/UE_5.2; fresh current checks remain pending.

The previous standalone ThinkStation proof directories and transfer archive were removed after the canonical checkout and native Unity contract were verified. The canonical project and remote Git history are authoritative.

The Resource Broker project client returned project_client_refused_or_unverified during this work. No model or large rendering workload was launched under that refusal.


## ThinkStation historical inventory evidence (2026-12-27 to 2026-12-28; refresh still required)

A prior direct ThinkStation inspection verified Unreal Engine 5.5 at D:\Games\UE_5.5 and Unreal Engine 5.2 at C:\Games\UE_5.2. Epic Launcher registration was checked in C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat. Quixel Bridge 5.5 and 5.2 and Fab 5.5 integration were registered. This supersedes earlier incorrect notes claiming UE5 was absent; the installations are historical verified facts, not a fresh 2026-12-29 filesystem check.

A partial Megascans scan found 28 downloaded files (18 UAssets, 3 JPG and 7 JSON; about 0.107 GB) under C:\Users\Gaming\Documents\Megascans Library\Downloaded\UAssets. The identified downloads were one Small Concrete Planter Pack, one Skull and one Belvedere Granite asset. Bridge caches were about 0.086 GB. Plugin integration files under C:\Games\UE_5.2\Engine\Plugins\MegascansPlugin and ...\Plugins\Bridge\Content are not downloaded asset-library items and must not be double-counted. The scan was explicitly incomplete; this is not a full asset-library inventory. License/redistribution status was not established by that scan.

The ThinkStation was previously inspected as Windows with an RTX 2080 (8 GB) and approximately 28 GB RAM. Unity 6000.0.3f1 and 6000.7.0f1 were also found. These facts need a fresh read-only inspection before current use. Do not equate the broker's separate g3 Windows host record (Intel Graphics, 4-core/16.9-GB machine) with ThinkStation; it is not proven to be the same physical host.

## Current access boundary

The exact enrolled project client returned project_client_refused_or_unverified. Its source explicitly filters the owner-dynamic-* namespace out of the named-service resource roster, treating dynamic workers as non-production service identities. This permanent worker therefore cannot obtain a named-service booking through that client as currently configured. Read-only broker status is available, but does not grant machine access or authorize workloads. Do not bypass this filter or use remote machine tools until an authorized project booking/route exists.

## Target-host inspection

Before the first authorized target-host run, execute scripts/inspect_target_host.ps1 on Windows hosts or scripts/inspect_target_host.sh on Linux hosts from the canonical project checkout. The scripts record the actual host identity, operating system, GPU information where available, RAM, storage, Unity/Unreal/Blender discovery and Git state under artifacts/target-host-inspection.*. These records are execution evidence, not historical assumptions; do not substitute the older ThinkStation inventory for a fresh inspection.
\nThe same host inspection is available as scripts/inspect_target_host.ps1 for Windows targets.\n

## Host-specific runner boundary

Nitro is Linux. Use only a broker-authorized Linux inventory payload first;
never submit `run_unity_world_slice_on_host.ps1` there. A Linux Unity build
requires a verified Linux Editor and native compiler, and the player run needs
a real graphical session. ThinkStation is a separate Windows host that first
requires administrator enrollment and its own managed-job grant before the
PowerShell Windows runner may be considered. A grant on one host does not
authorize the other.
