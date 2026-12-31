import hashlib
import sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'assets/tools'))
sys.path.insert(0, str(ROOT / 'scripts'))
from render_workshop_preview import load_nodes, render, png
from verify_unity_linux_evidence import inspect_png
nodes = load_nodes(ROOT / 'assets/export/workshop-blockout.glb')
assert len(nodes) == 45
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
print('WORKSHOP_SOFTWARE_PREVIEW_PASS nodes=45 pixels=800x540')
