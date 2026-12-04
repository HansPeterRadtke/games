# HPR Skin Binding Delta 0.1.1 — private evaluation candidate

Open Tools > HPR > Skin Binding Delta. Select a Skinned Mesh Renderer in the
object field. Capture a baseline, make your intended bone assignment change
yourself, then capture current. The comparison requires the same live mesh
and exact observed bind-pose and weight stream. It distinguishes live
transform references even if names are identical. A changed reference may be
intentional; it does not prove a wrong rig. Missing weighted references and
unavailable bind poses require review; unused slots do not imply a failure.
Counts are vertices with stored nonzero weights per slot; they can overlap.
The maximum stored influences per vertex, observed model import settings,
mesh Read/Write state, renderer quality, project skin-weight quality and
active quality level are captured separately. A difference in these rendering
settings is reported even when stored weights and bone references agree.
This does not determine the effective GPU skinning influences, actual
deformation, or how many influences a source file lost during import.

No automatic repair, transform modification, asset import-setting change,
runtime scripts, deformation or pixel check. Read-only in Edit Mode; capture
is bounded to 250,000 vertices, 2,000,000 influences and 4,096 slots. Empty,
inaccessible and incomplete weight data are not certified. Blend-shape and
cloth-only meshes are outside this check. Live captures reset on Play Mode
transitions, script reload or window close; destroyed references and different
mesh objects are not comparable. Copy explicitly writes a textual report to
the clipboard. No saved customer data or network requests.

Private evaluation only; native installation/GUI/pipeline qualification
pending. No commercial distribution permission.
