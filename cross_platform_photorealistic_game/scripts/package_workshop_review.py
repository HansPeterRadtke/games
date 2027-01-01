#!/usr/bin/env python3
"""Package the verified first-party workshop blockout for human visual review.

This is NOT a native Unity/Unreal build or a photorealistic production asset.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import zipfile

ROOT = Path(__file__).resolve().parents[1]
FILES = (
    'assets/export/workshop-blockout.glb',
    'assets/export/workshop-blockout.manifest.json',
    'docs/previews/workshop-preview-antialiased.png',
    'docs/previews/workshop-preview-southeast-antialiased.png',
)

def package(destination):
    destination = Path(destination).resolve()
    if destination == ROOT or ROOT in destination.parents:
        raise ValueError('Package outside the canonical source tree')
    data = {name: (ROOT / name).read_bytes() for name in FILES}
    for name, blob in data.items():
        if not blob:
            raise ValueError('Empty review asset: ' + name)
    manifest = json.loads(data[FILES[1]])
    if manifest.get('license', {}).get('status') != 'original':
        raise ValueError('First-party provenance is not confirmed')
    if not data[FILES[0]].startswith(b'glTF'):
        raise ValueError('Invalid GLB header')
    for name in FILES[2:]:
        if not data[name].startswith(b'\x89PNG\r\n\x1a\n'):
            raise ValueError('Invalid PNG header: ' + name)
    checksums = ''.join(hashlib.sha256(data[name]).hexdigest() + '  ' + name + '\n' for name in FILES)
    note = ('First-party shared-core workshop visual blockout.\n'
            'Two software-rendered previews, not engine screenshots.\n'
            'No native engine build or graphical acceptance is included.\n'
            'The included source manifest declares original procedural provenance.\n')
    destination.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(destination, 'w', compression=zipfile.ZIP_DEFLATED) as archive:
        for name, blob in sorted({**data, 'SHA256SUMS.txt': checksums.encode(), 'REVIEW.txt': note.encode()}.items()):
            info = zipfile.ZipInfo(name, date_time=(2027, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            archive.writestr(info, blob)
    print('WORKSHOP_REVIEW_PACKAGE', destination, 'sha256=' + hashlib.sha256(destination.read_bytes()).hexdigest())

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('destination', type=Path)
    package(parser.parse_args().destination)
