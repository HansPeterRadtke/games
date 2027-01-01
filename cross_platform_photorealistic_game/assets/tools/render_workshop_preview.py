#!/usr/bin/env python3
"""Deterministic CPU rasterized preview of the first-party workshop GLB.

This is NOT Unity/Unreal graphical acceptance or a photorealistic render.
"""
import argparse
import json
import math
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load_nodes(path):
    """Reject truncated or malformed GLB files before accessing geometry."""
    data = Path(path).read_bytes()
    if len(data) < 28:
        raise ValueError('Truncated glTF 2.0 binary')
    magic, version, declared_size = struct.unpack_from('<4sII', data)
    if magic != b'glTF' or version != 2 or declared_size != len(data):
        raise ValueError('Invalid glTF 2.0 header or declared size')
    length, kind = struct.unpack_from('<I4s', data, 12)
    if kind != b'JSON' or length % 4 or 20 + length + 8 > len(data):
        raise ValueError('Invalid glTF JSON chunk')
    binary_size, binary_kind = struct.unpack_from('<I4s', data, 20 + length)
    if binary_kind != b'BIN\x00' or 28 + length + binary_size != len(data):
        raise ValueError('Invalid glTF binary chunk')
    doc = json.loads(data[20:20 + length])
    nodes = doc.get('nodes')
    meshes = doc.get('meshes')
    scenes = doc.get('scenes')
    if (not isinstance(nodes, list) or len(nodes) != 45 or
            not isinstance(meshes, list) or len(meshes) != 4 or
            not isinstance(scenes, list) or not scenes or
            scenes[0].get('nodes') != list(range(len(nodes)))):
        raise ValueError('Unexpected workshop GLB scene layout')
    names = set()
    for node in nodes:
        if (not isinstance(node, dict) or
                not isinstance(node.get('mesh'), int) or
                not 0 <= node['mesh'] < len(meshes)):
            raise ValueError('Invalid workshop mesh reference')
        if (not isinstance(node.get('name'), str) or not node['name'] or
                node['name'] in names):
            raise ValueError('Invalid or duplicate workshop node name')
        names.add(node['name'])
        center, size = node.get('translation'), node.get('scale')
        if (not isinstance(center, list) or not isinstance(size, list) or
                len(center) != 3 or len(size) != 3 or
                any(not isinstance(v, (int, float)) or not math.isfinite(v)
                    for v in center + size) or any(v <= 0 for v in size)):
            raise ValueError('Invalid workshop node transform')
    return nodes


CAMERAS = {
    'southwest': (-10.0, 7.5, -12.0),
    'southeast': (15.0, 8.5, -12.0),
}


def project(point, width, height, camera=CAMERAS['southwest']):
    # Two independent views expose hidden workshop geometry and occlusion.
    x, y, z = point
    target = (2.5, .6, 0)
    forward = [target[i] - camera[i] for i in range(3)]
    fmag = math.sqrt(sum(v * v for v in forward))
    forward = [v / fmag for v in forward]
    right = (forward[2], 0, -forward[0])
    rmag = math.sqrt(sum(v * v for v in right))
    right = [v / rmag for v in right]
    up = [right[1] * forward[2] - right[2] * forward[1],
          right[2] * forward[0] - right[0] * forward[2],
          right[0] * forward[1] - right[1] * forward[0]]
    delta = [point[i] - camera[i] for i in range(3)]
    depth = sum(delta[i] * forward[i] for i in range(3))
    if depth <= .2:
        raise ValueError('Geometry behind preview camera')
    focal = min(width, height) * 1.1
    return (width / 2 + focal * sum(delta[i] * right[i] for i in range(3)) / depth,
            height / 2 - focal * sum(delta[i] * up[i] for i in range(3)) / depth, depth)


