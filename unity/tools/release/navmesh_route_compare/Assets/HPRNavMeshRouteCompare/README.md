# HPR NavMesh Route Compare 0.1.1 — private evaluation
Choose Tools > HPR > NavMesh Route Compare. Open a scene with registered
baked navigation meshes. Set two world positions or select scene transforms.
Choose the actual agent type or copy a scene NavMeshAgent's type and mask. All baseline costs are
project-wide, not individual runtime agent overrides. Optionally select a baseline mask. Pick one hypothetical area
inclusion, exclusion or cost multiplier and press Compare routes.

The tool performs two independent typed engine queries with bounded endpoint
snapping. Complete means the engine returned a complete path to its sampled
destination. Partial means the destination was not reached, even if a path
exists. The comparison shows displacement from the requested positions,
geometric corner length and a top-down route schematic. A changed sampled
endpoint invalidates direct length comparison. Costs affect routing, not
movement speed. Nothing is applied to an agent, scene, navigation mesh,
project settings or runtime. No dependencies or network features.

Measurements are explicit snapshots of currently registered data, not live
movement guarantees. Recompare after baking or changing navigation.
Nearby stacked floors or overlapping meshes for the same agent type can
still be ambiguous. No visibility, line-of-sight, dynamic avoidance,
off-mesh-link completion, gameplay, reachability across unloaded scenes,
or Player-platform guarantee. Native CalculatePath is synchronous and a
large mesh may take time; the queued action can be cancelled before it
begins. One pair per click, no continuous path queries. The editor tool
uses Unity's built-in AI module; the scene needs actual registered
NavMeshData, which the tool does not generate.

Private evaluation only. See exact private test receipts for tested versions
and fixture scope. No commercial distribution or marketplace approval.
