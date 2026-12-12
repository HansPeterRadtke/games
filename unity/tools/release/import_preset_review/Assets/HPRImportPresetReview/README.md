# Import Preset Review — private 0.1.1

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
if the observed report or asset identity has changed. The initial
scope is bounded to 20,000 asset paths, 5,000 textures, 200,000 fields
and 50,000 differences. Select smaller folders when a limit is reached.

## Practice in a disposable project

Create a texture, create a default texture importer Preset from another
texture with a different Read/Write or filter setting, and assign that
preset in Preset Manager. Inspect the old asset and a newly imported
texture under the same applicable filter. A normal reimport does not
necessarily apply new default presets to existing assets. Inspect before
choosing any Reset or change yourself; the tool never resets assets.
Do not reset production textures merely because a difference is reported.

Private evaluation only. No commercial distribution or storefront
submission is approved. No package content is automatically created.
