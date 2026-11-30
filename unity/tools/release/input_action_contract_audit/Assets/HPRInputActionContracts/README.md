# HPR Input Action Contracts

Find saved action references that no longer resolve, and prefab PlayerInput defaults that name a missing action map or control scheme. This complements (does not replace) HPR's legacy/new Input API migration audit.

Open **Tools > HPR > Input Action Contracts**. Select an optional Assets folder, scan in stable Edit Mode, search or filter findings by severity, select the exact original saved reference or source prefab, or export a new JSON file outside the project. No files or project settings are automatically changed. No package is installed by the tool. It inspects the installed official Input System assembly and known saved properties; if unavailable or unsupported, the result is INCOMPLETE.

Errors identify an unresolved saved contract, not proof of a broken game. An unset default map or actions asset is a review because runtime code may intentionally supply it. Empty scheme is allowed. Saved InputActionReference objects and imported action-asset subobjects are inspected through the asset index. PlayerInput is inspected in saved prefabs, including nested/inactive components. Scene-only objects, arbitrary component fields that are unassigned, action events, dynamically assigned references, binding interactions/processors, rebinding, device connectivity and Player behavior are not validated. It does not fix the Input System engine or an importer bug.

Scans are bounded and cancelable. Partial or unknown coverage is INCOMPLETE. A filter with no matches does not change the original verdict. Verify actual input behavior in Play Mode and the target Player. Consult the separate exact package receipt for native test versions; private evaluation only. No redistribution or commercial license.

### Finding navigation and scan scope

Finding headings explain the saved configuration problem in ordinary language. The original diagnostic codes remain searchable and unchanged in JSON; reports also carry the saved source GUID, local identifier and source kind when available. Exact reference selection distinguishes imported subassets at the same path. Prefab selection highlights the saved prefab root, with the nested component location shown in the finding. If the original asset has changed or cannot be identified, selection refuses to substitute another object. Rescan after changes. The displayed scanned folder remains the original report scope even if a different folder is selected. Clearing filters restores all original findings without rewriting the report. Scanning is unavailable during Play Mode or editor transitions.
