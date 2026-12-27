#!/usr/bin/env python3
"""Read-only fail-closed verification of the exact commercial seller handoff.

Does not authenticate, create drafts, upload packages, or publish anything.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import tarfile

ROOT = 'Assets/HPRProjectPreflightSuite'
EXPECTED_MODULES = ('HPRAnimatorContract', 'HPRInputReadiness', 'HPRProjectPreflight', 'HPRRenderReadiness')
OBSOLETE = (b'private evaluation', b'not published', b'internal candidate', b'commercial candidate', b'private installation guide')


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest()


def verify(folder):
    folder = Path(folder)
    handoff = json.loads((folder / 'HANDOFF.json').read_text())
    assert handoff['public_submission'] is False, 'This verifier is for the unsubmitted handoff'
    assert handoff['seller_acceptance'] is False, 'Published status requires independent evidence'
    assert handoff['single_root'] == ROOT
    assert handoff['native_asset_identities'] == 22
    assert handoff['original_vendor_guids_preserved'] == 20
    assert re.fullmatch('[0-9a-f]{40}', handoff['source_commit'])
    package = folder / handoff['package']
    receipt = folder / handoff['native_identity_verify']
    assert package.parent == folder and receipt.parent == folder
    assert package.is_file() and not package.is_symlink()
    assert receipt.is_file() and not receipt.is_symlink()
    assert digest(package) == handoff['package_sha256'], 'Package hash changed'
    assert digest(receipt) == handoff['identity_receipt_sha256'], 'Receipt hash changed'
    identity = json.loads(receipt.read_text())
    assert identity['status'] == 'PASS' and identity['package_sha256'] == handoff['package_sha256']
    assert identity['native_asset_identities'] == 22
    assert identity['original_vendor_guids_preserved'] == 20
    assert identity['root'] == ROOT
    paths, guids, assets = {}, set(), {}
    with tarfile.open(package, 'r:gz') as archive:
        members = archive.getmembers()
        assert len(members) == 80, 'Unexpected archive member count'
        assert all((m.isfile() or m.isdir()) and not m.issym() and not m.islnk() for m in members)
        directories = [m for m in members if m.isdir()]
        assert len(directories) == 23 and all(m.name == '.' or re.fullmatch(r'\./[0-9a-f]{32}', m.name) for m in directories)
        for member in members:
            if member.isdir():
                continue
            assert member.isfile()
            parts = member.name.removeprefix('./').split('/')
            assert len(parts) == 2 and re.fullmatch('[0-9a-f]{32}', parts[0])
            assert parts[1] in ('pathname', 'asset.meta', 'asset', 'preview.png'), 'Unexpected payload'
            data = archive.extractfile(member).read()
            assert len(data) < 8 * 1024 * 1024
            if parts[1] == 'pathname':
                path = data.decode('utf-8')
                assert path == ROOT or path.startswith(ROOT + '/')
                assert '..' not in Path(path).parts and path not in paths
                paths[path] = parts[0]
            elif parts[1] == 'asset.meta':
                assert b'guid: ' + parts[0].encode() in data
                guids.add(parts[0])
            elif parts[1] == 'asset':
                assets[parts[0]] = data
    assert len(paths) == 22 and len(guids) == 22 and len(assets) == 13
    assert set(paths.values()) == guids
    for module in EXPECTED_MODULES:
        assert ROOT + '/' + module in paths
        assert ROOT + '/' + module + '/README.md' in paths
    assert ROOT + '/START_HERE.md' in paths
    for data in assets.values():
        low = data.lower()
        assert not any(term in low for term in OBSOLETE), 'Obsolete private/review wording in buyer payload'
    return {'status': 'PASS', 'source_commit': handoff['source_commit'], 'package_sha256': digest(package),
            'identity_receipt_sha256': digest(receipt), 'native_asset_identities': len(paths),
            'buyer_payloads': len(assets), 'publisher_draft_verified': False, 'uploaded': False}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(verify(args.folder), sort_keys=True))
    except (AssertionError, OSError, ValueError, KeyError, tarfile.TarError) as exc:
        parser.exit(2, 'SELLER_HANDOFF_REJECTED: ' + str(exc) + '\n')


if __name__ == '__main__':
    main()
