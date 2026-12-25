# Import Preset Review — private 0.1.3

Open **Tools > HPR > Import Preset Review**, choose an Assets folder
(or leave it blank for the whole Assets directory), and click Inspect
saved import settings. No texture, preset, importer, build target or
project setting is changed. The tool asks Unity which current default
presets match each saved texture importer; later matching presets take
precedence for properties they include. A difference may be intentional.
The source preset and actual/expected numeric values are shown per row.

The initial version compares non-array Boolean, integer and enum
serialized fields on TextureImporter only. Boolean values are 0/1;
enum values are serialized numeric values. Platform arrays, floats,
strings, references and compound/unsupported fields are counted as
outside the comparison, not silently reported as matching. No default
match or zero comparable fields is not a clean verdict. It does not
reimplement filter matching, predict custom postprocessors, apply
presets, estimate GPU memory, or certify every texture setting.
It is an observation of current imported data and present preset
configuration; an Inspector's uncommitted editing buffer is not
inspected. Use stable Edit Mode, save intended edits yourself, and
run a fresh inspection before relying on the report. Results are saved
snapshots, not a live monitor. Import and project notifications mark
results historical; Copy asset path independently rescans and refuses
if the observed report or asset identity has changed. Copy filtered report (JSON) copies the complete matching set across all
pages, not just the visible page. It includes the folder, Unity version,
build target, whole-scan counts (including unexamined fields), literal
filter, total and included difference counts, and each asset's GUID,
property, numeric values and source preset. A zero-row filter is
explicit, not a clean verdict. Copy rechecks the full observed snapshot;
changed or interrupted results are refused. At most 1,000 filtered rows
and two million characters are copied; narrow the filter or folder if
needed. No truncated report or automatic file is produced. Clipboard
text may contain local asset names; share it only as appropriate. The initial
scope is bounded to 20,000 asset paths, 5,000 textures, 200,000 fields
and 50,000 differences. Select smaller folders when a limit is reached.

## Included guided practice

Open Examples/Scenes/ImportPresetPractice.unity in a disposable Unity
project and enter Play Mode. Two imported textures have identical original
PNG bytes but different saved filter settings, Read/Write and mipmap
settings. The actual texture previews and runtime-readable properties
show the difference. Nothing is imported or changed by the example script.

Stop Play Mode. The included ReferenceTexture.preset is an ordinary
TextureImporter preset asset; importing this package never registers
it as a default, modifies Preset Manager or applies it to existing assets.

In a disposable project, create Assets/HPRImportPresetExercise and use
Unity to copy Examples/Textures/Existing.png and Reference.png into
that folder. Before assigning a preset, record the copied importer
settings. Open Project Settings > Preset Manager, add the included
ReferenceTexture preset as a TextureImporter default, and restrict it
to the exercise folder with the filter
`glob:"Assets/HPRImportPresetExercise/*.png"`.
Do not assign it globally. If another default already matches these
assets, use a fresh disposable project instead.

Inspect only Assets/HPRImportPresetExercise. The existing texture
should show differences from the reference preset; the reference
texture should match the supported scalar fields. For a fresh-import
control, copy the original PNG bytes into the exercise folder under
a new filename using your file manager, without its .meta file, and
allow Unity to import it. The fresh importer should follow the default.
A normal reimport of the existing texture does not automatically apply
new default presets. The tool does not reset or repair textures.

Remove only the exercise-specific default entry and disposable exercise
assets yourself when finished. Do not change production defaults for
this exercise. This is native Editor Play Mode evidence, not a built
Player, memory or complete importer compatibility guarantee.

Private evaluation only. No commercial distribution or storefront
submission is approved. No package content is automatically created.


When multiple matching default presets assign different scalar values to the same property, the review now emits a visible warning showing the first assignment and the native winning assignment. It does not change Unity's precedence or apply any preset.

Copied JSON reports now include the same review warnings shown in the Editor, so preset-conflict evidence is preserved when a report is exported for a teammate or release review.
