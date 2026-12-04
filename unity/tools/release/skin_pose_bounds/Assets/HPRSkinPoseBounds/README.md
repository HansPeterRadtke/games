# HPR Skin Pose Bounds 0.1.1 — private evaluation candidate

Open Tools > HPR > Skin Pose Bounds, select an enabled scene Skinned Mesh
Renderer, set a nonnegative tolerance in world units, then inspect the
current pose. The tool uses Unity's native CPU mesh snapshot and compares
its scale-compensated vertices transformed into world space with the renderer's reported world-axis-aligned
bounds. It shows the count outside the tolerance and the largest per-axis
excess, alongside both bounds and Update When Offscreen state.

This is an explicitly captured current pose, not automatic animation
sampling or proof of visibility, correct rigging, GPU skinning, shader
deformation, camera/frustum behavior or other poses. Inspect again after
changing pose or bounds. Cloth, unavailable data, singular transforms,
incomplete snapshots and meshes above 250,000 vertices are not evaluated.
The tool does not write assets, change import settings, change rendering
bounds or enable offscreen updates. Copy is an explicit clipboard action.
No runtime component or network dependency.

Private evaluation only. Native installation/GUI/pipeline qualification
pending; no commercial distribution permission.
