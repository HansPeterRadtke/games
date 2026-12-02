# Collider Pair Lab: screen and module contract, v0.1.0

Mode: diagnostic and comparison. User goal: identify which saved 3D collider
layer rules allow or suppress contact for a specific pair, and compare
potential changes before editing the project.

Primary questions: which two exact collider components am I inspecting?
Does the current layer decision allow or suppress the pair? Which matrix
entry, include/exclude rule or priority explains that? Are there other
known reasons not to infer contact? What happens if I change just the
pair-specific rules? Visible answers: two typed object selectors, current
result with rule text, compact per-side reasoning, separate labeled
hypothetical inputs/result. No automatic changes; no green claim of actual
contact. The observed selection is refreshed on demand and visible scope
is invalidated immediately when selections change. Current observations
are recalculated on draw, not a stale saved verdict. No background scan.

Secondary questions: per-collider layer names/numbers and priorities,
attached body scope, explicit pair ignore, active/enabled, trigger or
separate physics scenes. No raw bitmasks, instance IDs, or diagnostic
stack traces needed by default. Allow object ping through ordinary picker
and use exactly two unambiguous selected scene GameObjects. Reject
persistent prefab assets, ambiguous/unsupported components, transition
state, unsupported body-mask interactions. Different scenes sharing the
same physics scene are not automatically disconnected.

Actions: assign A/B, use two selected objects, copy current layer-rule
inputs into hypothetical comparison, independently edit the hypothetical
matrix, per-side override and priority, reset hypothetical to example.
No calls to change physics settings, edit colliders, simulate physics,
save scene or assets, or attach runtime components in the buyer tool.
Controls respond synchronously; source read failure explicitly unknown.
No input-device or 2D/ECS/character controller/runtime callback assertion.

Acceptance: real compile, actual native independent buyer import, a private
empty disposable physics-scene fixture with physical wall-stop/pass observations on
matrix, include/exclude, both-mask, priority ties and irrelevant-mask
cases. Restrict results rather than guessing unsupported rules. Verify
unchanged original scene/project inputs by readback. Native GUI actual
interaction with observed pair and what-if values at wide/narrow widths;
reject clipping/overlap, stale selection, missing uncertainty, mistaken
actual-versus-hypothetical scope. Current native QA only establishes
observed versions/conditions; runtime platform certification is separate.

Native QA correction: the installed Unity6 Editor rejected runtime CreateScene with local physics in Edit Mode. The separate clean buyer now creates a blank default scene, uses explicit script simulation and restores the original matrix and simulation mode. The buyer tool never simulates or writes scene state.

Actual native negative control: 120 original physical wall tests in Unity6, six mismatches when a side had only unrelated override bits but won or tied the priority conflict. v0.1.1 distinguishes no overrides from unrelated overrides; the hypothetical selector exposes this state. Retest real physical outcomes before asserting acceptance.
