# HPR Prefab Override Risk Gate — PRIVATE candidate

Open Tools > HPR > Prefab Override Risk Gate. Scan saved prefab and variant assets in Assets, or narrow to one folder. The tool reviews stored property modifications for missing targets and unresolvable serialized property paths, and does not remove, apply, or revert any override. Reports are create-only JSON outside the Unity project, with findings and explicit incomplete status.

Review warnings against each prefab in the normal Inspector. Some missing paths may be unsupported serialization, not defects. Unity returns default overrides and invalid overrides in the same API. The scanner skips default overrides and NEVER claims a passing scan proves live animation/UI/physics behavior, scene instances, managed-reference migration or Player compatibility. Use with source control and your own tests. Do not distribute until real native Editor, clean buyer import, GUI and licensing checks are complete.
