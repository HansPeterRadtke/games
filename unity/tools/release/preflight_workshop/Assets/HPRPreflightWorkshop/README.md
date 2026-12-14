# Project Preflight Workshop — private candidate 0.1.4

A guided original teaching extension to the existing Project Preflight
Suite, not a separate paid product. Install the exact one-root suite
containing this module. Open **Tools > HPR > Project Preflight Workshop**.

## Included native reference scene

Start with Examples/WorkshopReference.unity inside the Workshop module.
This is a schematic reference, not a game asset or physics model.
The gate is a real saved prefab with a valid two-state Animator
Controller, two animation clips and four saved illustrative materials.
In a clean private project the controller and material/prefab checks
have no definite findings. Open **Tools > HPR > Project Preflight Bundle**
and choose the Examples folder for Rendering. Animator is still project-wide.
Inspect ReferenceGate.controller and the four example materials.

To see the valid transition, open the Animator window for ReferenceGate,
enter Play Mode and toggle its Ready Bool parameter. False lowers the
panel, true raises it; return to false and exit Play Mode. This is only
the included reference mechanism, not a guarantee of other gameplay
behavior. Do not edit the shipped samples or save Play Mode changes.
Use the separate opt-in pair generator for the deliberately flagged
comparison. No problem asset, script or project setting is created on
package import. The included schematic shader uses no external texture
or package; consult the separate native receipt for tested pipelines.

## Guided problem/reference comparisons

Use a new disposable Unity project. Enter a new example name and click
**Create new examples** only after reading the confirmation. The new
top-level Assets/HPRPreflightWorkshop_<name> folder contains paired Problem
and Reference subfolders, each with a genuine saved Animator Controller
and Material. Problem assets intentionally trigger audit findings, so do
not generate these examples in a valuable production project. No assets
are generated on import; no existing asset, scene, package, settings or
other dirty asset is saved or overwritten. A failed partial new folder
is retained, never automatically deleted. Choose a new name to try again.

Select **Review saved examples** after the Editor finishes importing.
Lesson one compares an impossible Ready=true AND Ready=false transition
with the same transition using Ready=true alone. Inspect the actual
controller using Select asset. Lesson two compares an intentional
Hidden/InternalErrorShader material with a saved material using a shader
from the active Built-in or URP pipeline. This is a deliberately
constructed error-shader witness, not a deleted-shader or Player test.
The generator refuses other pipeline families and does not install or
switch a pipeline. The comparison uses the existing real suite scanner
APIs and reports actual findings rather than hard-coding a success
message. Changed fixtures or incomplete inspection cannot report the
expected comparison as successful. Review refuses unsaved dirty assets
and controller subassets. The Select asset controls use the reviewed
saved identities, including the file and metadata bytes, instead of
selecting a replacement at a reused path. A changed example, pipeline,
Play Mode transition or incomplete review requires a fresh review.
No generated asset is automatically saved, repaired or deleted.

The normal combined suite still scans Input and Animator project-wide;
its rendering folder choice is narrower. Select Problem or Reference
for the rendering scan; the intentionally contradictory controller in
Problem remains visible in project-wide Animator output. No automatic
repair or animation runtime reachability claim follows.

## Practice the two repairs

After reviewing the original pair, use Select asset to open the generated
Problem controller and material. In the Animator select Waiting to Ready,
remove the Ready=false condition and retain Ready=true. Do not remove the
transition or change the Reference. In the Problem material select the
same shader as the Reference (Standard for Built-in, or Universal Render
Pipeline/Unlit for URP). Save those generated assets yourself, then click
Review saved examples again. Individual practice results distinguish the
original problem, a matching repair and an unexpected modification. Both
must match for Practice complete. The original Reference, expected two
states and transition, shader and exact example inventory must still
match. A missing transition or a different shader is not accepted merely
because the scanner reports no issues. Unsaved or stale results require
another review. This is a saved-source exercise; no automatic fix, arbitrary
project certification, runtime guarantee or evidence of learner identity
is provided.

## Optional input lesson (separate source exercise)

Use a **disposable project already set to New Input System only**, with
the Input System package declared and actually resolved. Do not change
a production project's input backend for this lesson. Open
**Tools > HPR > Project Preflight Workshop - Input Lesson**. The earlier
controller/material workflow still creates no scripts. This separate,
explicitly confirmed action creates exactly two new C# source files in
a new Assets/HPRPreflightInputLesson_<name> folder. Unity will compile
them. They are unattached static classes with private methods that must
never be invoked. The Unguarded example intentionally contains an old
Input.GetKeyDown call that would be unsafe if executed with New-only
input. Guarded excludes the same call using ENABLE_LEGACY_INPUT_MANAGER.

Choose a new name, confirm **Create paired scripts**, wait for the Editor
to finish compilation, then **Review input lesson** with the same name.
The actual input scanner must report one LEGACY_API_IN_NEW_ONLY risk on
Unguarded.cs and none on Guarded.cs. The full project risk/review counts
are also displayed; other findings are never hidden. Inspect the two
saved source files using their selection controls. Exact source and
metadata identity, resolved package, editor version and the current
complete New-only audit are checked again before selection. Changed,
incomplete or historical examples require a fresh review; if you edit
the templates intentionally, use the full Input Compatibility Audit.
Do not place Player-source examples in an Editor or Tests folder, which
the scanner deliberately excludes.

The lesson refuses Legacy-only, Both, ambiguous active Build Profiles,
missing packages, compilation, Play Mode, duplicate folders and altered
saved lesson sources. It never switches input settings, installs a
package, calls input methods, edits existing source or saves a scene.
No scripts are created on package import. It demonstrates saved-source
heuristics, not actual runtime input delivery or a Player build.

The Workshop never deletes samples. Remove a disposable project through
your normal project management workflow only when no longer needed.
No rendering conversion, general controller-playback safety, all-platform
compatibility or store acceptance is asserted. Read the suite's private
licence and separate exact acceptance receipt.
