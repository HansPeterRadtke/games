# HPR Skin Binding Delta 0.1.0 — private evaluation

Read-only before/after comparison of weighted bone slots and live transform
references for a selected Skinned Mesh Renderer. The same live mesh and
exact observed bind-pose and weight stream are required. No rig repair,
rendered deformation certification or runtime code is provided.

The twelve vendor files and seven GUIDs in both independently imported
Unity 2022.3.22f1 and 6000.6.8f1 native packages match this exact source.
Real native mesh tests use a saved synthetic four-vertex quad with five
influences on one vertex, eight total influences and six bone slots.
The tool distinguishes same-name swapped transforms, weighted and unused
null slots, short arrays, changed root, changed pose/weight data, separate
mesh instances, destroyed references and absent/empty meshes. Both actual
GUI baseline and comparison buttons were clicked and the authentic original
screenshots show the two changed references and unchanged weighted slots.

No claim of an actual rendered character, imported unreadable mesh,
real rig correctness, URP/HDRP or fast Play Mode acceptance is implied by
these Built-in tests. Private author QA uses an obsolete export method in
the latest editor; no such vendor compiler warning/error was observed.
The vendor README marks the package private evaluation pending broader
qualification. The private fixture sources/runners in qa/ are excluded
from vendor assets, and require the retained exact manifest and receipt
scope with broker admission. No commercial distribution or public upload
is authorized; see private source notices and exact seller evidence.
