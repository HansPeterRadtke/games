# Vertical-slice contract

The first low-detail Unity scene is procedurally assembled at runtime: a walkable capsule character, follow camera, ground, fence, workshop, workbench, directional light and one interactable artifact. WASD/arrows move, Space jumps, E interacts, F5 saves, and F9 restores the world snapshot. The C++ core owns character movement, gravity, collision, interaction range and persistent interaction state; Unity owns presentation, camera and input.

The C ABI test covers movement, collision, jumping, interaction range and one-shot activation, plus save/reload of both player transform and activated-object state. The Unity editor contract invokes the same native binary and checks the same behavior. The Windows build script creates an empty workshop scene, adds it to build settings, and builds a standalone x64 executable.

The equivalent Unreal adapter remains unimplemented beyond the initial boundary scaffold because UE5 has not been verified installed on either target. No cross-engine playable parity is claimed yet.


Historical host evidence correction: ThinkStation Unreal Engine 5.5 and 5.2 were directly verified on 2026-12-27 at D:/Games/UE_5.5 and C:/Games/UE_5.2. The earlier statement that neither target had UE5 was incorrect; the Nitro UE5 absence was the only prior negative discovery. A fresh ThinkStation check is pending authorized machine access.

Snapshot import is transactional and bounded: invalid, truncated, oversized, or trailing-content saves are rejected without changing the existing world. Current snapshots include interactable activation state; old snapshots without that section are not accepted. The Raspi C++ and C ABI tests exercise rollback on malformed input.

Save snapshots now write GCGS2, including entity collision radius and height. The loader remains backward-compatible with GCGS1 (which receives the historical default dimensions), rejects invalid dimensions and malformed records before mutating world state, and preserves deterministic replay.

The shared simulation now has a deterministic replay contract: running the same six-hundred-tick command sequence twice produces byte-identical snapshots. The local stress harness also ran one hundred twenty thousand simulation steps against thirty-two static colliders at about 3.91 million simulation steps per second on the current ARM64 host, approximately 0.000256 milliseconds per step. This is a core-simulation measure, not a rendered frame-time claim.

The deterministic replay regression now enforces a fixed FNV-1a digest of the complete six-hundred-tick snapshot, rather than relying on `assert`, which is disabled by the Release build's `NDEBUG` flag. The expected digest on the verified ARM64 build is `7084761088992230480`. A deliberate one-bit change to the expected digest was rejected by the executable, proving the regression check is active in Release. This is a byte-level snapshot regression baseline, not a claim of bitwise identity across untested compilers and platforms.

The standalone low-resolution world-slice runner is now an executable proof of the complete shared-domain loop: character movement through a bounded environment, two jumps, interaction with an object, snapshot save, snapshot reload, and verification of restored player and interaction state. On the current ARM64 verification host it completed at player position (3.650, 0.000, 0.000), with interaction and persistence both true, using a 256-byte save snapshot. This is the platform-neutral gameplay slice; it is not a substitute for the Unity-rendered target-host proof.

The Unity player now includes an opt-in executable smoke mode (--world-slice-smoke) that checks the instantiated ground, fence, workshop, workbench, artifact, player, and camera, then runs the shared native gameplay contract and logs WORLD_SLICE_PLAYER_PASS. scripts/verify_unity_player_windows.ps1 runs the built Windows player with a bounded timeout, requires a successful exit and that exact marker, and reports the executable SHA-256. These are new verification facilities, not yet run on ThinkStation; a successful source check is not a Unity build or player run.

