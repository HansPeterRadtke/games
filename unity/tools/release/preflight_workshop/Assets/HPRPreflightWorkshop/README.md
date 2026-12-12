# Project Preflight Workshop — private candidate 0.1.1

A guided original teaching extension to the existing Project Preflight
Suite, not a separate paid product. Install the exact one-root suite
containing this module. Open **Tools > HPR > Project Preflight Workshop**.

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

## Optional input lesson (manual, disposable project only)

The earlier base suite supports input compatibility inspection. In a
separate test project where New Input System is already installed and
selected as New only, create a tiny Editor source example that contains
a method calling UnityEngine.Input.GetKeyDown. Do not execute it. Run the
Input Compatibility Audit. Guard that line with
#if ENABLE_LEGACY_INPUT_MANAGER and #endif, then rerun the audit. Expect
the specific unguarded legacy API finding to disappear if the documented
source heuristic recognizes the example. No input setting or executable
source is created by the Workshop. Do not assume a clear heuristic
means runtime input behavior is correct.

The Workshop never deletes samples. Remove a disposable project through
your normal project management workflow only when no longer needed.
No rendering conversion, actual controller playback, all-platform
compatibility or store acceptance is asserted. Read the suite's private
licence and separate exact acceptance receipt.
