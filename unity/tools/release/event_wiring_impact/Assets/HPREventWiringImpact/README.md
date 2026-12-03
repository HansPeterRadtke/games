# HPR Event Wiring Impact 0.1.2 — private evaluation
Choose Tools > HPR > Event Wiring Impact. Select scene objects, prefab
assets or ScriptableObjects and scan their serialized fields and children;
alternatively choose currently loaded non-preview scenes. Current selection and captured scan scope are shown separately; changing selection to locate a result does not silently rescan. Empty selection is not a successful scan. Filter saved calls
by target object (a GameObject includes its components), method or source text,
or attention status. Locate a source/target or copy matching results.
A method that resolves to the expected void signature is structurally compatible,
not a guarantee that a callback fires. Disabled and blank slots are distinct.
Unresolved targets, unknown argument types, inspection gaps and work limits
are explicit. A null target with saved method can be a static callback.
No listeners are invoked, no files are written and no automatic repairs are
applied by this tool. Unity's own serialization lifecycle may run as part of
normal Editor inspection. No runtime listener, Player, unopened scene, package
dependency, arbitrary custom event subclass or full-project coverage claim.
Scan bounded to 2000 objects, 200000 properties and 10000 rows; rescan on changes.
Private evaluation only; no commercial distribution approval.

Selection identity is compared using the actual selected objects, not a shortened display label. Subassets sharing an asset file are individually identified. Repeated ScriptableObject selections are counted once.