The shared workshop slice is now defined once in the portable core (WorldSliceLayout plus populate_workshop_slice) and consumed by the Unity native adapter and Unreal component. Engine presentation may differ, but collision and interactable placement no longer depend on duplicated adapter constants.
\nUnity now requests the ground, fence, workshop and artifact positions from the native core through a C ABI geometry query. This removes the remaining duplicated scene-placement literals for these objects; the C ABI contract verifies the returned bounds and rejects invalid indices and undersized buffers. Engine execution is still required to prove the rendered result.\n\nThe Unity player smoke mode now drives its actual presented native world through a timed traversal, checks the visible player transform, collects and hides the artifact, saves a file, moves away, reloads the file and verifies the restored position and artifact state. The success marker requires traversal, interaction and disk persistence. This new engine test remains unexecuted on target hosts pending authorized machine access.\n\nThe Unity smoke test now requires an actual rendered PNG screenshot in addition to traversal and save/load evidence. It waits for the asynchronous screenshot file, verifies nontrivial image bytes, and includes the screenshot path in the pass log. The Windows runner no longer uses no-graphics mode and reports both executable and screenshot SHA-256 values. A graphical desktop session is required for this proof; the screenshot workflow has not yet been executed on the target hosts.\n\nThe Windows build now preserves the Unity editor build log beside the executable rather than deleting it. The player verifier checks the PNG file signature and records executable, screenshot and log paths. These are evidence-integrity improvements; a rendered player on Nitro and ThinkStation is still unverified.\n
For the first authorized target-host execution, scripts/run_unity_world_slice_on_host.ps1 is the single entry point: it synchronizes canonical main, builds the native GameCore DLL, builds the Unity Windows player, runs the graphical traversal/save/load smoke test, and emits the final executable checksum. This script is intentionally not claimed as executed until a broker-authorized target-host run exists.

The target-host proof package now has a final evidence collector: after a successful Unity run it verifies the pass marker, resolves the screenshot, records Git HEAD versus origin/main, hashes the executable, smoke log, screenshot and fresh host-inspection artifact, and emits one world-slice-proof-v1 JSON receipt. This makes each host acceptance result self-contained and independently auditable. It is not a success claim until the target-host player actually runs.

The Unity build entry point now creates the generated `Assets/Scenes` directory before saving `Workshop.unity`. Fresh canonical source checkouts do not track this generated directory; previously, saving the scene depended on a stale local directory already existing. This is a source-level build-path correction pending authorized Unity execution.

The `c_api_world_slice_runner` now exercises the exact C ABI that Unity uses, including seven-hundred-twenty fixed simulation ticks, two jumps, movement around the fence, artifact collection, a snapshot save, post-save movement and restoration of both position and interaction state. CTest includes this runner alongside the existing native core, deterministic replay and C ABI contract suites. On Raspi ARM64 the runner produced `C_API_WORLD_SLICE_PASS traversed=1 interacted=1 saved=1 loaded=1 player_x=3.65 save_bytes=265`. This is a genuine cross-engine interface test but not a rendered Unity or Unreal build; authorized target-host acceptance remains outstanding.

The Windows one-command runner now performs its Unity build-input preflight **after** fetching and fast-forwarding canonical main. This prevents a stale local checkout from being rejected before it can synchronize with the required current manifest and provenance inputs. The runner still refuses dirty host checkouts rather than overwriting work, and its actual Unity build/run remains unverified until broker-authorized host execution.

The Unity smoke proof now snaps its follow camera to the restored player position before capturing the PNG. The seven-hundred-twenty-tick smoke traversal runs within a single rendered frame, so frame-time camera interpolation could previously leave the camera pointed at the start of the level even when the authoritative player had reached the artifact. The smoke path now asserts the final camera position before screenshot capture. Source-contract regression passed; a real Unity rendering run is still required.

The portable C ABI world-slice executable now emits a machine-readable `world-slice-receipt-v1` line containing the start, reached, changed, and restored player positions, grounded state, interactable activation, and snapshot byte count. This gives later host-native Unity or Unreal runs a stable receipt schema for comparing the same gameplay transitions rather than relying only on a generic PASS marker.

The Unity presentation now generates original visual-only workshop detailing: alternating concrete slab panels, metal framing, a three-tier shelf, a wood-toned workbench top, a safety stripe, and a warm task light. Decorations explicitly remove their Unity colliders so they cannot silently disagree with the C++ authoritative collision layout. These are first-party procedural blockout details, not imported photoreal assets; source-level checks passed, and actual rendered appearance remains to be verified on an authorized target host.

