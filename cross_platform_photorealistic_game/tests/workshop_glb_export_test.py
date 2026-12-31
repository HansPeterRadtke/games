"""Independent GLB 2.0 structure, source integrity, and geometry checks."""
import hashlib
import json
import math
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'assets/tools'))
from export_workshop_glb import build_glb
from validate_manifests import validate


def parse_glb(payload):
    assert len(payload) >= 28
    magic, version, total = struct.unpack_from('<4sII', payload)
    assert magic == b'glTF' and version == 2 and total == len(payload)
    json_size, json_type = struct.unpack_from('<I4s', payload, 12)
    assert json_size % 4 == 0 and json_type == b'JSON'
    data = json.loads(payload[20:20 + json_size])
    offset = 20 + json_size
    binary_size, binary_type = struct.unpack_from('<I4s', payload, offset)
    assert binary_type == b'BIN\x00' and binary_size % 4 == 0
    binary = payload[offset + 8:offset + 8 + binary_size]
    assert len(binary) == binary_size and offset + 8 + binary_size == len(payload)
    return data, binary


asset = ROOT / 'assets/export/workshop-blockout.glb'
sidecar = ROOT / 'assets/export/workshop-blockout.manifest.json'
payload = asset.read_bytes()
assert not validate(sidecar), validate(sidecar)
manifest = json.loads(sidecar.read_text())
assert manifest['provenance']['content_hash_sha256'] == hashlib.sha256(payload).hexdigest()
assert manifest['license']['status'] == 'original'
assert manifest['collision']['mode'] == 'none'
assert manifest['coordinates'] == {'up': 'Y', 'forward': 'Z', 'handedness': 'right'}
gltf, binary = parse_glb(payload)
assert gltf['asset']['version'] == '2.0'
assert len(gltf['nodes']) == 45 and len(gltf['scenes'][0]['nodes']) == 45
assert len(gltf['meshes']) == 4 and len(gltf['materials']) == 4
assert gltf['buffers'][0]['byteLength'] == len(binary)
assert {m['name'] for m in gltf['materials']} == {'concrete', 'steel', 'wood', 'safety-paint'}
assert len({node['name'] for node in gltf['nodes']}) == 45
assert all(node['extras']['visualOnly'] for node in gltf['nodes'])
assert all(all(math.isfinite(x) for x in node['translation'] + node['scale']) and
           all(x > 0 for x in node['scale']) for node in gltf['nodes'])
assert all(0 <= node['mesh'] < len(gltf['meshes']) for node in gltf['nodes'])
assert gltf['accessors'][0]['count'] == 24 and gltf['accessors'][1]['count'] == 24
assert gltf['accessors'][2]['count'] == 24
assert gltf['accessors'][2]['type'] == 'VEC2'
assert gltf['accessors'][3]['count'] == 36
assert all(mesh['primitives'][0]['mode'] == 4 for mesh in gltf['meshes'])
assert all(mesh['primitives'][0]['attributes'] == {'POSITION': 0, 'NORMAL': 1, 'TEXCOORD_0': 2}
           for mesh in gltf['meshes'])
assert all(mesh['primitives'][0]['indices'] == 3 for mesh in gltf['meshes'])
for view in gltf['bufferViews']:
    assert view['byteOffset'] % 4 == 0
    assert view['byteOffset'] + view['byteLength'] <= len(binary)
assert manifest['geometry']['triangle_count'] == 45 * 12
assert manifest['geometry']['vertex_count'] == 4 * 24
assert manifest['uv_lightmap'] == {'uv_sets': 1, 'lightmap_uv_set': None}
nodes = {node['name']: node for node in gltf['nodes']}
assert nodes['WorkbenchTop']['translation'] == [3.5, .96, 0]
assert nodes['WorkbenchTop']['scale'] == [1.38, .11, 1.2]
assert nodes['SafetyStripe']['translation'] == [4.53, .10, 0]
assert nodes['SafetyStripe']['scale'] == [.07, .18, 3.8]
# A second independently generated payload from the parsed nodes must match
# the checked-in artifact byte-for-byte; the manifest is not the only check.
boxes = [(node['name'], node['translation'], node['scale']) for node in gltf['nodes']]
reproduced, _ = build_glb(boxes)
assert reproduced == payload
# Cube indices must be outward-facing in right-handed Y-up glTF space.
views = gltf['bufferViews']
positions = [struct.unpack_from('<3f', binary, views[0]['byteOffset'] + i * 12)
             for i in range(24)]
normals = [struct.unpack_from('<3f', binary, views[1]['byteOffset'] + i * 12)
           for i in range(24)]
uvs = [struct.unpack_from('<2f', binary, views[2]['byteOffset'] + i * 8)
       for i in range(24)]
assert all(0 <= uv[0] <= 1 and 0 <= uv[1] <= 1 for uv in uvs)
assert len(set(uvs)) == 4
indices = struct.unpack_from('<36H', binary, views[3]['byteOffset'])
for i in range(0, 36, 3):
    a, b, c = [positions[indices[i + j]] for j in range(3)]
    u = [b[k] - a[k] for k in range(3)]
    v = [c[k] - a[k] for k in range(3)]
    cross = (u[1] * v[2] - u[2] * v[1],
             u[2] * v[0] - u[0] * v[2],
             u[0] * v[1] - u[1] * v[0])
    normal = normals[indices[i]]
    assert sum(cross[k] * normal[k] for k in range(3)) > 0
print('WORKSHOP_GLB_EXPORT_CONTRACT_PASS nodes=45 materials=4 triangles=540')