def render(nodes, width=800, height=540, camera=CAMERAS['southwest']):
    if width < 100 or height < 100 or width > 2048 or height > 2048:
        raise ValueError('Invalid preview dimensions')
    rgb = bytearray((24, 31, 42) * (width * height))
    zbuffer = [float('inf')] * (width * height)
    palette = {'FloorSlab_': (99, 108, 104), 'Workbench': (132, 93, 62),
               'WorkshopShelf_': (130, 93, 65), 'SafetyStripe': (238, 174, 35)}
    # Each box uses its actual GLB transform, not a second hand-authored layout.
    faces = [((0, 1, 2, 3), (0, 0, -1)), ((4, 5, 6, 7), (0, 0, 1)),
             ((0, 1, 5, 4), (0, -1, 0)), ((2, 3, 7, 6), (0, 1, 0)),
             ((0, 3, 7, 4), (-1, 0, 0)), ((1, 2, 6, 5), (1, 0, 0))]
    rendered = 0
    for node in nodes:
        center, size = node['translation'], node['scale']
        corners = [(center[0] + dx * size[0] / 2, center[1] + dy * size[1] / 2,
                    center[2] + dz * size[2] / 2)
                   for dz in (-1, 1) for dy in (-1, 1) for dx in (-1, 1)]
        vertices = [project(p, width, height, camera) for p in corners]
        color = next((value for prefix, value in palette.items() if node['name'].startswith(prefix)),
                     (74, 105, 123))
        for face, normal in faces:
            # Surface light response gives the primitive shapes legible volume.
            shade = max(.36, .72 + .23 * normal[1] + .10 * normal[0] - .14 * normal[2])
            shade_rgb = tuple(min(255, int(c * shade)) for c in color)
            for tri in ((face[0], face[1], face[2]), (face[0], face[2], face[3])):
                a, b, c = [vertices[i] for i in tri]
                xmin = max(0, int(min(a[0], b[0], c[0])))
                xmax = min(width - 1, int(max(a[0], b[0], c[0]) + 1))
                ymin = max(0, int(min(a[1], b[1], c[1])))
                ymax = min(height - 1, int(max(a[1], b[1], c[1]) + 1))
                den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
                if abs(den) < 1e-8:
                    continue
                for y in range(ymin, ymax + 1):
                    for x in range(xmin, xmax + 1):
                        p = x + .5
                        q = y + .5
                        wa = ((b[1] - c[1]) * (p - c[0]) + (c[0] - b[0]) * (q - c[1])) / den
                        wb = ((c[1] - a[1]) * (p - c[0]) + (a[0] - c[0]) * (q - c[1])) / den
                        wc = 1 - wa - wb
                        if min(wa, wb, wc) < -1e-6:
                            continue
                        inv_depth = wa / a[2] + wb / b[2] + wc / c[2]
                        if inv_depth <= 0:
                            continue
                        depth = 1 / inv_depth
                        idx = y * width + x
                        if depth < zbuffer[idx]:
                            zbuffer[idx] = depth
                            rgb[3 * idx:3 * idx + 3] = bytes(shade_rgb)
                            rendered += 1
    return bytes(rgb), rendered


def downsample_2x(rgb, width, height):
    """Box-filter a twice-resolution RGB frame without external dependencies."""
    if len(rgb) != 3 * (width * 2) * (height * 2):
        raise ValueError('Invalid supersampled RGB frame size')
    out = bytearray(width * height * 3)
    stride = width * 2 * 3
    for y in range(height):
        for x in range(width):
            base = (y * 2) * stride + x * 6
            dest = (y * width + x) * 3
            for channel in range(3):
                out[dest + channel] = (rgb[base + channel] + rgb[base + 3 + channel] +
                                       rgb[base + stride + channel] +
                                       rgb[base + stride + 3 + channel] + 2) // 4
    return bytes(out)


def chunk(tag, data):
    return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)


def png(rgb, width, height):
    rows = b''.join(b'\x00' + rgb[y * width * 3:(y + 1) * width * 3] for y in range(height))
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)) +
            chunk(b'IDAT', zlib.compress(rows, level=9)) + chunk(b'IEND', b''))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--glb', type=Path, default=ROOT / 'assets/export/workshop-blockout.glb')
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--camera', choices=tuple(CAMERAS), default='southwest')
    parser.add_argument('--supersample', type=int, choices=(1, 2), default=1,
                        help='Render at twice the resolution and downsample for smoother edges')
    args = parser.parse_args()
    nodes = load_nodes(args.glb)
    rgb, pixels = render(nodes, 800 * args.supersample, 540 * args.supersample, CAMERAS[args.camera])
    if args.supersample == 2:
        rgb = downsample_2x(rgb, 800, 540)
    if pixels < 2000:
        raise SystemExit('Workshop preview has insufficient visible geometry')
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_bytes(png(rgb, 800, 540))
    print(f'WORKSHOP_SOFTWARE_PREVIEW_PASS nodes={len(nodes)} colored_pixels={pixels} path={args.output}')
