#!/usr/bin/env python3
"""Prepare a fresh native-author stage from the current canonical single-root source.

Does not alter existing stages, packages or GUIDs. No native acceptance is implied.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
from stage_single_root_source import NEW_ROOT_GUID, require_regular, check_ordinary_directory
from prepare_single_root_buyer_docs import HERE_GUID

ROOT = 'Assets/HPRProjectPreflightSuite'
APPROVED = Path('/data/var/marketplace-account-setup/unity-producer-current')
GUIDE = '''# HPR Project Preflight Suite — buyer quick start\n\nOpen Tools > HPR > Project Preflight Bundle and run the combined read-only scan.\nThe Input, Animator, Rendering and Pipeline compatibility findings appear together.\nThe Pipeline check reads the saved manifest and lock file, never installs or updates packages.\nA clean finding covers only the inspected contracts, not all Editor, CLI or agent integrations.\nThis combined package is a commercial-review candidate, not an accepted or published listing.\nSee HPRProjectPreflight/LICENSE.md and ThirdPartyNotices.md for license and AI assistance.\n'''
META = ('fileFormatVersion: 2\nguid: '+HERE_GUID+'\nTextScriptImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n').encode()
def sha(data): return hashlib.sha256(data).hexdigest()
def prepare(source, dest):
    check_ordinary_directory(APPROVED)
    if source.parent != APPROVED or dest.parent != APPROVED or source == dest or dest.exists() or dest.is_symlink():
        raise ValueError('Require distinct fresh direct-child producer stage')
    check_ordinary_directory(source)
    manifest=json.loads(require_regular(source/'SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json'))
    if manifest.get('schema') != 'hpr-four-module-unified-source-v1' or manifest.get('staged_file_total') != 33 or manifest.get('original_meta_files') != 20 or manifest.get('added_one_root_guid') != NEW_ROOT_GUID:
        raise ValueError('Unexpected source-only stage provenance')
    rows=manifest['original_source_rows']
    expected={r['staged']:r['sha256_original_and_staged'] for r in rows}
    expected[ROOT+'.meta']=manifest['root_folder_meta_sha256']
    observed={str(p.relative_to(source)):p for p in (source/'Assets').rglob('*') if p.is_file()}
    if set(expected)!=set(observed) or len(observed)!=33 or any(p.is_symlink() for p in (source/'Assets').rglob('*')):
        raise ValueError('Unverified source-only stage')
    for rel,path in observed.items():
        if sha(require_regular(path))!=expected[rel]: raise ValueError('Stage content differs: '+rel)
    if HERE_GUID == NEW_ROOT_GUID or any(('guid: '+HERE_GUID).encode() in require_regular(p) for p in observed.values() if p.suffix=='.meta'):
        raise ValueError('New guide GUID collision')
    os.mkdir(dest,0o700)
    try:
        files={}
        for rel,path in observed.items():
            raw=require_regular(path); target=dest/rel; target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(raw);files[rel]={'sha256':sha(raw),'bytes':len(raw)}
        for rel,raw in ((ROOT+'/START_HERE.md',GUIDE.encode()),(ROOT+'/START_HERE.md.meta',META)):
            target=dest/rel;target.write_bytes(raw);files[rel]={'sha256':sha(raw),'bytes':len(raw)}
        assert len(files)==35
        record={'schema':'hpr-current-combined-native-author-stage-v1','source_stage':str(source),'source_manifest_sha256':sha(require_regular(source/'SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json')),'root':ROOT,'files':files,'original_guids':20,'root_guid':NEW_ROOT_GUID,'guide_guid':HERE_GUID,'status':'PRIVATE_NATIVE_AUTHOR_INPUT_NOT_ACCEPTANCE'}
        (dest/'NATIVE_AUTHOR_STAGE_MANIFEST.json').write_text(json.dumps(record,indent=2)+'\n')
        return record
    except BaseException:
        import shutil;shutil.rmtree(dest);raise
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--source',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args();r=prepare(a.source,a.output);print(r['status'],len(r['files']))
