# Vertical-slice contract

The first low-detail Unity scene is procedurally assembled at runtime: a walkable capsule character, follow camera, ground, fence, workshop, workbench, directional light and one interactable artifact. WASD/arrows move, Space jumps, E interacts, F5 saves, and F9 restores the world snapshot. The C++ core owns character movement, gravity, collision, interaction range and persistent interaction state; Unity owns presentation, camera and input.

The C ABI test covers movement, collision, jumping, interaction range and one-shot activation, plus save/reload of both player transform and activated-object state. The Unity editor contract invokes the same native binary and checks the same behavior. The Windows build script creates an empty workshop scene, adds it to build settings, and builds a standalone x64 executable.

The equivalent Unreal adapter remains unimplemented beyond the initial boundary scaffold because UE5 has not been verified installed on either target. No cross-engine playable parity is claimed yet.


Historical host evidence correction: ThinkStation Unreal Engine 5.5 and 5.2 were directly verified on 2026-12-27 at D:/Games/UE_5.5 and C:/Games/UE_5.2. The earlier statement that neither target had UE5 was incorrect; the Nitro UE5 absence was the only prior negative discovery. A fresh ThinkStation check is pending authorized machine access.

Snapshot import is transactional and bounded: invalid, truncated, oversized, or trailing-content saves are rejected without changing the existing world. Current snapshots include interactable activation state; old snapshots without that section are not accepted. The Raspi C++ and C ABI tests exercise rollback on malformed input.

Save snapshots now carry an explicit GCGS1 format marker; the loader rejects the wrong format before allocating or mutating world state.

The shared simulation now has a deterministic replay contract: running the same six-hundred-tick command sequence twice produces byte-identical snapshots. The local stress harness also ran one hundred twenty thousand simulation steps against thirty-two static colliders at about 3.91 million simulation steps per second on the current ARM64 host, approximately 0.000256 milliseconds per step. This is a core-simulation measure, not a rendered frame-time claim.

The deterministic replay regression now enforces a fixed FNV-1a digest of the complete six-hundred-tick snapshot, rather than relying on `assert`, which is disabled by the Release build's `NDEBUG` flag. The expected digest on the verified ARM64 build is `7084761088992230480`. A deliberate one-bit change to the expected digest was rejected by the executable, proving the regression check is active in Release. This is a byte-level snapshot regression baseline, not a claim of bitwise identity across untested compilers and platforms.

The standalone low-resolution world-slice runner is now an executable proof of the complete shared-domain loop: character movement through a bounded environment, two jumps, interaction with an object, snapshot save, snapshot reload, and verification of restored player and interaction state. On the current ARM64 verification host it completed at player position (3.650, 0.000, 0.000), with interaction and persistence both true, using a 256-byte save snapshot. This is the platform-neutral gameplay slice; it is not a substitute for the Unity-rendered target-host proof.

The Unity player now includes an opt-in executable smoke mode (--world-slice-smoke) that checks the instantiated ground, fence, workshop, workbench, artifact, player, and camera, then runs the shared native gameplay contract and logs WORLD_SLICE_PLAYER_PASS. scripts/verify_unity_player_windows.ps1 runs the built Windows player with a bounded timeout, requires a successful exit and that exact marker, and reports the executable SHA-256. These are new verification facilities, not yet run on ThinkStation; a successful source check is not a Unity build or player run.

The shared workshop slice is now defined once in the portable core (WorldSliceLayout plus populate_workshop_slice) and consumed by the Unity native adapter and Unreal component. Engine presentation may differ, but collision and interactable placement no longer depend on duplicated adapter constants.
\nUnity now requests the ground, fence, workshop and artifact positions from the native core through a C ABI geometry query. This removes the remaining duplicated scene-placement literals for these objects; the C ABI contract verifies the returned bounds and rejects invalid indices and undersized buffers. Engine execution is still required to prove the rendered result.\n