The Unreal adapter now builds the same first-party procedural workshop presentation used by Unity, from the shared `WorldSliceLayout` constants. It uses Unreal's built-in cube primitive only, disables all presentation collisions, and cleans up spawned presentation actors on EndPlay, so the C++ shared core remains authoritative and no external 3D asset is introduced. Source contract checks pass; Unreal compilation/rendering remains unverified until an authorized host is available.

The Unreal presentation now converts **both** centers and extents through the shared neutral-to-Unreal coordinate transform. The first Unreal blockout used neutral Y-up dimensions directly as Unreal Z-up mesh scale, which would have transposed floor thickness, wall height and depth. The runtime adapter also uses Unreal logging instead of C++ exceptions (normally disabled in UE modules) and limits editor-only actor labels to editor builds. These corrections are source-verified but await UE5 compilation on an authorized host.

Before the first real Unreal build, the reflected component header was corrected so `GameCoreWorldComponent.generated.h` is the final include, as required by Unreal Header Tool conventions. A dedicated source-order regression now rejects any non-comment content after the generated include.

The Unreal movement adapter now preserves analog input magnitude and clamps only over-length vectors, matching Unity's input behavior and the authoritative core. Its earlier unconditional `Normalize()` made slight stick deflections move at full speed, a cross-engine gameplay mismatch. The source contract checks this, but Unreal runtime compilation is still pending authorized host access.

The Unity keyboard movement path now reads WASD and arrow keys directly instead of assuming named `Horizontal` and `Vertical` legacy Input Manager axes exist on a fresh checkout. The diagonal magnitude clamp remains. The code still uses Unity's legacy Input API, so target Editor project input handling must be validated during the first authorized host run.

Unreal save/load now persists the shared core snapshot as exact bytes using `SaveArrayToFile` and `LoadFileToArray`, matching Unity's byte-oriented C ABI. This avoids Unreal text encoding, BOM and newline conversion differences and retains the core's 16 MiB snapshot size guard. This is source-verified; UE runtime save/restore still requires authorized host acceptance.

The Unity editor build step now tests and creates the generated scene using an absolute path anchored at `Application.dataPath` instead of assuming the Unity batch process working directory equals the project root. A failed scene save now aborts the build. Host-native Unity compilation is still pending.

The Unreal presentation now marks its actor and mesh `TObjectPtr` members as `UPROPERTY(Transient)` so Unreal garbage collection can track these references. The shared non-UObject C++ world remains managed by `TUniquePtr`. UE5 Header Tool and packaged-runtime behavior remain unverified until authorized host execution.

The Unity material fallback now checks `isSupported` for each candidate before selecting it. A discoverable but unsupported URP shader no longer blocks a supported Standard or Unlit shader on a built-in-render-pipeline host. The selection is source-tested; visual rendering still requires authorized target-host acceptance.

The Windows graphical acceptance script now decodes the captured PNG and requires at least 320 by 240 pixels and five distinct colors in a 96-point interior sampling grid. This rejects blank or single-color frames that previously passed PNG-signature and size checks. The host-native check remains pending authorized execution; passing this image heuristic alone does not prove scene correctness.

The Unity batch-mode `RunContract()` now uses the same proven 720-step traversal, artifact interaction, changed-state check and snapshot restoration as the portable C ABI runner. Its former short 40+60-tick path did not establish the full world-slice acceptance and could try interaction while out of range. The native C ABI runner is the verified portable behavioral witness; the Unity Editor batch-mode invocation still needs a permitted target-host run.

The graphical Unity player smoke path is now pinned by a dedicated source regression to the same 720-step C ABI traversal, jump/movement inputs, interaction, save, post-save mutation, load, restored player/artifact state, camera placement and screenshot PASS marker as the portable acceptance path. This prevents the graphical runner from silently drifting to a shorter or visually disconnected sequence. It is source-level regression coverage only; actual Unity player execution and screenshot evidence still require an authorized target-host booking.

The standalone Windows Unity player verifier now refuses any failure marker even when a success marker also appears, and requires a nonempty screenshot-bearing success marker before parsing the screenshot path. This prevents a false standalone verification if a player logs failure and success in one run; actual host runtime verification remains pending an authorized managed booking.

