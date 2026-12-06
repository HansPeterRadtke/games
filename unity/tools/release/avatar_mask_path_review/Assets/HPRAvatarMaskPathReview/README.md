# Avatar Mask Path Review — private candidate 0.1.0

A read-only diagnostic for animation authors checking whether saved transform
mask paths correspond to the visible hierarchy of a selected rig. Use Tools >
HPR > Avatar Mask Path Review. Choose a saved Avatar Mask, the exact expected
root GameObject (a prefab or scene object), and optionally a saved Animation
Clip. Review missing active and inactive mask entries, duplicate mask entries
and ambiguous hierarchy paths. An empty path denotes the selected root.
Comparison is exact and case-sensitive, not a bone-name guess. All visible
children, including inactive objects, are included.

The optional clip tab observes float bindings whose type is Transform. It
counts exact active, exact inactive, unlisted and unresolved paths; other
bindings (including object curves and humanoid muscle curves) are excluded.
Unlisted is not proof of exclusion from the animation. Do not infer actual
mask inheritance, humanoid body-part precedence, hidden optimized skeletons,
runtime layer blending, importer filtering, retargeting or animation correctness
from this report. Use the actual target rig root and validate playback separately.
The mask and clip must be saved; the root is the current visible hierarchy.
Changing project or hierarchy state can invalidate the report; rerun before use.

Bounded to 8192 visible transforms, 8192 mask rows, 20000 total clip bindings,
6000 stored result rows and paths up to 1024 characters. Canceled or unsupported
reviews are incomplete. Native Unity API enumeration itself is not a hard
memory sandbox. The only optional write is a new JSON file outside the project.
The report may contain private asset names. No reference changes, mask editing,
reimport, runtime component, third-party implementation, telemetry or network.

Private evaluation only. See LICENSE.md. Do not include private QA fixtures
in the candidate package. Native validation and seller review are distinct
from commercial release authorization.
