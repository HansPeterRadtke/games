# Screen contract
Question: Which saved persistent UnityEvent calls refer to this object/method,
and which assigned calls need attention before a refactor?
Scope selected scene/prefab roots (including children) or selected
ScriptableObjects; alternatively loaded non-preview scenes. Never opens
other scenes or instantiates prefabs. No runtime listeners, automatic repair,
method invocation or project-wide guarantee. Inspect serialized fields only,
including arrays, nested fields and supported managed-reference paths.
Bound object/property/row work; show explicit partial/unknown and coverage
gaps. Show status and target/source in words, stable field path and slot.
Compatible means static signature check, not successful runtime invocation.
Null target plus saved method is unresolved (static callback may still work),
not claimed broken. Disabled/empty slots distinguished. Invalid and unknown
separate. Reverse lookup by exact Unity object or its GameObject components,
never name matching alone. Scope counts, scanned objects, rows and skipped
objects/coverage notes are integers for the current snapshot; filtered count
is current visible rows. No fabricated percent or time. Manual scan queued
after repaint, not a continuous expensive scan; cancel before start. Changing
scope or scene invalidates the snapshot. A target/search filter does not rescan.
Selection/Ping and clipboard only on explicit click. No disk export or writes.

The original v0.1.0 GUI witness rejected a scan with unexpected scope; the cause was not established from its brief error alone. v0.1.1 explicitly displays the current and captured selection, prevents empty-selection scans and wraps long result cards. The revised witness arms the intended scene selection after Editor startup and reports actual counts on failure. Do not silently relax the 19-call requirement.
