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

The native text game also supports `render PATH.svg`, producing a portable
vector top-down map from the **current real world state**. The frame contains
the shared workshop geometry, actual collision fence, player position and
collected/uncollected artifact status. `docs/previews/workshop-before.svg` and
`workshop-collected.svg` are reproducible frames captured before and after a
real gameplay interaction. The CMake `portable_game_frame_parity` test verifies
byte-identical regeneration from the compiled native game. These are native
software visualization frames, **not** Unity/Unreal graphical acceptance.

Native CLI save writes are staged to a temporary file before renaming into
the destination, so an ordinary failed write does not truncate the existing
save. The loader rejects malformed snapshots and retains the current world
when validation fails. This is not a transactional database or a guarantee
against power loss; important saves still require normal backups.

The portable native game now also supports `render_iso PATH.svg`, an
isometric software view generated from the same 45-node neutral workshop
layout, the authoritative collision fence, live player transform and actual
collectible state. The parity harness captures top-down and isometric views
before collection and after restoration; the restored isometric frame must be
byte-identical to the collected-state frame. This improves the low-resolution
visual review path but remains a software preview, not a Unity/Unreal render.

The committed isometric SVG and PNG previews can be regenerated with
`scripts/render_portable_previews.sh`. This uses the native portable CLI and
`rsvg-convert` from the host `librsvg2-bin` package; librsvg is a preview-only
host tool and is not linked into or distributed with the game. The dependency
audit now reports that renderer explicitly.

The Nitro admission proposal is Linux-specific: a bounded read-only Unity/Unreal
prerequisite inventory must be separately authorized before any engine build.
Only a positive inventory can justify a distinct Linux Unity acceptance job.
ThinkStation requires independent Windows host enrollment and a separate
Windows managed-job grant; the PowerShell runner is never a Nitro payload.

Linux and Windows Unity acceptance now have distinct source fingerprints.
The Linux evidence checker verifies its platform label and source-file hashes
before issuing a runtime-evidence record, so a valid screenshot marker cannot
mask a mismatched or changed Linux build input. This source guard does not
replace a real broker lease, PID/cgroup verification or engine execution.

The Unreal Engine adapter now also has a standalone UE5 project source at
`engine-unreal/WorkshopGame.uproject`. Its game module supplies a possessed
workshop pawn, follow camera, directional light and W/A/S/D, Space, E, F5/F9
input bindings. All gameplay calls are forwarded to `UGameCoreWorldComponent`
and the authoritative shared C++ world. Run
`python3 scripts/stage_unreal_project.py /path/to/new/WorkshopGame` to stage
an independent project with an exact copy of the first-party shared core and
plugin. The destination must not exist. Source/staging tests pass locally;
**the Unreal Editor has not compiled or launched this project**, and its
actual visual and gameplay behavior still require a broker-authorized host
build and graphical test.

The first-party CPU workshop preview also supports `--supersample 2` in
`assets/tools/render_workshop_preview.py`, producing an eight-hundred-by-five-hundred-forty
PNG from a twice-resolution render with deterministic box-filter antialiasing.
This improves diagonal geometry edges in the independent visual review path;
it does not constitute a native Unity or Unreal screenshot.

The standalone preview reader validates GLB header/chunk lengths and finite,
positive geometry transforms before rasterizing. Corrupted input is rejected
with a clear error rather than rendering untrusted geometry.

The reproducible antialiased preview is committed at
`docs/previews/workshop-preview-antialiased.png`. Its test requires exact
byte parity with the current GLB and confirms occlusion is independent of
node order at the test viewport. This is still a CPU software preview.

The preview loader additionally enforces the expected forty-five unique workshop
nodes, valid material-mesh references and the full scene membership, preventing
accidental rendering of a different or incomplete workshop GLB.

The CPU workshop preview also supports `--camera southeast` alongside the
original southwest viewpoint. The second view exposes geometry hidden behind
foreground objects in the original view, with tested depth-order independence.

The alternate southeast camera also has a reproducible antialiased preview
at `docs/previews/workshop-preview-southeast-antialiased.png`. Its test
compares the committed PNG byte-for-byte against the current shared workshop
GLB, preventing stale second-view visual evidence.

The standalone Unreal workshop pawn now has a visible built-in sphere mesh,
scaled into an upright player marker and attached to its shared-core-driven
transform. Its collision is disabled so the core remains authoritative.
This source-only addition has not yet been compiled in Unreal Engine.

The Unreal pawn now displays short success-or-failure messages for artifact
interaction, save and load, based on the actual shared-core bridge results.
These are source-verified UI responses, not evidence of Unreal runtime testing.

The Unreal adapter now stages its binary world snapshot to a temporary file
before replacing the existing save, and removes the temporary file on write
or rename failure. This reduces accidental save truncation; power-loss
durability and Unreal runtime behavior remain unverified.

The standalone Unreal workshop now declares an ambient skylight alongside
the directional key light, intended to keep shaded workshop geometry legible.
The lighting change is source-tested only; actual rendered quality remains
unverified until an admitted Unreal Editor run.

