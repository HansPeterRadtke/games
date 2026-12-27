"""Synthetic negative controls for the read-only commercial handoff gate."""
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import tarfile
import pytest

ROOT=Path(__file__).resolve().parents[1]
SCRIPT=ROOT/'unity/tools/release/preflight_bundle/qa/verify_commercial_seller_handoff.py'
spec=importlib.util.spec_from_file_location('hpr_handoff_gate',SCRIPT)
V=importlib.util.module_from_spec(spec);spec.loader.exec_module(V)


def fixture(folder, *, stale=False):
    p=folder/'HPR_Project_Preflight_Suite_COMMERCIAL_REVIEW.unitypackage'
    paths=[V.ROOT]+[V.ROOT+'/'+n for n in V.EXPECTED_MODULES]
    paths += [V.ROOT+'/'+n+'/Editor' for n in V.EXPECTED_MODULES]
    paths += [V.ROOT+'/'+n+'/README.md' for n in V.EXPECTED_MODULES]
    paths += [V.ROOT+'/'+n+'/Editor/Example.cs' for n in V.EXPECTED_MODULES]
    paths += [V.ROOT+'/HPRProjectPreflight/LICENSE.md',V.ROOT+'/HPRProjectPreflight/ThirdPartyNotices.md',V.ROOT+'/START_HERE.md']
    paths += [V.ROOT+'/HPRRenderReadiness/LICENSE.md',V.ROOT+'/HPRRenderReadiness/ThirdPartyNotices.md']
    assert len(paths)==22
    payloads={path:(b'private evaluation' if stale else b'commercial editor docs') for path in paths if path.endswith(('.md','.cs'))}
    assert len(payloads)==13
    with tarfile.open(p,'w:gz') as t:
        def add(name,data,typ=tarfile.REGTYPE):
            info=tarfile.TarInfo(name);info.type=typ;info.size=len(data) if typ==tarfile.REGTYPE else 0
            t.addfile(info,io.BytesIO(data) if typ==tarfile.REGTYPE else None)
        add('.',b'',tarfile.DIRTYPE)
        for i,path in enumerate(paths):
            guid=f'{i+1:032x}'
            add('./'+guid,b'',tarfile.DIRTYPE)
            add('./'+guid+'/pathname',path.encode())
            add('./'+guid+'/asset.meta',('guid: '+guid+'\n').encode())
            if path in payloads:add('./'+guid+'/asset',payloads[path])
    receipt={'status':'PASS','package_sha256':V.digest(p),'native_asset_identities':22,'original_vendor_guids_preserved':20,'root':V.ROOT}
    r=folder/'receipt.json';r.write_text(json.dumps(receipt))
    handoff={'public_submission':False,'seller_acceptance':False,'single_root':V.ROOT,'native_asset_identities':22,'original_vendor_guids_preserved':20,'source_commit':'a'*40,'package':p.name,'native_identity_verify':r.name,'package_sha256':V.digest(p),'identity_receipt_sha256':V.digest(r)}
    (folder/'HANDOFF.json').write_text(json.dumps(handoff))
    return p,r


def test_exact_synthetic_handoff_passes(tmp_path):
    fixture(tmp_path)
    result=V.verify(tmp_path)
    assert result['status']=='PASS' and result['uploaded'] is False


def test_modified_package_rejected(tmp_path):
    p,_=fixture(tmp_path)
    p.write_bytes(p.read_bytes()+b'changed')
    with pytest.raises(AssertionError,match='Package hash changed'):V.verify(tmp_path)


def test_modified_receipt_rejected(tmp_path):
    _,r=fixture(tmp_path)
    r.write_text(r.read_text()+' ')
    with pytest.raises(AssertionError,match='Receipt hash changed'):V.verify(tmp_path)


def test_obsolete_private_buyer_text_rejected(tmp_path):
    fixture(tmp_path,stale=True)
    with pytest.raises(AssertionError,match='Obsolete private'):V.verify(tmp_path)


def test_wrong_source_and_fabricated_publication_rejected(tmp_path):
    fixture(tmp_path)
    p=tmp_path/'HANDOFF.json';data=json.loads(p.read_text());data['source_commit']='invalid';p.write_text(json.dumps(data))
    with pytest.raises(AssertionError):V.verify(tmp_path)
    data['source_commit']='a'*40;data['public_submission']=True;p.write_text(json.dumps(data))
    with pytest.raises(AssertionError,match='unsubmitted'):V.verify(tmp_path)
