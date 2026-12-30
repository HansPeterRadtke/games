#!/usr/bin/env python3
"""Conservative local asset release gate, not a legal rights determination."""
import argparse
import json
from pathlib import Path
from validate_manifests import validate

ASSET_SUFFIXES = {'.blend', '.glb', '.gltf', '.fbx', '.obj', '.usd', '.usdz',
                  '.png', '.jpg', '.jpeg', '.tif', '.tiff', '.exr', '.hdr',
                  '.uasset', '.wav', '.mp3', '.ogg', '.onnx', '.pt', '.safetensors'}


def check(root):
    root = Path(root)
    errors = []
    manifests = sorted(root.rglob('*.manifest.json'))
    for path in manifests:
        errors.extend(f'{path}: {error}' for error in validate(path))
        try:
            record = json.loads(path.read_text(encoding='utf-8'))
        except (ValueError, OSError):
            continue
        license_info = record.get('license')
        if not isinstance(license_info, dict) or license_info.get('status') != 'original':
            errors.append(f'{path}: release requires verified first-party origin; third-party/unknown status is not cleared')
        if not isinstance(record.get('provenance'), dict) or not record['provenance'].get('creator'):
            errors.append(f'{path}: creator provenance required')
    # The source and export trees must not contain silently imported files.
    for folder in ('source', 'export'):
        for path in (root / folder).rglob('*') if (root / folder).exists() else ():
            if path.is_file() and path.suffix.lower() in ASSET_SUFFIXES:
                stem = path.name.rsplit('.', 1)[0]
                sidecar = path.with_name(stem + '.manifest.json')
                if not sidecar.is_file():
                    errors.append(f'{path}: asset lacks adjacent provenance manifest')
    return errors


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('asset_root', type=Path)
    args = parser.parse_args()
    errors = check(args.asset_root)
    if errors:
        for error in errors:
            print('FAIL', error)
        return 1
    print('PASS local first-party asset release gate (not external tool/license clearance)')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
