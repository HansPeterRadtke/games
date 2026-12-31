# Engine-neutral asset pipeline

Keep authored source models, materials, textures and licenses in source/ and reproducible exchange exports in export/. Use glTF 2.0 for mesh/material exchange when supported; preserve meters, canonical Y-up/Z-forward/right-handed orientation, object identity, author/source, license and texture color space in a sidecar manifest. FBX may be used for animation interchange when necessary, but it is not the authoritative source. Do not copy unknown third-party commercial assets into this repository.

The first proof uses simple geometric placeholders. Do not conflate an engine rendering with validation of physical dimensions, mesh contact or source identity.

The repository also includes `export/workshop-blockout.glb` and its adjacent
`workshop-blockout.manifest.json`. This is a real, small, first-party glTF 2.0
binary asset, generated from the same forty-five neutral-space visual boxes
used by both engine adapters. It is an **untextured, non-photorealistic**
blockout with four simple metallic-roughness materials and no collision or
animation. It is not a playable game or proof of engine rendering. Importers
can inspect the open workshop frame, slabs, shelves and supported workbench.

To regenerate after changing the shared layout, build the portable CMake
`presentation_layout_dump` target and run:

```
python3 assets/tools/export_workshop_glb.py \
  --layout-dump /absolute/build/path/presentation_layout_dump \
  --output assets/export/workshop-blockout.glb
```

The exporter writes the GLB and adjacent byte-hash/provenance manifest.
`tests/workshop_glb_export_test.py` independently checks glTF structure,
materials, indices, geometry, byte-level regeneration and outward-facing
triangle winding. The CMake `workshop_glb_native_roundtrip` test additionally
rebuilds the GLB from the current compiled C++ layout and compares its bytes
and source digest against the checked-in artifact. A valid local manifest
is not independent legal clearance or a real engine import test.

Each shared cube face now has a complete `TEXCOORD_0` UV island. The GLB is
still untextured, but a future independently authored first-party material can
be applied without changing mesh topology. The checked-in payload and manifest
are regenerated together, with byte-level native source round-trip validation.
No external texture, paid asset or model has been imported.

A deterministic CPU-rendered preview is stored at `docs/previews/workshop-preview.png`.
It is generated directly from the first-party GLB by
`tools/render_workshop_preview.py`, with a fixed perspective camera, simple
surface shading and no third-party renderer or textures. This is a genuine
image of the portable model, not a Unity or Unreal screenshot, photorealistic
render or proof of host-native gameplay. Its pixel bytes are regenerated and
checked by `tests/workshop_software_preview_test.py`.
