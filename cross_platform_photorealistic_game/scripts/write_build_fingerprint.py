#!/usr/bin/env python3
import argparse, hashlib, json, os, sys
from pathlib import Path

COMMON_FILES = [
    'engine-unity/ProjectSettings/ProjectVersion.txt',
    'engine-unity/Packages/manifest.json',
    'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs',
    'engine-unity/Assets/Editor/SharedCoreBuild.cs',
    'core/game_core.cpp',
    'core/game_core.hpp',
    'core/game_core_c.h',
    'adapters/unity/native/game_core_c.cpp',
    'scripts/validate_unity_build_inputs.py',
    'docs/release_provenance_audit.json',
]

def sha256(p):
    h=hashlib.sha256()
    with p.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024), b''): h.update(b)
    return h.hexdigest()

parser=argparse.ArgumentParser()
parser.add_argument('root', nargs='?', default=str(Path(__file__).resolve().parents[1]))
parser.add_argument('--platform', choices=('Windows','Linux'), default='Windows')
args=parser.parse_args()
root=Path(args.root).resolve()
PLATFORM_FILES = {
    'Windows': ['scripts/build_unity_native.ps1', 'scripts/run_unity_world_slice_on_host.ps1',
                'scripts/verify_unity_player_windows.ps1', 'scripts/collect_unity_world_slice_evidence.ps1'],
    'Linux': ['scripts/run_unity_world_slice_linux_managed.sh', 'scripts/verify_unity_linux_evidence.py',
              'scripts/inspect_linux_engine_prerequisites.py'],
}
FILES = COMMON_FILES + PLATFORM_FILES[args.platform]
missing=[]
entries=[]
for rel in FILES:
    p=root/rel
    if not p.is_file(): missing.append(rel); continue
    entries.append({'path':rel,'sha256':sha256(p),'bytes':p.stat().st_size})
if missing:
    print('BUILD_FINGERPRINT_FAIL missing='+','.join(missing), file=sys.stderr); raise SystemExit(1)
out=root/'engine-unity'/'Builds'/args.platform/'build-input-fingerprint.json'
out.parent.mkdir(parents=True, exist_ok=True)
combined=hashlib.sha256('\n'.join(f"{e['path']} {e['sha256']}" for e in entries).encode()).hexdigest()
payload={'schema':'cross-platform-build-input-fingerprint-v1','platform':args.platform,
         'canonical_input_hash':combined,'files':entries}
out.write_text(json.dumps(payload,indent=2,sort_keys=True)+'\n',encoding='utf-8')
print(f'BUILD_FINGERPRINT_PASS files={len(entries)} canonical_input_hash={combined} output={out}')
