#!/usr/bin/env python3
"""Export original shared-core workshop geometry to a small, valid glTF 2.0 GLB.

No third-party asset downloads, 3D libraries, or engine-specific source meshes.
The neutral C++ table is queried through its compiled read-only layout dump.
"""
import argparse
import hashlib
import json
import math
import struct
import subprocess
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load_layout(executable):
    result = subprocess.run([str(Path(executable).resolve())], check=True,
                            capture_output=True, text=True, timeout=15)
    boxes = []
    seen = set()
    for line in result.stdout.splitlines():
        fields = line.split('\t')
        if len(fields) != 7:
            raise ValueError('Malformed shared layout row')
        name, *numbers = fields
        values = [float(v) for v in numbers]
        if not name or name in seen or not all(math.isfinite(v) for v in values):
            raise ValueError('Invalid or duplicate shared layout box')
        if not all(v > 0 for v in values[3:]):
            raise ValueError('Shared layout contains nonpositive dimensions')
        seen.add(name)
        boxes.append((name, values[:3], values[3:]))
    if len(boxes) != 45:
        raise ValueError('Unexpected shared workshop presentation count')
    return boxes


def material_for(name):
    if name.startswith('FloorSlab_'):
        return ('concrete', (0.34, 0.36, 0.33, 1), 0.0, 0.95)
    if name == 'SafetyStripe':
        return ('safety-paint', (0.83, 0.55, 0.08, 1), 0.0, 0.8)
    if name.startswith(('Workbench', 'WorkshopShelf_')):
        return ('wood', (0.3, 0.23, 0.17, 1), 0.0, 0.8)
    return ('steel', (0.18, 0.22, 0.25, 1), 0.7, 0.52)


def cube_geometry():
    # Flat-shaded outward-facing triangles; unit cube is scaled by glTF nodes.
    faces = (
        ((1, 0, 0), ((.5, -.5, -.5), (.5, .5, -.5), (.5, .5, .5), (.5, -.5, .5))),
        ((-1, 0, 0), ((-.5, -.5, .5), (-.5, .5, .5), (-.5, .5, -.5), (-.5, -.5, -.5))),
        ((0, 1, 0), ((-.5, .5, -.5), (-.5, .5, .5), (.5, .5, .5), (.5, .5, -.5))),
        ((0, -1, 0), ((-.5, -.5, .5), (-.5, -.5, -.5), (.5, -.5, -.5), (.5, -.5, .5))),
        ((0, 0, 1), ((.5, -.5, .5), (.5, .5, .5), (-.5, .5, .5), (-.5, -.5, .5))),
        ((0, 0, -1), ((-.5, -.5, -.5), (-.5, .5, -.5), (.5, .5, -.5), (.5, -.5, -.5))),
    )
    positions, normals, texcoords, indices = [], [], [], []
    for normal, corners in faces:
        base = len(positions)
        positions.extend(corners)
        normals.extend((normal,) * 4)
        # One UV island per planar face, so later first-party textures can be
        # added without changing mesh topology or shared-core dimensions.
        texcoords.extend(((0., 0.), (1., 0.), (1., 1.), (0., 1.)))
        indices.extend((base, base + 1, base + 2, base, base + 2, base + 3))
    return positions, normals, texcoords, indices


