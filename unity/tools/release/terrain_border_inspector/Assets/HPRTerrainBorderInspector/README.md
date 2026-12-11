# Terrain Border Inspector — private evaluation 0.1.1

A read-only Editor tool for diagnosing terrain tile borders before changing them.

## Quick start

1. Save your ordinary scene and both TerrainData assets. Finish any painting or
   GPU heightmap updates using your normal workflow; this tool does not sync
   GPU data or save your work.
2. Open **Tools > HPR > Terrain Border Inspector**. Drag two enabled root
   Terrain components into A and B, or select exactly two Terrain GameObjects
   and use the selection button (the active object becomes A). An invalid
   selection clears both previous inputs and their report; select two valid
   terrains and inspect again.
3. Pick the facing edges using world axes. If B is east of A, use A +X /
   B -X. If B is north of A, use A +Z / B -Z. Set separate horizontal and
   height tolerances, in Unity world units (default 0.01 each).
4. Inspect saved borders. Positive separation is a horizontal gap; negative
   is overlap. A full-span result requires both endpoints within horizontal
   tolerance and a positive common span. A gap, overlap or partial edge may
   still have a compared projected height span: this does NOT mean it touches.
5. The graph compares A in teal and B in orange along the exact common
   world-axis span. All edge breakpoints from both grids are used, including
   mismatched resolutions. Maximum absolute height difference, signed B minus
   A, location and length-weighted RMS (root mean square) are computed from
   the piecewise-linear CPU samples. A reported height within tolerance does
   not certify the other observations or a rendered seam.
6. Review both reciprocal neighbor links, group IDs, auto-connect, shared
   TerrainData, draw-heightmap flag, and border hole-cell counts. Hole counts
   cover each ENTIRE facing edge, not just its common portion. These are
   independent observations, not automatic repair recommendations.
7. Copy snapshot JSON only if needed. The report is a dated snapshot, not
   live monitoring; inspect again after scene, settings or terrain changes.

## Included native practice scene

Open Examples/BorderPractice.unity in a disposable project or after saving
your own work. The three original terrain tiles have deliberately different
world offsets, vertical ranges and grids. Assign Practice A and Practice B;
choose A +X / B -X. Their footprints meet, but B has a deliberately narrow
height bump between two of A's coarser samples, so the max difference is
approximately 1.25 world units at Z = 48.4375. B also has a facing-edge hole.
The different height grids matter even though the tile dimensions match.
Assign Practice A and Practice C; choose A +Z / B -Z. Their CPU border heights
match within the default 0.01 tolerance despite different Y offsets and
height ranges. Actual neighbor link fields are reported, not assumed.
Use Swap A / B and compare the opposite orientation. Try changing the
tolerances without changing the saved sample. No terrain assets are edited.

## Deliberate limits

Two distinct saved enabled root Terrain objects in the active ordinary
scene, unit local scale and identity rotation; persistent clean TerrainData
under Assets, heightmap resolutions 33 through 4097, world-coordinate
magnitude at most one million, positive dimensions. Dirty scenes/data,
Prefab Mode, previews, Play Mode, rotated/scaled or nested terrains are
refused. The tool does not switch build target, install packages, connect
neighbors, sample shader or normal maps, triangulate rendered terrain LOD,
inspect physics, fix seams, handle streaming/runtime or certify device
rendering. Native CPU samples are quantized by Unity. This tool cannot
prove that outstanding GPU-only edits have been synchronized. Finish those
edits before comparing. There is no network use or background job.

Private evaluation only. No commercial distribution or retail permission.
