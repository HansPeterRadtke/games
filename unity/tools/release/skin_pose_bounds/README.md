# HPR Skin Pose Bounds 0.1.1 — private evaluation

Read-only current-pose observation: the native CPU mesh snapshot is
compared with the renderer's reported world-axis-aligned bounding box.
It shows the number of vertices beyond tolerance and the largest
per-axis excess. No animation sampling, automatic fix, GPU visibility
claim or runtime component.

The first private candidate failed a nonuniformly scaled hierarchy:
native BakeMesh(false) already incorporated the scale, and applying
the complete world matrix again gave incorrect coordinates. An
independent native probe compared four coordinate mappings across
five controlled transforms. BakeMesh(true) with the full transform
matched the separate bone-world oracle within two millionths of a
world unit on the installed Unity 2022 editor. The original failure and
exact earlier candidate remain in the private evidence index.

The corrected twelve vendor files and seven original GUIDs passed
independent native export/import and actual graphical inspection in
Unity 2022.3.22f1 and 6000.6.8f1 Built-in. Independent expected world
coordinates for the fully weighted moving child agreed for unit,
nonuniform, rotated and reflected hierarchies. Both editors passed
known contained/outside pose controls, invalid input and singular
transform controls, and a real imported non-readable original FBX
fixture. The actual graphical click showed four outside vertices;
saved fixture and vendor bytes remained unchanged. Both authentic
comparison screenshots were inspected. No vendor compiler warning
or error was observed.

Private QA source and receipt-specific runners in qa are not vendor
assets and require the exact retained manifest, original FBX and
broker admission. Actual imported customer rig, other poses,
GPU deformation, actual camera culling, HDRP and Player are not
certified. The candidate is not a replacement for rendering acceptance.
Commercial distribution and external upload remain unauthorized.

The same exact 0.1.1 vendor package also passed a real Unity 6000.6.8f1
editor inspection with URP 17.6.0 active and an original non-readable FBX.
An independent all-weight linear-blend oracle matched the contained pose
and the displaced weighted child: 26 of 64 vertices outside the unchanged
reported bounds. The genuine GUI warning was inspected. Original scene,
mesh, FBX and metadata remained unchanged, as did the click-boundary
pipeline configuration and vendor bytes. This establishes current CPU
pose inspection in that fixture, not actual GPU visibility or general
imported rig certification.
