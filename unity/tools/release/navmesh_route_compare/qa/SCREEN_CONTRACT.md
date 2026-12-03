# NavMesh Route Compare — screen, module and metric contract
Decision: Can my chosen navigation agent type reach these two points
on the currently registered baked meshes? How does the route change
if one permitted area or its traversal cost changes? Do not create
or move an agent, bake meshes, alter costs, scenes or project settings.

Primary: exact start and destination positions, explicit agent type,
optional selected scene agent's type and area mask, endpoint radius.
Compare button produces a measured snapshot, not an always-live result.
Baseline and hypothetical status (complete / partial / invalid /
endpoint unavailable / error), displacement from each requested point,
corner-polyline distance and top-down route schematic, with requested
endpoints distinct from projected points. Partial never labeled reachable.
If snap positions differ, warn that distances are not directly comparable.
Same-type overlapping meshes and stacked floors remain ambiguous.
No estimate of travel time or weighted actual A* cost.

Input changes clear measured results; hierarchy/project/undo/play-state
changes invalidate; always show measurement time and "snapshot" because
arbitrary external navigation changes might emit no event. A queued
comparison visibly acknowledges before synchronous bounded one-pair
queries run. Cancel pending request; no continuous querying. No
claim of interrupting synchronous native path calculation.

Metrics: "Start/target snap" = Euclidean displacement between
requested and sampled position, Unity world units, 2 decimals, selected
query; informs whether route is answering intended endpoint. "Route
length" = sum Euclidean lengths of returned corners, Unity units,
2 decimals, not weighted cost; complete/partial separately labeled.
"Age" = elapsed seconds since query, 1 second precision; no freshness
guarantee. Cost multiplier = selected area cost from global settings or explicit
hypothesis, dimensionless traversal penalty, not speed. Radius world
units, input, 0.01–10. Agent type names/IDs are labels. Diagram
orthographic X/Z schematic, common scale, not a NavMesh or height map.
Controls and warnings visible, no internal IDs beyond agent type
disambiguation. Actual tests with registered typed meshes and complete,
partial, unsampled routes, area override, no mutations, real import
and editor interaction. Wide/narrow original screen captures.

Native v0.1.0 failed because Unity logged that GetAreaCost and SetAreaCost require an active agent on a mesh. v0.1.1 intentionally uses global costs and copies only an agent component type/mask, including inactive scene agents. The hypothetical query never changes either. Exact negative native log is retained separately.
