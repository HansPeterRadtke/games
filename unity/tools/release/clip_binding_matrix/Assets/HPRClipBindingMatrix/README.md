# HPR Clip Binding Matrix 0.1.4 — private evaluation only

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


## Buyer quick start — 0.1.4

Historical 0.1.3 qualification: the exact prior revision had real Unity 2022.3.22f1 and 6000.6.8f1 buyer imports, Unity 6.6 practice interaction and all 34 local Asset Store Tools checks.

1. Import only `Assets/HPRClipBindingMatrix` and its root metadata. The `qa/` directory is producer-only.
2. Open **Tools > HPR > Clip Binding Matrix**, select the saved clip and two to six saved prefab roots, then inspect. The tool is read-only.
3. For the included practice example, open `Examples/ClipBindingPractice.unity` and follow the documented matching-root and rename exercise.
4. Re-run comparisons after changes; stale or mismatched baselines are refused rather than silently reused.

The 0.1.4 revision changes consumer documentation only. Editor implementation, GUIDs and example assets are unchanged. This revision itself has not received a new native import or GUI run; the cited Unity and seller evidence belongs to the unchanged 0.1.3 revision.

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

The preceding 0.1.2 private release was verified in Unity 2022.3.22f1 and
6000.6.8f1, including the native matrix and saved baseline tests and
the actual Unity 6.6 baseline clipboard workflow. This revision adds a
practice example and updated documentation; see its separate qualification
evidence for the exact archive.

Imported baselines with a numeric/object-reference mode conflict are refused.


## Practice example and documentation

Open `Examples/ClipBindingPractice.unity` to view three original schematic
joint assemblies. The blue and green assemblies have compatible `Arm/Tip`
paths; the orange assembly intentionally has `RenamedArm/Tip` instead.
The scene is a visual reference, not a running animation or a production
robot model. Its materials are intended for the Built-in Render Pipeline.
The diagnostic does not depend on these materials or the scene rendering.

1. Open Tools > HPR > Clip Binding Matrix. From the Project window choose
   `Examples/TipTravel.anim` as Shared clip. Choose the saved prefab assets
   `CompatibleBlue.prefab` and `CompatibleGreen.prefab`, not their scene
   instances. Inspect. The saved position binding is exposed as three
   numeric X/Y/Z curves by Unity. Expect three rows, six resolved cells and
   no missing or review cells. Uncheck the issues-only filter to see them.
2. Add `RenamedOrange.prefab` as the third saved prefab and inspect again.
   Expect six resolved and three PATH_MISSING cells. The missing cells refer
   to the same three grouped position properties on the orange prefab.
   A matching appearance does not establish compatible animation paths.
3. For a before/after exercise, duplicate the blue and green prefab assets
   into a separate folder under Assets outside this package. Use only those
   two copies in the tool; inspect and capture a baseline. Copy its text if
   desired. Open the green copy in Prefab Mode, rename `Arm` to `RefactoredArm`,
   save it, exit Prefab Mode, and inspect the same two saved prefab identities
   again. Expand Before / after binding observations and show changed cells.
   Expect three resolution-loss cells on the green copy and three unchanged
   resolved cells on the blue copy. Reordering the same two copies does not
   invalidate the baseline. Do not select the original sample assets for this
   deliberate modification. A new copy has a different identity: capture a
   new baseline if you replace a selected prefab or switch Editor versions.
4. Clear and restore the baseline using its copied text if desired. Delete
   your disposable copies only when you no longer need them. The diagnostic
   does not write assets, repair bindings, or run the clip.

A Unity clip can contain grouped curves: an authored position curve can
expose all three axis bindings after saving. The matrix counts native
binding observations, not the number of manual keyframe authoring actions.
No automatic retargeting, runtime animation playback, or material-pipeline
compatibility is claimed. Private evaluation only; no commercial grant.
