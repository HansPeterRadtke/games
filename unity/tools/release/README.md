# Unity Asset Store release tools

This directory contains the reproducible sale-package validation, export, screenshot, official Asset Store Tools validation, and upload helpers.

## Separate original editor-tool candidates (not approved for storefronts)

`preflight_bundle/` is a third *unpublished internal candidate* that combines the original Input and Animator read-only Editor audit source with an original one-window preflight and create-only JSON report. It exports exactly those three vendor asset roots, with real-import QA and a separate software-terms graphical gate; it is not a general asset validator or authorized Asset Store listing.

`input_readiness_audit/` and `animator_contract_audit/` contain independently tested read-only Editor utilities, each with private QA, exact asset metadata and user documentation. Their `Assets/` folders are the only proposed consumer payloads. Neither is an approved seller release. Unity Editor graphical screenshots and human onboarding remain blocked by the Software Terms consent gate. Never use the generic upload script or an old Publisher Portal package id for these candidates; the single shared sales worker must first verify licensing, actual media and owner publication authority. Native package build/import receipts remain in registered private Nitro project folders, not Git.

`package_boundary_audit/` is an additional **unpublished publisher-facing Editor candidate**. It scans a chosen single export folder for resolved Unity asset dependencies outside that boundary and offers a read-only report with create-only JSON export. The authored source and private native builder/consumer tests are separated; the GUI, real screenshots, seller economic validation, license and publication eligibility remain additional release gates. See its own README and the November 21 market comparison. It does not replace the official Asset Store Validator, discover missing GUIDs or certify dependency manifests.

`fbx_clip_identity_audit/` is a separate, unpublished narrowly scoped FBX animation importer ID diagnostic candidate. It examines configured custom-clip internalIDs and serialized AnimationClip mapping class IDs without changing importer settings. Original Blender FBX QA, seller evidence and genuine GUI tests remain separate from publication. See its own internal source/QA folders.

`fbx_source_take_visibility/` is a further first-party, unpublished
Editor import preflight candidate. It scans current FBX source animation take
names against manually customized importer clip definitions and can flag
unreferenced takes across many project files without changing source or
import settings. Its two original Blender examples include a deliberately
incomplete real Unity importer plus genuine Unity-authored prefabs and a
static demo scene. Unity already supplies an **Import Unreferenced Takes**
button in modern Editor lines (6000.4/5/6), making a separate paid one-FBX
tool commercially weak; only a project-wide bulk audit might differentiate
it as part of an importer preflight suite. All native QA, official validator
warnings, genuine Editor screenshot/terms gates, rights and single-seller
publication controls remain required. It is not approved for storefronts. Its first-party Blender teaching FBXs
have since been corrected using baked axis transforms and real original
Unity author/buyer quality checks; refer to the current source README
and immutable native validator receipts before making any claims.

`unitypackage_archive_preflight/` is an additional first-party read-only
candidate for comparing the actual TAR/GZIP contents and asset GUIDs of two
classic `.unitypackage` release archives **before import**. It is distinct
from checking the project's installed asset dependency graph, and uses
independent author/buyer Unity QA. No archive extraction, import, automatic
GUID repair, or publisher transaction. Its exact native acceptance and strict
size/metadata limitations are in the component README and its private `qa/`.
Do not list it for sale until its GUI, license and buyer demand are verified.

