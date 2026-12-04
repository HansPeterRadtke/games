# HPR Clip Binding Matrix 0.1.0 — private evaluation only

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
