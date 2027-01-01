#!/usr/bin/env python3
"""Audit the checked game tree for embedded assets and declared external build dependencies.

This is a deterministic source audit. It does not assert that external tool licenses are
compliant; it records what the source tree actually declares and what still needs host-level
verification before commercial distribution.
"""
from __future__ import annotations
import argparse, json, re
from pathlib import Path

EMBEDDED_SUFFIXES = {'.blend','.glb','.gltf','.fbx','.obj','.usd','.usdz','.png','.jpg','.jpeg','.tif','.tiff','.exr','.hdr','.uasset','.wav','.mp3','.ogg','.onnx','.pt','.safetensors','.dll','.so','.dylib'}


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument('root', type=Path)
    ap.add_argument('--json', type=Path)
    args = ap.parse_args()
    root = args.root.resolve()
    evidence = []
    embedded = []

    unity_manifest = root / 'engine-unity/Packages/manifest.json'
    if unity_manifest.exists():
        data = json.loads(unity_manifest.read_text(encoding='utf-8'))
        evidence.append({
            'component': 'Unity packages',
            'source': str(unity_manifest.relative_to(root)),
            'declared_dependencies': data.get('dependencies', {}),
            'packages_lock_present': (root/'engine-unity/Packages/packages-lock.json').exists(),
            'license_clearance': 'manual host/version verification required'
        })

    unreal_plugin = root / 'adapters/unreal/GameCoreBridge/GameCoreBridge.uplugin'
    if unreal_plugin.exists():
        data = json.loads(unreal_plugin.read_text(encoding='utf-8'))
        build_cs = root / 'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/GameCoreBridge.Build.cs'
        build_text = build_cs.read_text(encoding='utf-8') if build_cs.exists() else ''
        deps = re.findall(r'PublicDependencyModuleNames\.AddRange\(new\[\] \{([^}]*)\}\)', build_text, re.S)
        modules = []
        if deps:
            modules = re.findall(r'"([^"]+)"', deps[0])
        evidence.append({
            'component': 'Unreal plugin',
            'source': str(unreal_plugin.relative_to(root)),
            'can_contain_content': data.get('CanContainContent'),
            'declared_engine_modules': modules,
            'license_clearance': 'manual installed-engine/version verification required'
        })

    for name in ('scripts/build_unity_native.ps1','scripts/build_windows_unity.ps1','assets/tools/blender_export_glb.py','scripts/render_portable_previews.sh'):
        p = root/name
        if p.exists():
            text = p.read_text(encoding='utf-8', errors='replace')
            tools = []
            for token in ('Visual Studio','vswhere.exe','Unity.exe','Blender','bpy','CMake','cl.exe','rsvg-convert'):
                if token.lower() in text.lower():
                    tools.append(token)
            evidence.append({'component':'build/tool script','source':name,'referenced_tools':tools})

    for p in root.rglob('*'):
        if p.is_file() and p.suffix.lower() in EMBEDDED_SUFFIXES:
            embedded.append(str(p.relative_to(root)))

    conclusion = (
        'embedded payloads were found; each listed file requires manual provenance review; '
        'this source scan does not establish third-party origin or commercial clearance'
        if embedded else
        'no embedded payload was found in the checked tree; this does not prove historical tool/provider usage or installed-license compliance'
    )
    result = {
        'schema_version': 1,
        'source_root': '.',
        'embedded_payloads': sorted(embedded),
        'embedded_payload_policy': 'manual provenance required for every listed payload before commercial distribution',
        'declared_external_components': evidence,
        'conclusion': conclusion,
    }
    out = args.json or (root/'docs/release_dependency_audit.json')
    out.write_text(json.dumps(result, indent=2, sort_keys=True) + '\n', encoding='utf-8')
    print(json.dumps(result, indent=2))
    return 0

if __name__ == '__main__':
    raise SystemExit(main())