The private `clip_binding_matrix/` candidate compares the exact same saved
animation clip against multiple explicitly selected prefab Animator roots.
It checks visible path, component and Editor property resolution without
editing assets. The retained private 0.1.2 archive passed native buyer imports and matrix/
baseline checks in Unity 2022.3.22f1 and 6000.6.8f1, plus actual Unity 6.6
baseline clipboard and changed-cell GUI acceptance. The 0.1.3 revision adds
an actual native practice scene and guided comparison, with unchanged
implementation and existing GUIDs. Both supported editors passed exact
buyer imports and practice tests, the real sample GUI passed, and local
Asset Store Tools returned 34/34. The single seller independently checked
the exact 0.1.3 private archive and retained buyer/visual evidence; this is
technical private qualification, not a commercial grant or retail approval.
See its README, `qa/qualified_012/` and `qa/practice_013/`.
The revised `animation_event_receiver_audit/` separately identifies saved
disabled/inactive Animator configurations. Exact older omission reproduced,
actual upgrade and fresh buyer imports in both supported Unity versions
passed, including prior receiver checks, and actual Unity 6.6 saved-folder
scan and review/failure filters passed. Prior archive and current native
acceptance limits remain separate. The sole seller independently verified
the exact private dispatch revision; local validation is 33/34 (missing
demo scene). The older Animation Release Gate archives share its six GUIDs
and retain the earlier script and guide. A separate exact private combined
dispatch revision now integrates the verified correction and explains saved
Animator hierarchy findings in its window; actual upgrade, fresh native buyer
imports in both supported versions and the actual Unity 6.6 GUI passed. No
automatic update of older archives or relocated co-install claim. The sole
seller independently qualified that exact earlier combined revision privately.
The later same-product practice revision adds a real valid sample scene and
copy-only guided fault exercise; exact upgrade, fresh native buyers, reopened
scene and actual Unity 6.6 scan passed, with local validation 34/34. No
intentional failure is shipped in the example assets. The later exact single-root
revision preserves the original 28 GUIDs, fixes the reproduced URP magenta
materials, and passes fresh native buyers, migration/reopen, both actual
saved-camera renders and two URP domain-reload-disabled Play/return cycles.
One original shader added; local validator 34/34. The sole seller has
independently verified the exact single-root archive, all 51 assembled
source payloads and retained native evidence for private review, without
a fresh native rerun or commercial authorization. The original source
modules remain separate; assemble the buyer root using
`animation_release_gate/qa/qualified_single_root/assemble_bundle.py`.
See
`animation_release_gate/README.md`, `qa/qualified_dispatch_r1/` and
`qa/qualified_practice_r1/` there. Retain the no-standalone recommendation. See its README
and `qa/qualified_dispatch_r1/`. No commercial grant, new paid SKU, retail
approval or marketplace publication.

## Typical package flow (private candidate preparation only)

Inspect selected package sources and expected test coverage with
validate_release_candidate.sh --plan com.hpr.eventbus. For native validation
remove --plan; the all-package selection is explicit (--all-packages).
Native jobs require admission and a valid Editor license.

Each validation stages independent saved sources, runs the installed Unity
Test Framework, and records the expected case counts and results. Demo
regeneration occurs in a separate private project. There is no implicit
shared FPS build or smoke run. For prepare_sale_packages.sh set WORK_ROOT to
a new absolute private candidate directory and name the package explicitly.
Existing work roots and legacy shared output overrides are refused.
All resulting archives, logs and unreviewed screenshots remain private;
the script does not rewrite shared seller listings or the owner checklist.
The official validator is pointed at the new private projects. Native end-to-end
qualification of this revised path remains required after license recovery.

## Official validator fail-closed receipts and dependency boundaries

The official Asset Store Tools batch validator requires an **already installed**
local `com.unity.asset-store-tools` package. The wrapper no longer clones,
pulls, patches, or otherwise modifies the shared third-party checkout. A
missing local package is an actionable setup failure, not permission for an
implicit download or upgrade. The checker still stages the runner and package
manifest only inside an explicitly selected disposable sale project; do not
point `PROJECTS_ROOT` at a buyer's existing game or another agent's active
project.

Successful machine receipts now include `testsReturned`, `testsPassed`, and
`testsWithIssues`. **No tests**, missing individual test results, compilation
errors, unexpected results, or non-Pass results all fail the batch run.
Receipts use create-only output paths and never overwrite existing evidence.
The caller is responsible for choosing a fresh log/receipt destination and an
Editor version supported by that installed AST package. This is a local
validation result only; it does not grant licensing or publisher approval.

On November 21, AST version 12.0.0 as already installed on Nitro completed
**34 of 34 checks** against the current 161-asset Gameplay Suite archive in
Unity 2022.3.22f1 and Unity 6000.4.0f1, with zero issues. It did not compile
in Unity 6000.6.8f1 because several AST implementation APIs (not Gameplay
Suite scripts) became errors under that Editor. The local AST checkout already
contained a separately owned exporter-method change; this producer did not
modify that third-party source, and the results should not be described as an
untouched upstream AST checkout. Full private receipts and exact steps are in
`/data/var/marketplace-account-setup/unity-20261121-evening/`. Real seller
review and current marketing/graphical approval remain separate.

## Asset Store upload/status command

`upload_asset_store_package.sh` uses Unity's installed Asset Store Publishing Tools API through `HprAssetStoreUploaderRunner.cs`.

Dry-run is the default. It authenticates, fetches publisher packages, matches the exact package name plus Publisher Portal id, and reports the current server status without uploading:

```sh
unity/tools/release/upload_asset_store_package.sh \
  --portal-id 1506320 \
  --name 'HPR Typed Event Bus' \
  --expected-login multiverse3dhpr@gmail.com \
  com.hpr.eventbus
```

