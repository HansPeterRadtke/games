# HPR Clip Binding Matrix 0.1.2 — private evaluation only

Open Tools > HPR > Clip Binding Matrix. Choose one saved animation clip and
two to six distinct saved prefab assets under Assets, each with an Animator
on its root. Inspect. The exact same clip is compared against all selected
roots; differences identify which paths and component types are absent, or
where Unity cannot resolve a property. Numeric and object-reference curve
bindings are separate. Missing paths, ambiguous same-name branches and
ambiguous component instances are not automatically repaired. A resolved
cell means the Editor resolved a visible target and property, not that it
is the intended object or that its key values/playback are correct.

Humanoid and internal optimized skeleton scopes are review-only. Unusual
hierarchy names, unqualified bindings and unresolved native targets are
review-only. This is an explicit clip comparison, not discovery of which
clip an Animator Controller will actually play. No editing, scene execution,
runtime component, network or third-party dependency. Bounded to six
roots, 256 curves and 8,192 transforms per root. Each visible hierarchy
is indexed once with ordinal name matching; a repeated intermediate
name is ambiguous even if only one branch contains the final child. Results are a capture;
inspect again after changes. Private evaluation only, no commercial rights.


Before / after comparison: save intended changes, inspect the chosen clip
and prefabs, then expand the comparison panel and capture a baseline. Inspect
again after editing. Only the exact same clip GUID and long local file ID,
the same set of prefab identities, and the same Editor version compare.
Order and asset-path/name changes alone do not change identity. The comparison
shows newly missing bindings, uncertain resolution, newly resolved observations,
review changes, and added/removed curve rows separately. Unchanged missing
and review cells remain counted. It does not infer a rename from a removed
and an added row. If Unity returns no curves, the result is explicitly
NO_CURVES rather than a compatibility pass.

The optional local Copy baseline text and Paste baseline text buttons allow
saving the bounded versioned text in a private file or review. They do not
write files or access a network. Copied text includes project paths and
asset identifiers; share only intentionally. Malformed, incompatible or
oversized text is refused without replacing the existing baseline.
Full component type and assembly name, binding path, property, curve kind,
and binding mode flags determine row identity. Managed-reference fields are
review-only. This compares observed status, not file hashes, animation key
values, intended object identity, Animator Controller usage or playback.
A changed Editor version, clip subasset ID or prefab set requires recapture.

This revision's native import, real mouse interaction and baseline clipboard
workflow remain unqualified until licensed Editor tests are available.

Imported baselines with a numeric/object-reference mode conflict are refused.