def build_glb(boxes):
    positions, normals, texcoords, indices = cube_geometry()
    binary = bytearray()
    views = []

    def append_view(data, target):
        while len(binary) % 4:
            binary.append(0)
        offset = len(binary)
        binary.extend(data)
        views.append({'buffer': 0, 'byteOffset': offset, 'byteLength': len(data), 'target': target})
        return len(views) - 1

    position_view = append_view(b''.join(struct.pack('<3f', *p) for p in positions), 34962)
    normal_view = append_view(b''.join(struct.pack('<3f', *n) for n in normals), 34962)
    texcoord_view = append_view(b''.join(struct.pack('<2f', *uv) for uv in texcoords), 34962)
    index_view = append_view(struct.pack('<' + 'H' * len(indices), *indices), 34963)
    accessors = [
        {'bufferView': position_view, 'componentType': 5126, 'count': len(positions),
         'type': 'VEC3', 'min': [-.5, -.5, -.5], 'max': [.5, .5, .5]},
        {'bufferView': normal_view, 'componentType': 5126, 'count': len(normals), 'type': 'VEC3'},
        {'bufferView': texcoord_view, 'componentType': 5126, 'count': len(texcoords), 'type': 'VEC2',
         'min': [0, 0], 'max': [1, 1]},
        {'bufferView': index_view, 'componentType': 5123, 'count': len(indices), 'type': 'SCALAR'},
    ]
    materials, material_ids, meshes, nodes = [], {}, [], []
    for name, center, size in boxes:
        label, color, metallic, roughness = material_for(name)
        if label not in material_ids:
            material_ids[label] = len(materials)
            materials.append({'name': label, 'pbrMetallicRoughness': {
                'baseColorFactor': color, 'metallicFactor': metallic, 'roughnessFactor': roughness},
                'doubleSided': False})
            meshes.append({'name': 'cube-' + label, 'primitives': [{
                'attributes': {'POSITION': 0, 'NORMAL': 1, 'TEXCOORD_0': 2}, 'indices': 3,
                'material': material_ids[label], 'mode': 4}]})
        nodes.append({'name': name, 'mesh': material_ids[label], 'translation': center,
                      'scale': size, 'extras': {'visualOnly': True, 'source': 'gamecore::workshop_presentation_boxes'}})
    gltf = {
        'asset': {'version': '2.0', 'generator': 'Cross-platform shared-core first-party blockout exporter'},
        'scene': 0, 'scenes': [{'name': 'WorkshopVisualBlockout', 'nodes': list(range(len(nodes)))}],
        'nodes': nodes, 'meshes': meshes, 'materials': materials,
        'accessors': accessors, 'bufferViews': views, 'buffers': [{'byteLength': len(binary)}],
    }
    json_bytes = json.dumps(gltf, sort_keys=True, separators=(',', ':'), ensure_ascii=True).encode('utf-8')
    json_bytes += b' ' * ((-len(json_bytes)) % 4)
    binary.extend(b'\x00' * ((-len(binary)) % 4))
    total = 12 + 8 + len(json_bytes) + 8 + len(binary)
    glb = (struct.pack('<4sII', b'glTF', 2, total) +
           struct.pack('<I4s', len(json_bytes), b'JSON') + json_bytes +
           struct.pack('<I4s', len(binary), b'BIN\x00') + binary)
    return glb, gltf


def export(executable, destination):
    destination = Path(destination).resolve()
    if destination.suffix.lower() != '.glb':
        raise ValueError('Output must have .glb extension')
    boxes = load_layout(executable)
    payload, gltf = build_glb(boxes)
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(payload)
    digest = hashlib.sha256(payload).hexdigest()
    source_digest = hashlib.sha256(b''.join((ROOT / path).read_bytes() for path in
                                   ('core/game_core.hpp', 'core/game_core.cpp'))).hexdigest()
    bounds = []
    for axis in range(3):
        bounds.append(max(center[axis] + size[axis] / 2 for _, center, size in boxes) -
                      min(center[axis] - size[axis] / 2 for _, center, size in boxes))
    manifest = {
        'asset_id': 'original.shared-core.workshop-visual-blockout-v1',
        'source': 'core/game_core.cpp workshop_presentation_boxes via presentation_layout_dump',
        'license': {'name': 'Original procedural source', 'status': 'original',
                    'attribution': 'Generated entirely from this game project shared core'},
        'units': 'meters', 'coordinates': {'up': 'Y', 'forward': 'Z', 'handedness': 'right'},
        'geometry': {'format': 'GLB', 'vertex_count': 24 * len(gltf['meshes']),
                     'triangle_count': 12 * len(boxes), 'bounds_m': bounds},
        'materials': [{'name': m['name'], 'workflow': 'metallic-roughness'} for m in gltf['materials']],
        'collision': {'mode': 'none', 'source': 'visual-only; core/game_core.cpp owns physics'},
        'uv_lightmap': {'uv_sets': 1, 'lightmap_uv_set': None},
        'lods': [{'level': 0, 'triangle_count': 12 * len(boxes), 'switch_distance_m': 0,
                  'hysteresis_m': 0}],
        'provenance': {'creator': 'Cross-platform photorealistic game project',
                       'created_utc': datetime.now(timezone.utc).isoformat(),
                       'content_hash_sha256': digest, 'source_identity_sha256': source_digest},
    }
    sidecar = destination.with_suffix('.manifest.json')
    sidecar.write_text(json.dumps(manifest, indent=2, sort_keys=True) + '\n', encoding='utf-8')
    print(f'WORKSHOP_GLB_EXPORTED {destination} nodes={len(boxes)} meshes={len(gltf["meshes"])} '
          f'bytes={len(payload)} sha256={digest}')
    return destination, sidecar


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--layout-dump', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    export(args.layout_dump, args.output)
