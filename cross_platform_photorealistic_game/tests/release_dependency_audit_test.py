import json
import subprocess
import sys
import tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
SCRIPT=ROOT/'scripts/audit_release_dependencies.py'
with tempfile.TemporaryDirectory(prefix='gamecore-release-audit-') as tmp:
    root=Path(tmp)
    empty=root/'docs'
    empty.mkdir()
    out=root/'audit.json'
    subprocess.run([sys.executable,str(SCRIPT),str(root),'--json',str(out)],check=True,capture_output=True,text=True)
    result=json.loads(out.read_text())
    assert result['embedded_payloads']==[]
    assert 'no embedded payload was found' in result['conclusion']
    script=root/'scripts/render_portable_previews.sh'
    script.parent.mkdir(parents=True)
    script.write_text('rsvg-convert input.svg -o output.png\n')
    asset=root/'assets/export/first-party-preview.png'
    asset.parent.mkdir(parents=True)
    asset.write_bytes(b'PNG test fixture')
    subprocess.run([sys.executable,str(SCRIPT),str(root),'--json',str(out)],check=True,capture_output=True,text=True)
    result=json.loads(out.read_text())
    assert result['embedded_payloads']==['assets/export/first-party-preview.png']
    assert 'manual provenance review' in result['conclusion']
    assert 'does not establish third-party origin' in result['conclusion']
    assert any(item['source']=='scripts/render_portable_previews.sh' and 'rsvg-convert' in item['referenced_tools'] for item in result['declared_external_components'])
print('RELEASE_DEPENDENCY_AUDIT_PASS empty-and-embedded-payload-conclusions')
