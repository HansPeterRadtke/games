import hashlib
import sys
from pathlib import Path
from tempfile import TemporaryDirectory
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'assets/tools'))
sys.path.insert(0, str(ROOT / 'scripts'))
from render_workshop_preview import load_nodes, render, png, downsample_2x
from verify_unity_linux_evidence import inspect_png
nodes = load_nodes(ROOT / 'assets/export/workshop-blockout.glb')
assert len(nodes) == 45
# The renderer must reject corrupted GLB lengths, missing chunks and transforms.
with TemporaryDirectory(prefix='gamecore-corrupt-glb-') as tmp:
    original = (ROOT / 'assets/export/workshop-blockout.glb').read_bytes()
    for name, corrupted in (
        ('truncated', original[:-10]),
        ('bad-magic', b'FAIL' + original[4:]),
        ('bad-json-type', original[:16] + b'FAIL' + original[20:]),
    ):
        bad = Path(tmp) / (name + '.glb')
        bad.write_bytes(corrupted)
        try:
            load_nodes(bad)
        except ValueError:
            pass
        else:
            raise AssertionError('Accepted malformed GLB: ' + name)
rgb, colored = render(nodes)
assert colored > 2000
payload = png(rgb, 800, 540)
actual = (ROOT / 'docs/previews/workshop-preview.png').read_bytes()
assert payload == actual, 'Checked-in software preview differs from GLB render'
assert hashlib.sha256(actual).hexdigest() == hashlib.sha256(payload).hexdigest()
from tempfile import TemporaryDirectory
with TemporaryDirectory(prefix='gamecore-preview-') as tmp:
    path = Path(tmp) / 'preview.png'
    path.write_bytes(payload)
    width, height, colors = inspect_png(path)
    assert (width, height) == (800, 540)
    assert colors >= 5
high_rgb, high_colored = render(nodes, 1600, 1080)
assert high_colored > colored
smooth = downsample_2x(high_rgb, 800, 540)
assert len(smooth) == len(rgb)
assert smooth != rgb, 'Supersampling should smooth some geometry edges'
antialiased = png(smooth, 800, 540)
assert antialiased == (ROOT / 'docs/previews/workshop-preview-antialiased.png').read_bytes(), \
    'Committed antialiased preview must reproduce exactly from the GLB'
# Depth buffering must preserve visible geometry regardless of node ordering.
forward, _ = render(nodes, 320, 216)
backward, _ = render(list(reversed(nodes)), 320, 216)
assert forward == backward, 'Workshop occlusion depends on source node order'
assert downsample_2x(high_rgb, 800, 540) == smooth, 'Supersampling must be deterministic'
try:
    downsample_2x(b'broken', 800, 540)
except ValueError:
    pass
else:
    raise AssertionError('Malformed supersample input was accepted')
print('WORKSHOP_SOFTWARE_PREVIEW_PASS nodes=45 pixels=800x540 supersample=2')
