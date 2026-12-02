# HPR Input Action Contracts

Find saved action references that no longer resolve, prefab PlayerInput defaults that name a missing action map or control scheme, disconnected saved action-event routes, and missing method names on enabled connected callbacks. This complements (does not replace) HPR's legacy/new Input API migration audit.

Open **Tools > HPR > Input Action Contracts**. Select an optional Assets folder, scan in stable Edit Mode, search or filter findings by severity, select the exact original saved reference or source prefab, or export a new JSON file outside the project. No files or project settings are automatically changed. No package is installed by the tool. It inspects the installed official Input System assembly and known saved properties; if unavailable or unsupported, the result is INCOMPLETE.

Errors identify an unresolved saved contract, not proof of a broken game. An unset default map or actions asset is a review because runtime code may intentionally supply it. Empty scheme is allowed. Saved InputActionReference objects and imported action-asset subobjects are inspected through the asset index. PlayerInput is inspected in saved prefabs, including nested/inactive components. Scene-only objects, nested fields, arrays/lists, ScriptableObject consumers, dynamically assigned references, binding interactions/processors, rebinding, device connectivity and Player behavior are not validated. Direct prefab script fields have separate optional coverage described below. It does not fix the Input System engine or an importer bug.

Scans are bounded and cancelable. Partial or unknown coverage is INCOMPLETE. A filter with no matches does not change the original verdict. Verify actual input behavior in Play Mode and the target Player. Consult the separate exact package receipt for native test versions; private evaluation only. No redistribution or commercial license.

### Finding navigation and scan scope

Finding headings explain the saved configuration problem in ordinary language. The original diagnostic codes remain searchable and unchanged in JSON; reports also carry the saved source GUID, local identifier and source kind when available. Exact reference selection distinguishes imported subassets at the same path. Prefab selection highlights the saved prefab root, with the nested component location shown in the finding. If the original asset has changed or cannot be identified, selection refuses to substitute another object. Rescan after changes. The displayed scanned folder remains the original report scope even if a different folder is selected. Clearing filters restores all original findings without rewriting the report. Scanning is unavailable during Play Mode or editor transitions.

### Saved action-event routes

For prefab PlayerInput components using Invoke Unity Events, the scanner examines the saved action event rows through the installed package's public read-only accessors. A missing or malformed action lookup with enabled saved listener entries is an error in the saved contract; an empty/unconfigured or disabled row is a review. Name-based lookups that resolve are reviews, not false missing-action errors. A stable identifier can remain valid when its display label changes. Duplicate configured rows for the same stable action identifier are reviews. Retained event rows under other notification modes are not active routes. If the assigned actions asset is missing, the report explicitly leaves resolution unverified, since runtime code may intentionally supply it.

The report includes inspected event-row, listener-entry and connected callback counts. Unknown API shape, notification state, listener state, missing event collection, unreadable event entries and exceeded scan limits fail closed. No Unity event is invoked. Listener entries are identified from saved enabled state and a nonempty method name. On resolved action routes, the tool checks whether the saved enabled method name exists on the live target type or any base type. A missing method name is an error; an unresolved target object is a review because static listeners may not have a target object. Disabled, empty and disconnected listener rows are not checked for callback names. Method overload, signature, argument compatibility, static target type, runtime-added callback, device binding, actual invocation and Player behavior are not certified. This revision requires its own native acceptance; earlier screenshots and native receipts do not certify its changed interface or behavior.


### Optional direct prefab input field coverage

Enable **Inspect direct prefab input fields** before scanning. The normal
reference, PlayerInput and callback checks still run. The additional scan
inspects direct declared public or explicitly serialized InputActionReference
fields of saved prefab script components, including inherited private
serialized fields, nested prefab hierarchy and inactive components. It reads
the saved SerializedObject property, not the live C# field or a user getter.
A valid assigned action is checked even if its reference/asset is outside
the chosen scan folder. Errors describe a malformed or unresolved saved
action contract at that consuming prefab field. Empty or unresolved object
assignments are reviews; null alone cannot tell whether an assignment was
lost or intentional. A version-dependent public object identity, when
available, distinguishes an unresolved nonzero identity; no runtime
failure is inferred. Missing scripts, ambiguous field names, unreadable
declared properties, exceeded limits and cancellation fail closed.
Findings retain the exact prefab identity and component/field location.
The report and window distinguish requested coverage, counts and unrequested
scope; changing the option requires a new scan. This is not a general
missing-reference scanner, nor a fix for Unity's historical property drawer
or serialization bugs. No scene objects, ScriptableObject consumers,
arrays/lists or nested serialized objects are inspected by this option.
The readable-coverage revision uses a full-row checkbox so its complete
label is visible even at the minimum supported floating window width.
The scan behavior and saved-field scope are unchanged. Consult the exact
revision's separate native acceptance and screenshot receipt. No new
commercial or runtime compatibility claim is implied.
