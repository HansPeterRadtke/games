# HPR Prefab Override Risk Gate — PRIVATE candidate

Open Tools > HPR > Prefab Override Risk Gate. Scan saved prefab and variant assets in Assets, or narrow to one folder. The tool reviews stored property modifications for missing targets and unresolvable serialized property paths, and does not remove, apply, or revert any override. Reports are create-only JSON outside the Unity project, with findings and explicit incomplete status.

Review warnings against each prefab in the normal Inspector. Some missing paths may be unsupported serialization, not defects. Unity returns default overrides and invalid overrides in the same API. The scanner skips default overrides and NEVER claims a passing scan proves live animation/UI/physics behavior, scene instances, managed-reference migration or Player compatibility. Use with source control and your own tests. Do not distribute until real native Editor, clean buyer import, GUI and licensing checks are complete.


The review also lists **added and removed components and GameObjects** in saved prefab/variant instances. These are common, legitimate prefab edits, not errors: each affected category is reported for a human review, with a count; missing/failed structural results make the scan incomplete. A separate warning identifies non-default overrides using numeric array or list positions, where reordering the source collection could change which entry receives the override. The tool cannot infer intended object identity or automatically detect a true game bug.

An empty property-override list does **not** mean no other overrides exist. A limited result is labelled `CLEAR_WITH_LIMITS` only when the checked roots contain no review findings; uninspected prefab roots, exceptions, scan cancellation, and scan caps never produce a clean result. All findings are grouped by prefab in the window, and the first eighty are shown; the create-only JSON retains the full bounded report. The progress panel can be cancelled safely.

These features are SOURCE-LEVEL TESTED with simulated Unity APIs, but actual Unity Editor execution and independent buyer-package installation are still pending. Do not treat this candidate as ready for external buyers or as a validated Unity Asset Store product.

The scan limits cumulative processed Transform records to fifty thousand across the inspected prefab assets, then reports `INCOMPLETE`; narrow to a smaller folder if this happens. This limits the scan traversal, not Unity API array allocation. An incomplete scan never certifies the saved prefabs.