A real upload requires the explicit `--execute` switch:

```sh
unity/tools/release/upload_asset_store_package.sh \
  --execute \
  --portal-id 1506320 \
  --name 'HPR Typed Event Bus' \
  --expected-login multiverse3dhpr@gmail.com \
  com.hpr.eventbus
```

The runner refuses a real upload unless the exact server-side package/version status is `draft`. Status inspection still works for `pendingReview`, published, rejected, or other non-draft states. This prevents accidentally replacing a submission that is already in review.

Authentication prefers Unity cloud authentication when `CloudProjectSettings` exposes a usable signed-in account. Otherwise it reads the local credential file at execution time and calls the Asset Store Tools `CredentialsAuthentication` API. The default credential path is `/data/infra/secrets/unity3d.txt`; override it with `--credential-file` or `HPR_UPLOAD_CREDENTIAL_FILE`. The credential file must remain private runtime/infra state and must never be committed, copied into the sale project, printed, or placed in command arguments.

The accepted local credential-file layout is:

```text
login:
<unity-login>
<unity-password>
```

Use `--expected-login` so the runner rejects a credential file belonging to a different Unity account before authenticating.

The uploader is intentionally asynchronous. Do not add Unity's `-quit` command-line switch: the runner awaits authentication/package/upload tasks and calls `EditorApplication.Exit(0/1)` itself when the operation has actually completed. Blocking the Editor main thread with `Task.GetAwaiter().GetResult()` deadlocks the Asset Store Tools async API.

Result and Unity log files are written under `doc/logs/asset_store_tools_upload/`. Result files contain package ids, server status, uploadability and upload outcome, but never credentials or session/access tokens.

## Historical QA source location maintenance

The private one-shot animation and classic archive QA helpers resolve their
own checked-out source and sample files relative to the script directory, not
a retired November worktree. The older evidence directories, archive pins and
create-only/no-replay guards are unchanged. Use the exact reviewed historical
Git revision when reproducing an old result, and a fresh separately admitted
disposable scope for new native tests. This path correction does not authorize
a historical import, export, package validation or preview to be replayed.

The legacy URP buyer preservation worker now resolves its own QA directory and
captures saved source only from Assets, Packages and ProjectSettings after
the package-free Editor initialization. The preservation hash traversal uses
ordinary directory descriptors without following symbolic links and refuses
special or changing files. This is a private validation correction, not an
authorization to restart that old retry worker or a new native acceptance
receipt. The current native dependency checker release evidence and seller
holds remain separate.

## Missing Shader Variant Review (private original candidate 0.1.1)

The independent Editor-only tool under shader_variant_log_review reads explicit
saved Player log snapshots and groups the supported missing-variant message
format by shader, subshader, pass index, stage and keyword set. It compares
observed signatures across snapshots without interpreting pass index as a
ShaderLab PassType or claiming that absent errors prove a fix. It makes no
shader or project changes. Its original teaching fixtures are synthetic;
actual native Player logs are separate private QA evidence. The QA folder
contains standalone .NET parser contracts, installed API compilation,
a native classic-package export and independent buyer verification runner.
The vendor README explains supported coverage and limitations. Retail status
requires actual native, visual, rights and single-seller review, not merely
source existence. Do not copy private logs or QA code into the buyer package.

## Sample Copy Reference Review (private original candidate 0.1.0)

The distinct editor-only tool under sample_copy_reference_review reviews a
selected imported sample against one installed package. It finds resolved
direct edges to package originals with same-filename and same-main-type local
candidates, distinguishes ambiguity, and excludes normal code references.
It does not certify complete sample independence, missing GUIDs or subasset
identity and never rewrites references. Its scope was motivated by the actual
Abilities sample import/edit/reopen defect; private native fixture evidence and
seller approval are separate. No new standalone commercial SKU is authorized.

## Avatar Mask Path Review (private original candidate 0.1.0)

The distinct editor-only tool under avatar_mask_path_review compares saved
mask transform paths with the actual visible hierarchy of one explicit
rig root. It distinguishes missing active/inactive rows, duplicate mask
paths and ambiguous hierarchy paths. Optional saved clip coverage counts
exact Transform float-curve paths, including unlisted/unresolved paths,
without inferring runtime masking, hidden optimized bones or humanoid
semantics. No automatic changes. Exact native validation and commercial
authority are separate; no standalone SKU approval.

## UI Navigation Review (private original candidate 0.1.0)

