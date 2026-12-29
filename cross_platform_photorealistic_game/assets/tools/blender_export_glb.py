"""Run with Blender's bundled Python: blender --background source.blend --python this_script.py -- output.glb"""
import bpy
import hashlib
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

args = sys.argv[sys.argv.index("--") + 1:]
if len(args) != 1:
    raise SystemExit("usage: blender --background source.blend --python blender_export_glb.py -- output.glb")
output = Path(args[0]).resolve()
output.parent.mkdir(parents=True, exist_ok=True)
bpy.context.scene.unit_settings.system = "METRIC"
bpy.context.scene.unit_settings.scale_length = 1.0
depsgraph = bpy.context.evaluated_depsgraph_get()
vertices = 0
triangles = 0
for obj in bpy.context.scene.objects:
    if obj.type != "MESH" or obj.hide_render:
        continue
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    mesh.calc_loop_triangles()
    vertices += len(mesh.vertices)
    triangles += len(mesh.loop_triangles)
    evaluated.to_mesh_clear()
bpy.ops.export_scene.gltf(filepath=str(output), export_format="GLB", export_apply=True)
digest = hashlib.sha256(output.read_bytes()).hexdigest()
manifest = {
    "asset_id": output.stem,
    "source": str(Path(bpy.data.filepath).resolve()),
    "license": {"name": "unknown", "status": "unknown"},
    "units": "meters",
    "coordinates": {"up": "Y", "forward": "Z", "handedness": "right"},
    "geometry": {"format": "GLB", "vertex_count": vertices, "triangle_count": triangles},
    "materials": [{"name": m.name, "workflow": "metallic-roughness", "texture_color_space": "sRGB"} for m in bpy.data.materials],
    "collision": {"mode": "none"},
    "skeleton": None,
    "animation": [],
    "lods": [{"level": 0, "triangle_count": triangles, "switch_distance_m": 0, "hysteresis_m": 0.5}],
    "uv_lightmap": {"uv_sets": max([len(o.data.uv_layers) for o in bpy.data.objects if o.type == "MESH"] or [0]), "lightmap_uv_set": None},
    "texture_formats": [],
    "provenance": {
        "creator": "Blender export pipeline",
        "created_utc": datetime.now(timezone.utc).isoformat(),
        "original_uri": str(Path(bpy.data.filepath).resolve()),
        "content_hash_sha256": digest
    }
}
output.with_suffix(".manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
print("EXPORTED", output, digest)
