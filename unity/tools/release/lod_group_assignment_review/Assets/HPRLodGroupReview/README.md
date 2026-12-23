# LOD Group Assignment Review — private candidate 0.1.1

Open **Tools > HPR > LOD Group Assignment Review**. Select one loaded scene
hierarchy or prefab asset. Review assignments. The first tab lists observations;
the second shows each group's exact native thresholds, slots and fade settings.
Use hierarchy sibling indices to distinguish repeated names. Filter and page
through findings. Export a complete matching snapshot to a fresh ordinary
directory outside the project. Changed assignments require a fresh review.

## Buyer quick start

After importing the package, open **Tools > HPR > LOD Group Assignment Review**, select the hierarchy or prefab you want to inspect, and press **Review assignments**. The report is read-only: it does not rewrite the scene, change LOD settings, load another scene, or repair anything automatically.

For a handoff, first save the project state you want reviewed, run a fresh review after any assignment change, and use **Export fresh matching review outside project** to create the JSON snapshot in a normal directory outside the Unity project. Existing export files are never overwritten, and exporting an unsaved or stale review is refused.

## Tested editor compatibility

The private candidate has been exercised against Unity **2022.3.22f1** and **6000.6.8f1** with the native fixture and fresh-project import checks recorded in the accompanying private seller evidence. The package is still a private candidate; those tests do not constitute Asset Store approval, redistribution rights, runtime performance certification, or a guarantee for every project configuration.

The review checks native LODGroup renderer slots against their current
serialized references. It separates null/unresolved slots, duplicate slots,
shared registration across inspected groups, reuse across levels in one group,
outside-root/outside-group links, and renderers not assigned to any inspected
group despite being beneath the nearest inspected group. Nested groups
themselves are not an error. Empty levels, repeated renderers across levels,
inactive objects and independent renderers can be intentional. The tool shows
current quality LOD bias and maximum level; it does not decide the effective
LOD for a particular camera, platform or runtime script. No bounds
recalculation, mesh simplification, repair, scene loading or runtime changes.

Current loaded or persistent asset state only; an unsaved scene is not a saved
asset certification. Groups outside selection are not inspected, even when
their references affect the selected objects. External labels identify
observations, not a globally unique scene identity. Unsupported native layout,
missing scripts, exceeded bounds or cancellation mark coverage incomplete.
No model asset, Player performance or pipeline compatibility is certified.
Native exact-version tests and commercial approval are separate. Private
license applies. No public Asset Store publication or redistribution approved.
