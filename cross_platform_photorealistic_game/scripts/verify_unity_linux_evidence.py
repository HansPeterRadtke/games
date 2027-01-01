#!/usr/bin/env python3
"""Linux player evidence validation; NOT broker admission or PID ownership proof."""
import argparse
import hashlib
import json
import re
import struct
import zlib
from pathlib import Path

PASS = 'WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1 screenshot='
FAIL = 'WORLD_SLICE_PLAYER_FAIL'


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def inspect_png(path):
    if Path(path).stat().st_size > 64 * 1024 * 1024:
        raise ValueError('Screenshot exceeds maximum input size')
    data = Path(path).read_bytes()
    if not data.startswith(b'\x89PNG\r\n\x1a\n'):
        raise ValueError('Not a PNG screenshot')
    offset = 8
    chunks = []
    width = height = None
    compressed = bytearray()
    while offset < len(data):
        if offset + 12 > len(data):
            raise ValueError('Truncated PNG chunk')
        length = struct.unpack_from('>I', data, offset)[0]
        tag = data[offset + 4:offset + 8]
        end = offset + 12 + length
        if end > len(data):
            raise ValueError('Truncated PNG data')
        payload = data[offset + 8:offset + 8 + length]
        expected = struct.unpack_from('>I', data, offset + 8 + length)[0]
        if zlib.crc32(tag + payload) & 0xffffffff != expected:
            raise ValueError('PNG checksum mismatch')
        chunks.append(tag)
        if tag == b'IHDR':
            if width is not None or length != 13:
                raise ValueError('Invalid PNG header')
            width, height, depth, color, compression, filtering, interlace = struct.unpack('>IIBBBBB', payload)
            if width < 320 or height < 240 or width > 4096 or height > 4096 or depth != 8 or color not in (2, 6) or compression or filtering or interlace:
                raise ValueError('Unsupported or too-small PNG screenshot')
        if tag == b'IDAT':
            compressed.extend(payload)
        if tag == b'IEND':
            if end != len(data):
                raise ValueError('Unexpected trailing PNG data')
            break
        offset = end
    if not chunks or chunks[-1] != b'IEND' or not compressed or width is None:
        raise ValueError('Incomplete PNG screenshot')
    channels = 3 if color == 2 else 4
    stride = width * channels
    expected_size = (stride + 1) * height
    decoder = zlib.decompressobj()
    raw = decoder.decompress(bytes(compressed), expected_size + 1)
    if not decoder.eof or decoder.unused_data or decoder.unconsumed_tail:
        raise ValueError('Invalid or oversized PNG compressed stream')
    if len(raw) != expected_size:
        raise ValueError('Invalid PNG pixel payload')
    prev = bytearray(stride)
    samples = set()
    for y in range(height):
        row = bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        filter_kind = raw[y * (stride + 1)]
        if filter_kind > 4:
            raise ValueError('Unsupported PNG row filter')
        for i in range(stride):
            a = row[i - channels] if i >= channels else 0
            b = prev[i]
            c = prev[i - channels] if i >= channels else 0
            if filter_kind == 1:
                pred = a
            elif filter_kind == 2:
                pred = b
            elif filter_kind == 3:
                pred = (a + b) // 2
            elif filter_kind == 4:
                p = a + b - c
                da, db, dc = abs(p - a), abs(p - b), abs(p - c)
                pred = a if da <= db and da <= dc else b if db <= dc else c
            else:
                pred = 0
            row[i] = (row[i] + pred) & 255
        if y % max(1, height // 12) == 0:
            for x in range(width // 12, width, max(1, width // 12)):
                samples.add(bytes(row[x * channels:x * channels + 3]))
        prev = row
    if len(samples) < 5:
        raise ValueError('Blank or uniform screenshot')
    return width, height, len(samples)


def verify(repo, output, player, source):
    output = Path(output).resolve()
    player = Path(player).resolve()
    log = output / 'unity-linux-player.log'
    build = output / 'unity-linux-build.log'
    exit_file = output / 'unity-linux-player-exit.txt'
    if exit_file.read_text().strip() != 'PLAYER_EXIT_CODE=0':
        raise ValueError('Player did not exit successfully')
    lines = log.read_text(errors='replace').splitlines()
    if any(FAIL in line for line in lines):
        raise ValueError('Unity player logged a failure marker')
    passing = [line for line in lines if PASS in line]
    if len(passing) != 1:
        raise ValueError('Expected exactly one Unity PASS marker')
    screenshot = Path(passing[0].split(PASS, 1)[1].strip())
    if not screenshot.is_absolute() or not screenshot.is_file():
        raise ValueError('Missing absolute screenshot path')
    # The screenshot must belong to this particular managed job's output.
    # An unrelated prior PNG with plausible pixels is not runtime evidence.
    if screenshot.resolve().parent != output:
        raise ValueError('Screenshot is outside managed output directory')
    width, height, colors = inspect_png(screenshot)
    if not re.fullmatch('[a-f0-9]{40}', source):
        raise ValueError('Invalid Git source revision')
    root = Path(repo).resolve()
    fingerprint = root / 'engine-unity/Builds/Linux/build-input-fingerprint.json'
    try:
        record = json.loads(fingerprint.read_text())
    except (OSError, ValueError) as exc:
        raise ValueError('Missing or invalid Linux build-input fingerprint') from exc
    if record.get('schema') != 'cross-platform-build-input-fingerprint-v1' or record.get('platform') != 'Linux':
        raise ValueError('Fingerprint is not for the Linux build')
    files = record.get('files')
    if not isinstance(files, list) or not files:
        raise ValueError('Fingerprint missing source entries')
    import hashlib
    entries = []
    for item in files:
        rel = item.get('path', '')
        if not isinstance(rel, str) or not rel or Path(rel).is_absolute() or '..' in Path(rel).parts:
            raise ValueError('Invalid fingerprint source path')
        file_path = root / rel
        if not file_path.is_file() or file_path.stat().st_size != item.get('bytes') or sha(file_path) != item.get('sha256'):
            raise ValueError('Fingerprint source differs from current checkout')
        entries.append(rel + ' ' + item['sha256'])
    if hashlib.sha256('\n'.join(entries).encode()).hexdigest() != record.get('canonical_input_hash'):
        raise ValueError('Fingerprint source digest mismatch')
    receipt = {'schema': 'unity-linux-player-evidence-v1', 'source_revision': source,
               'build_input_sha256': sha(fingerprint), 'build_input_digest': record['canonical_input_hash'],
               'player_sha256': sha(player), 'player_log_sha256': sha(log),
               'editor_log_sha256': sha(build), 'screenshot_sha256': sha(screenshot),
               'screenshot_width': width, 'screenshot_height': height,
               'sampled_colors': colors, 'pass_marker': passing[0],
               'exit_code': 0, 'admission': 'NOT VERIFIED HERE: broker controller must attach exact lease/PID/cgroup'}
    path = output / 'unity-linux-player-evidence.json'
    path.write_text(json.dumps(receipt, sort_keys=True, indent=2) + '\n')
    print('UNITY_LINUX_PLAYER_EVIDENCE_PASS ' + str(path))
    return receipt


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--repo', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--player', required=True, type=Path)
    parser.add_argument('--source', required=True)
    args = parser.parse_args()
    verify(args.repo, args.output, args.player, args.source)