The Unreal pawn now requests a blue dynamic material instance for its
built-in player mesh, distinguishing the character from gray blockout
geometry without third-party assets. The color depends on the engine
material exposing its Color parameter; it has not been visually accepted.

The Unreal pawn displays its movement, jump, collection and save/load key
controls for ten seconds at the start of play, using built-in on-screen text.
The onboarding message is source-tested but not yet seen in a native run.

The Unreal follow camera now offsets its target toward the player marker
instead of framing the ground-level simulation origin. The change affects
presentation only and awaits native graphical acceptance.

Unreal interaction now uses the shared-core artifact identifier rather than
a separately hard-coded value, avoiding engine drift when the game-world
layout changes. This is source-verified and still awaits Unreal execution.

The Unreal player marker now creates its dynamic material in `BeginPlay`
after component initialization, rather than in the constructor for the
class-default object. This avoids creating runtime material instances during
object construction. Native Unreal compilation is still pending.

The Unreal fixed-step adapter now ignores nonfinite and negative frame
intervals before accumulating simulation time, while retaining its bounded
catch-up policy. The guard has a source-level regression test; native engine
behavior is still unverified.

The Unreal Pawn explicitly orders the shared-core component tick after the
Pawn input-submission tick. This prevents a frame of movement input lag from
unspecified actor/component tick ordering; the native result is not yet tested.

Unity saves now stage snapshot bytes to a temporary file before replacing
the prior save and report write/replace failures. The previous save is not
opened for truncating writes. Native Unity platform support for File.Replace
and power-loss durability still require target-host acceptance.

Unity load now handles read and permission failures without an unhandled
exception, and checks the actual bytes read in case the file changes between
metadata inspection and reading. This remains source-tested only.

The Unreal adapter rejects empty or oversized world snapshots before
converting their byte length to int32 and before writing, matching the
16 MiB loader limit and preventing saves that cannot be reloaded.

Unity now bounds its fixed-step catch-up to five simulation ticks and
rejects invalid frame intervals, matching the Unreal adapter and avoiding
unbounded update loops after a long pause. Source contract tests pass;
engine runtime behavior is still unverified.

Run `python3 scripts/verify_engine_source_contracts.py` to execute all
Unity and Unreal source-contract scripts individually, rather than relying
on unittest discovery of script-style assertions. Its output explicitly
marks `native_engine_run=0` to prevent conflating structural verification
with graphical engine acceptance.

The Unity graphical smoke proof now validates the screenshot PNG signature,
IHDR chunk, and nonzero dimensions before emitting a PASS. This prevents
mislabeling an arbitrary nonempty file as captured graphical evidence; it
remains source-only until an authorized Unity player actually runs.

A deterministic first-party review ZIP can be generated with
`python3 scripts/package_workshop_review.py /tmp/workshop-review.zip`.
It contains the GLB, provenance manifest, two software previews, and SHA256
checksums, explicitly labeled as blockout review rather than native engine
acceptance or photorealistic buyer-ready art.

The procedural Unity workshop now requests soft shadows from its sun and
workbench task light, sets a neutral ambient fill, and enables camera HDR
and MSAA where supported by the active render pipeline. This improves the
scene lighting configuration without external assets or changing physics;
actual quality and engine compatibility remain unverified until native run.

Unity procedural presentation materials now configure metallic and surface
smoothness parameters only when supported by the selected render shader,
with separate values for steel framing versus matte workshop surfaces.
This remains a first-party primitive scene, not a photorealistic asset.

The Unreal presentation now assigns a first-party color palette to the
workshop geometry using a built-in parameterized material: concrete slabs,
wood workbenches, safety paint, and steel framing are visually distinct.
This remains source-verified blockout art, not engine-rendered acceptance.

Unreal workshop surface instances now use the built-in cube mesh material
as their base rather than assuming an additional optional engine material
asset is installed. No third-party assets are required.

The standalone Unreal workshop binds F12 to a viewport screenshot request
under the project Saved/Screenshots directory. This is a player convenience
and a future graphical evidence capture path, not proof that UE has run.

Both Unity and Unreal workshop HUDs now display the same persistent
artifact-collection objective. The completion state comes directly from
the authoritative shared C++ world through each engine adapter; it also
updates after loading a saved world. Native graphical validation is pending.

Both engine objective overlays now show the remaining distance in meters
to the shared-core artifact, using the player state and artifact coordinates
in neutral-space units. This guides actual traversal without a minimap.
The overlay remains source-only until native graphical testing.

The shared objective HUD additionally offers a simple north/south/east/west
compass hint derived from the same neutral-space artifact coordinates, so
players can locate the object without a map. Both engines use the same
dominant-axis and near-target threshold rules. Native engine proof pending.

The objective HUDs now distinguish navigation from actual interaction reach:
when the player is within the shared C++ artifact interaction radius, both
engines display an explicit E-to-collect prompt. This avoids telling the
player to interact while still out of range.