The editor-only tool under ui_navigation_review reads the current saved
uGUI Selectable directional references in an explicit selected hierarchy.
It identifies locally unavailable and outside targets, self and unresolved
links, and optional entry reachability in the explicit structural graph.
Automatic navigation and CanvasGroup context are not inferred. No runtime
navigation, project settings or saved links are modified; no uGUI package
is installed by the tool. Separate exact native/visual/commercial evidence
is required before release.

## LOD Group Assignment Review (private original candidate 0.1.1)

The independent Editor-only module under lod_group_assignment_review
compares current native LODGroup renderer slots and exact object identities
in one explicitly selected scene or prefab hierarchy. It separates shared
registration, intentional possible reuse, unassigned near-group renderers,
external references and current threshold/quality settings. No meshes,
visibility, settings or LOD groups are modified. The buyer workflow is to
review a saved hierarchy, rerun after changes, and export a fresh matching
snapshot only to a new ordinary outside-project file; stale or in-project
exports are refused. Version 0.1.1 adds clearer import, review, export and
compatibility guidance while keeping the tool's read-only behavior unchanged.
The private candidate has native fixture and fresh-project evidence for Unity
2022.3.22f1 and 6000.6.8f1. This is not a runtime rendering or functional 3D
model proof or approved separate SKU.

## Material Assignment Compare (private original candidate 0.1.0)

The independent Editor-only module under material_assignment_compare
compares persistent mesh/material identity and submesh metadata between
two explicitly selected before/after hierarchies. Unique relative names
and renderer type pair parts; duplicate siblings refuse ambiguity. No
material instantiation or repair. Equal observations do not prove
unchanged vertex/UV/rig/animation/material contents, especially shared
assets edited in place. Candidate structural slot findings are not a
runtime visibility or performance verdict. Private candidate, not an
approved standalone SKU.

### Sprite Theme Contract — private evaluation source

The separate original `sprite_theme_contract/` Editor-only tool compares
two imported sprite source sets by exact name and persistent identity,
rather than comparing atlas texture memory or packing settings. It identifies
missing, additional and ambiguous names, case-only suggestions and observed
layout metadata changes. It never packs or edits assets. Its public API
scope, variant/unknown limitations, private native fixture and package
verification are in that component. Version 0.1.1 adds thirteen original
example icons in two theme folders and an eight-finding tutorial. A separate
private QA verifier covers the explicitly observed 2022-to-6.6 single-sprite
importer schema migration without weakening exact archive identity.
No retail listing or rights approval.

### Audio Platform Contract — private evaluation source

The separate original audio_platform_contract tool compares configured
native AudioImporter settings for two selected targets (Standalone, Android,
iOS, WebGL) without switching build targets or mutating assets. Explicit
override provenance and translated inherited settings are distinct. An
optional team policy highlights missing candidate overrides; differences are
not automatic optimization failures. Original three-WAV teaching sample,
native author/buyer verification, changed-input stale export checks and
private Editor lifecycle/GUI QA are included in the component source.
No runtime playback or memory guarantee, commercial approval or paid SKU.

### Particle Lifecycle Contract — private evaluation source

The separate original particle_lifecycle_contract tool inspects saved regular
particle prefabs. It distinguishes active/inactive hierarchy settings, explicit
natural-finish/reuse/root-callback configuration policies, and configured
sub-emitter event references. It does not simulate buyer objects or predict
pool return, runtime callbacks or target rendering. Includes two original
native configuration-only teaching prefabs, no effect art or runtime scripts.
Native author/import, serialized-fixture oracle, isolated lifecycle witness
and graphical QA are kept separately from the buyer payload. No commercial
approval or paid SKU follows.

Production Flow Lab v0.1.3 is a same-product private enhancement: exact
interval integration of processing, blocked and idle machine-time, queue
item-ticks and source/sink counts, with a paired native Editor timeline
and reproducible scenario export. Existing aggregate/scenario formats
remain intact; independent tick-oracle and native evidence are separate.
No real factory, physical simulation, purchase-cost or retail claim.

`anchor_resize_studio/` is a distinct original private Editor authoring
candidate for a manually positioned leaf RectTransform. It compares old
and proposed anchor representations at a reference and two hypothetical
parent-local sizes, and permits an explicit guarded, Undoable edit only
on the unchanged captured scene object. It does not simulate real device
screens, layout drivers, text overflow, safe areas or rendering. Exact
native, mathematical and graphical acceptance evidence remain separate;
no commercial buyer grant or external listing is authorized.

