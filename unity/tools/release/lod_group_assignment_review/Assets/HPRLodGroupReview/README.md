# LOD Group Assignment Review — private candidate 0.1.0

Open **Tools > HPR > LOD Group Assignment Review**. Select one loaded scene
hierarchy or prefab asset. Review assignments. The first tab lists observations;
the second shows each group's exact native thresholds, slots and fade settings.
Use hierarchy sibling indices to distinguish repeated names. Filter and page
through findings. Export a complete matching snapshot to a fresh ordinary
directory outside the project. Changed assignments require a fresh review.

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
