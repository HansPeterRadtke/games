# Camera Frame Lab — private evaluation 0.1.2

Open **Tools > HPR > Camera Frame Lab**. The two teaching cases show how
a fixed camera's vertical lens can fit landscape and portrait views
differently. Set a normalized edge margin and a custom width/height
ratio. The tool compares the current lens with a proposed lens that
never deliberately narrows it. The diagrams show the projected static
mesh bounds, not a rendered camera image.

## Work with a scratch scene

1. In Edit Mode, select a plain enabled root Camera with unit scale in
   the active ordinary scene using the window's camera field.
2. Select one to sixty-four distinct active GameObjects with enabled
   MeshRenderer and MeshFilter components and a shared mesh. Select
   the actual mesh objects, not a hierarchy root. Camera culling-mask
   exclusions, prefab contexts and hidden/non-editable hierarchies are refused.
3. Choose Capture selected static meshes. Eight corners of each local
   mesh bounds box are projected using its native local-to-world matrix
   into positive camera depth. No scene objects or assets are edited.
4. Compare the current, 16:9 landscape, 9:16 portrait and custom cases.
   Inner margin is 0–0.4 on each edge. If any corner crosses near/far
   depth or the required lens exceeds its supported range, no edit
   is offered. A change to the camera or source bounds requires recapture.
5. Apply wider lens (Undoable), then confirm, only when the exact
   captured mesh selection and camera remain current. The tool modifies
   only orthographicSize or fieldOfView, never camera pose, clipping,
   target objects, viewport or aspect. Post-apply native state and
   computed margin are checked; on failure the change is rolled back.
   The scene is never saved automatically. Use Unity Undo to restore.
6. Copy the comparison JSON explicitly for your own notes.

This is an editor-only geometric model for plain root cameras and
ordinary configured Universal Render Pipeline (URP) Base cameras.
The URP path requires the active URP asset, an enabled additional camera
data component exposing the documented public properties, an empty
camera stack, no screen coordinate override, and no temporal
antialiasing. It does not install URP or change its settings. Changes
to the captured URP component or pipeline state invalidate capture.
Physical, custom projection/view, stereo, target texture, partial
viewport, Overlay/stacked URP cameras, other scripts/components and
unsupported URP APIs are refused. Skinned, procedural-deformed and animated
geometry, occlusion, layer changes after capture, pixel visibility and
actual device/runtime layout are not certified. Local mesh bounds are
only as trustworthy as the mesh's supplied bounds. The math supports
positive depth, near > 0, far <= 1,000,000, corner magnitude <= 1,000,000,
aspect 0.1–10, vertical FOV 1–179 degrees, ortho half-height 0.001–100,000.
The tool models a single mono standard centered projection. Check actual
Game View and target devices separately.

Private evaluation only; no commercial distribution or retail approval.
Actual native/editor/platform qualification is recorded separately.

## Practice with the included saved scene

Open Examples/FramingPractice.unity in a disposable project or after
saving your own work. The sample contains a plain root camera and two
colored static cube subjects. Set the Game View to 16:9. In Camera
Frame Lab choose Frame practice camera, select both Practice subject
objects in the Hierarchy and capture. At a vertical field of view of
40 degrees, landscape fits the five percent margin but portrait does
not. The wider proposal keeps both subject boxes inside all four
modeled frames; confirm Apply, then compare the lens in the Inspector
and use Undo. To practice an active URP camera, use an ordinary Base
camera with its standard additional data, an empty stack, and the same
fixed pose; recapture after any camera or pipeline change. The tool
does not convert scenes, add components, change renderers or save
your scene. The sample's unlit shader is a teaching material, not a
general-purpose shader product. Real device/runtime image composition
and advanced pipeline camera features remain outside this tool.