### Camera Frame Lab (private 0.1.2)

See [camera_frame_lab/README.md](camera_frame_lab/README.md).
Original editor-only fixed-pose framing comparison for ordinary cameras
and selected static mesh bounds. Version 0.1.2 includes a saved practice
scene and qualified ordinary configured Base URP camera support under
active URP 17.6, with explicit stale-state checks and lens-only Apply/Undo.
Exact Unity 2022.3.22f1 and 6000.6.8f1 native buyer, actual GUI, render
and local validator evidence is retained privately. The sole seller
independently verified this same-product technical correction on December 10;
this is not marketplace acceptance. No runtime, device, generalized
visibility, HDRP or advanced URP-camera claim. The earlier 0.1.1 archive
remains preserved. Private evaluation only; no new paid SKU, publication
or commercial grant. The direct free competitor and Workshop's conditional
retail priority remain relevant.

### Terrain Border Inspector (private 0.1.1)

See [terrain_border_inspector/README.md](terrain_border_inspector/README.md).
Original read-only editor diagnostic for two saved root terrains. Measures
horizontal separation separately from projected common-span CPU height
differences at the union of both height grids, and reports actual neighbor
links, shared terrain data and facing-edge holes. Three native practice tiles
show a mixed-resolution peak and a matched edge with differing Y offsets.
Exact Unity 2022.3.22f1 and 6000.6.8f1 buyer imports, reopened scenes,
actual graphical interaction and local Asset Store Tools 12.0.0 validation
are retained in the private producer evidence. Does not repair seams,
synchronize GPU painting or certify rendered LOD, runtime, device or
pipeline behavior. The sole seller independently checked exact private
0.1.1 source/archive, native saved-source and graphical evidence. Commercial
rights, willingness to pay and retail approval remain unresolved. No external listing.
Version 0.1.1 corrects the no-common-span flag and stale report after an
invalid explicit selection. Both supported native buyer imports and the
actual GUI recovery workflow passed; the local validator returned 34/34.
The original 0.1.0 remains retained privately; no rights change.

### Resource Key Review (private original candidate)

See [resource_key_review/README.md](resource_key_review/README.md).
Read-only Resources file-level key and identity review with session
baseline comparison; identifies shared keys and changed supported
lookup identities after asset moves/replacements. Independent actual
Unity 2022.3.22f1 and 6000.6.8f1 imports and fresh-reopen native checks
passed. No subasset, Packages, dynamic callsite, built Player,
Addressables, general load semantics, or commercial-rights claim.
Potential companion to Player Reference Probe or package preflight;
not an approved separate paid SKU. Native GUI/lifecycle and local
validator evidence are qualified separately from native batch evidence.


The same Resource Key Review product now has a genuine clean guided
practice scene: two same-name text files under distinct loading paths,
an optional sample component and a copy-only exercise. Native fresh
2022 and 6.6 imports and previous-package upgrade/reopen passed; no
deliberate conflicting Resources keys ship. The original scanner and
six previous GUID groups are unchanged. See the current private practice
qualification and limitations in `resource_key_review/README.md`.


Resource Key Review now also has an explicit package-inclusive scope:
actual registered package and project Resources keys share a namespace.
Native previous-package omission, corrected cross-package conflicts,
GUID-preserving key changes and both scope mismatch refusals were
verified in Unity 2022 and 6.6. Session baselines are separate. See
`resource_key_review/README.md`; no new SKU or runtime Player guarantee.


### Import Preset Review (private original candidate)

See [import_preset_review/README.md](import_preset_review/README.md).
Native default-preset matching and last-included property attribution
for saved TextureImporter scalar values. Actual fresh Unity 2022.3.22f1
and 6000.6.8f1 import/reopen witnesses compare old existing textures
against native fresh-import controls with a full, filtered partial and
disabled default preset. Not a complete import predictor, enforcement
tool, memory estimator or approved separate retail listing.

Revision 0.1.1 also passed actual Unity 6.6 graphical scan, typed
filter, stale-copy refusal, independent action-time report recheck,
fresh comparison and fast Play Mode invalidation. The first GUI run
exposed a missed preset-change notification; the corrected revision
retains exact prior GUIDs and is a saved snapshot, not a live monitor.


Import Preset Review now also includes a native texture/preset practice
scene and copy-only exercise. Identical original PNGs, distinct saved
native import settings, no automatically registered defaults, same-root
upgrade and both supported fresh native editor imports/reopen verified.
See the exact current qualification in `import_preset_review/README.md`.
