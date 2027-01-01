import json
import hashlib
import struct
import sys
import tempfile
import zlib
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'scripts'))
from verify_unity_linux_evidence import PASS, inspect_png, verify


def chunk(kind, data):
    return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)


def png(path, colored=True):
    width, height = 320, 240
    pixels = bytearray()
    for y in range(height):
        pixels.append(0)
        for x in range(width):
            pixels.extend(((x + y) % 256, (x * 3) % 256, (y * 5) % 256) if colored else (0, 0, 0))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', width, height, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(bytes(pixels))) + chunk(b'IEND', b''))


def rejected(fn):
    try:
        fn()
    except (ValueError, FileNotFoundError):
        return
    raise AssertionError('Expected invalid screenshot/evidence to be rejected')

with tempfile.TemporaryDirectory(prefix='unity-linux-evidence-') as tmp:
    out = Path(tmp)
    screenshot = out / 'frame.png'
    png(screenshot)
    assert inspect_png(screenshot)[:2] == (320, 240)
    player = out / 'Workshop.x86_64'
    player.write_bytes(b'fake player for evidence parser unit test only')
    (out / 'unity-linux-build.log').write_text('fake editor build log\n')
    (out / 'unity-linux-player-exit.txt').write_text('PLAYER_EXIT_CODE=0\n')
    (out / 'unity-linux-player.log').write_text(PASS + str(screenshot) + '\n')
    repo = out / 'repo'
    (repo / 'engine-unity/Builds/Linux').mkdir(parents=True)
    (repo / 'scripts').mkdir()
    source = repo / 'scripts/test-source.py'
    source.write_text('original source\n')
    source_hash = hashlib.sha256(source.read_bytes()).hexdigest()
    digest = hashlib.sha256(('scripts/test-source.py ' + source_hash).encode()).hexdigest()
    fingerprint = repo / 'engine-unity/Builds/Linux/build-input-fingerprint.json'
    record = {'schema': 'cross-platform-build-input-fingerprint-v1', 'platform': 'Linux',
              'canonical_input_hash': digest, 'files': [
                  {'path': 'scripts/test-source.py', 'sha256': source_hash, 'bytes': source.stat().st_size}]}
    fingerprint.write_text(json.dumps(record))
    receipt = verify(repo, out, player, 'a' * 40)
    elsewhere = out / 'outside'
    elsewhere.mkdir()
    other_png = elsewhere / 'unrelated.png'
    png(other_png)
    (out / 'unity-linux-player.log').write_text(PASS + str(other_png) + '\n')
    rejected(lambda: verify(repo, out, player, 'a' * 40))
    (out / 'unity-linux-player.log').write_text(PASS + str(screenshot) + '\n')
    assert receipt['build_input_sha256'] == hashlib.sha256(fingerprint.read_bytes()).hexdigest()
    source.write_text('changed source\n')
    rejected(lambda: verify(repo, out, player, 'a' * 40))
    source.write_text('original source\n')
    record['platform'] = 'Windows'
    fingerprint.write_text(json.dumps(record))
    rejected(lambda: verify(repo, out, player, 'a' * 40))
    record['platform'] = 'Linux'
    fingerprint.write_text(json.dumps(record))
    assert receipt['screenshot_width'] == 320 and receipt['sampled_colors'] >= 5
    assert receipt['admission'].startswith('NOT VERIFIED HERE')
    (out / 'unity-linux-player.log').write_text('WORLD_SLICE_PLAYER_FAIL error\n' + PASS + str(screenshot) + '\n')
    rejected(lambda: verify(repo, out, player, 'a' * 40))
    (out / 'unity-linux-player.log').write_text(PASS + str(screenshot) + '\n')
    png(screenshot, colored=False)
    rejected(lambda: verify(repo, out, player, 'a' * 40))
    png(screenshot)
    bad = bytearray(screenshot.read_bytes()); bad[32] ^= 0x7f; screenshot.write_bytes(bad)
    rejected(lambda: inspect_png(screenshot))
    # Malformed dimensions and decompression bombs must fail before allocation.
    png(screenshot)
    oversized = bytearray(screenshot.read_bytes())
    oversized[16:20] = struct.pack('>I', 100000)
    oversized[29:33] = struct.pack('>I', zlib.crc32(oversized[12:29]) & 0xffffffff)
    screenshot.write_bytes(oversized)
    rejected(lambda: inspect_png(screenshot))
print('UNITY_LINUX_EVIDENCE_PARSER_PASS synthetic-only; no host acceptance')