The graphical Unity smoke acceptance now verifies restoration of the entire native player position, yaw, velocity and grounded flag, not just horizontal position, and retains artifact-state/visibility checks. Interactive save and load also enforce the shared sixteen-megabyte snapshot ceiling before allocation or disk read. These checks are source-verified and require a permitted graphical player run for actual runtime acceptance.

The original solid workshop proxy obscured the procedural interior and collectible in both engine presentations. Unity now retains its named workshop proxy for scene inspection but disables its renderer and local collider; Unreal no longer spawns the full solid workshop presentation box. Both continue to display original open structural frames, floor slabs, shelves and bench while leaving collisions authoritative in the shared C++ core. This is a source-verified visual correction; actual host screenshots remain pending managed-job authorization.

The first-party workshop blockout now includes matching upper and mid-height side rails, end rails, four workbench legs with perimeter aprons, four shelf uprights and a rear shelf brace in both Unity and Unreal. The opaque workbench block is retained only as a hidden Unity inspection proxy; both engines render the open tabletop-and-frame construction. These are visual-only elements with colliders disabled; the shared C++ world remains the sole authority for movement and collision. A new source-parity regression checks the exact neutral-space centers and dimensions in both adapters. This improves the structural readability of the low-resolution workshop without importing third-party assets. It is source-verified only; the rendered result and framing still require an authorized graphical host run.


Workshop presentation geometry now has a single platform-neutral source in the shared C++ core. The core exposes a stable read-only C ABI table of named boxes, neutral-space centers and dimensions; Unity queries that table through the native bridge, while Unreal iterates the same C++ table directly. This removes independent hard-coded geometry copies from the two engine adapters and makes the exact forty-five visual pieces testable at the ABI boundary, including unique names, bounds and required workbench/safety-stripe dimensions. Material colors and lighting remain engine presentation choices. All geometry remains visual-only and non-colliding; gameplay collision and interaction still come from the authoritative shared world. The portable ABI and source-contract checks pass; Unity and Unreal graphical builds remain pending authorized host execution.

The first independently inspectable neutral-format asset is now
`assets/export/workshop-blockout.glb`, generated from the same forty-five
shared-core presentation boxes used by Unity and Unreal. It contains four
simple metallic-roughness materials, 540 instanced visible triangles and no
external meshes or textures. The adjacent manifest records exact payload
and source hashes, and an isolated native C++-to-GLB round-trip test checks
byte-identical regeneration. This is a first-party **blockout asset**, not a
photorealistic model, screenshot, imported engine scene or playable build.

The neutral workshop GLB now exports a valid per-face UV coordinate set
(`TEXCOORD_0`) alongside positions and flat normals, allowing later
first-party texture authoring without rebuilding mesh topology. The source
remains a deliberately simple untextured blockout, not photorealistic output.


The portable native CLI now exposes `render_iso PATH.svg` in addition to its
top-down state map. The isometric view projects the same forty-five shared
workshop presentation boxes, the authoritative collision fence, and the live
player and collectible state into a bounded SVG viewport. The integration
test checks that the expected cuboid faces stay inside the viewport and that
movement, collection and save/restore change the view correctly; the restored
view must be byte-identical to the saved collected state. Four reproducible
SVG previews cover two gameplay states in both views. This is a low-resource
software visualization aid, not a Unity or Unreal graphical runtime capture.

## Standalone Unreal 5.5 source project

`engine-unreal/WorkshopGame.uproject` provides a native game module and default
workshop pawn. The pawn owns `UGameCoreWorldComponent` and routes keyboard
movement, jump, artifact interaction, save and load into the same shared C++
world used by Unity. A follow camera and a directional light make the initial
procedural scene visible without marketplace content. The standalone staging
script copies the game module and exact shared-core plugin into a fresh
outside-repository project directory. Portable tests validate source wiring,
input mappings, staging and byte-identical core copies; they do **not**
compile Unreal headers, package a game, or prove a graphical runtime. The
first authorized Unreal host test must inspect UE5.5 availability, verify
project/module compile and default map availability, launch a player, capture
native movement/interaction/save/load and a genuine screenshot, and attach
broker booking, PID, cgroup and executable hashes. No such acceptance has
been obtained.
