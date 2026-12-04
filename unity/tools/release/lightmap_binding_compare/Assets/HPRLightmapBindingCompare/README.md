# HPR Lightmap Binding Compare 0.1.1 — private evaluation
Open Tools > HPR > Lightmap Binding Compare. Select saved, unchanged loaded
scene objects with Renderer components (direct components only). Capture a
baseline, make the desired lighting/scene-loading change yourself, select
the corresponding objects and capture current. The tool observes current
engine-reported lightmap bindings; it distinguishes index remapping from
changes to saved texture identity or atlas transform. A partial selection,
unsaved scene, duplicate identity, missing binding or transient texture
cannot certify equality. An empty capture is explicitly not comparable. Missing selection is not evidence of deletion.
No texture pixels, probes, shader behavior, bake result or Player output are
tested. No automatic repair, scene loads, runtime component or dependency.
Captures exist only in the live Editor window. Closing or recreating it,
or reloading scripts/domain, clears both captures; copy before such a change.
Copy explicitly writes observations to the clipboard. Cross-domain or
cross-session comparisons and unverified Editor/pipeline combinations are
outside supported scope.
Private evaluation only; no commercial distribution permission.
