#!/usr/bin/env python3
import json, sys
from pathlib import Path

EXPECTED_UNITY = '6000.7.0f1'
EXPECTED_MODULES = {
    'com.unity.modules.physics': '1.0.0',
    'com.unity.modules.ui': '1.0.0',
    'com.unity.modules.unitywebrequest': '1.0.0',
}

def fail(msg):
    print(f'UNITY_BUILD_INPUTS_FAIL {msg}', file=sys.stderr)
    raise SystemExit(1)

root = Path(sys.argv[1] if len(sys.argv) > 1 else Path(__file__).resolve().parents[1])
version_file = root / 'engine-unity' / 'ProjectSettings' / 'ProjectVersion.txt'
manifest_file = root / 'engine-unity' / 'Packages' / 'manifest.json'
prov_file = root / 'docs' / 'release_provenance_audit.json'
for p in (version_file, manifest_file, prov_file):
    if not p.is_file(): fail(f'missing={p.relative_to(root)}')

version_text = version_file.read_text(encoding='utf-8')
editor = next((line.split(':',1)[1].strip() for line in version_text.splitlines() if line.startswith('m_EditorVersion:')), None)
if editor != EXPECTED_UNITY:
    fail(f'unity_version_expected={EXPECTED_UNITY} actual={editor!r}')

manifest = json.loads(manifest_file.read_text(encoding='utf-8'))
mods = manifest.get('dependencies', {})
if mods != EXPECTED_MODULES:
    fail(f'unity_manifest_expected={EXPECTED_MODULES!r} actual={mods!r}')

prov = json.loads(prov_file.read_text(encoding='utf-8'))
if prov.get('embedded_payload_count') != 0:
    fail(f'embedded_payload_count_expected=0 actual={prov.get("embedded_payload_count")!r}')
required = {'Unity', 'Unreal Engine', 'Blender', 'CMake', 'Microsoft Visual Studio Build Tools'}
seen = {x.get('component') for x in prov.get('official_license_sources', [])}
missing = sorted(required - seen)
if missing:
    fail(f'provenance_license_sources_missing={missing!r}')

print(f'UNITY_BUILD_INPUTS_PASS unity={editor} modules={len(mods)} embedded_payloads=0 provenance_sources={len(seen)}')
