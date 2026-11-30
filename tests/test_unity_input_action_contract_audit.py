"""Source identity/negative archive controls, not native Editor acceptance."""
from pathlib import Path
import importlib.util
import io
import shutil
import tarfile
import re

import pytest

REPO=Path(__file__).resolve().parents[1]
PRODUCT=REPO/"unity/tools/release/input_action_contract_audit"
ROOT=PRODUCT/"Assets/HPRInputActionContracts"
SPEC=importlib.util.spec_from_file_location("input_action_archive_verifier", PRODUCT/"qa/verify_native_archive.py")
VERIFY=importlib.util.module_from_spec(SPEC);SPEC.loader.exec_module(VERIFY)

def write_archive(path, extras=(), changed=None):
    changed=changed or {}
    with tarfile.open(path,"w:gz") as archive:
        for p in [ROOT]+sorted(x for x in ROOT.rglob("*") if x.suffix!=".meta"):
            raw=Path(str(p)+".meta").read_bytes()
            guid=re.search(rb"(?m)^guid: ([0-9a-f]{32})$",raw)[1].decode()
            name=p.relative_to(ROOT.parent.parent).as_posix()
            entries={"pathname":name.encode(),"asset.meta":raw}
            if p.is_file():entries["asset"]=p.read_bytes()
            for key,data in entries.items():
                full=guid+"/"+key;data=changed.get(full,data)
                member=tarfile.TarInfo(full);member.size=len(data);archive.addfile(member,io.BytesIO(data))
        for name,data in extras:
            member=tarfile.TarInfo(name);member.size=len(data);archive.addfile(member,io.BytesIO(data))

@pytest.fixture
def native_shape(tmp_path):
    buyer=tmp_path/"buyer";shutil.copytree(ROOT.parent,buyer/"Assets")
    archive=tmp_path/"synthetic.unitypackage";write_archive(archive)
    return buyer,archive

def test_exact_first_party_root_and_native_fixture_boundary():
    cs=ROOT/"Editor/HprInputActionContractAudit.cs"
    source=cs.read_text()
    for term in ("m_Asset","m_ActionId","m_Actions","m_DefaultActionMap","m_DefaultControlScheme",
                 "FindControlSchemeIndex","MaxPaths","MaxObjects","MaxFindings","FileMode.CreateNew",
                 "SCAN_INCOMPLETE","GetComponentsInChildren(api.player,true)","GUI.FocusControl(null)"):
        assert term in source
    assert not any(x.name.startswith("HprInputActionNative") for x in ROOT.rglob("*"))
    assert "UnityEngine.InputSystem;" not in source
    assert "actual_inputactions_subassets=PASS" in (PRODUCT/"qa/HprInputActionNativeQa.cs").read_text()
    assert "HPR_INPUT_ACTION_NO_PACKAGE_AND_NATIVE_EXPORT_PASS" in (PRODUCT/"qa/HprInputActionAuthorQa.cs").read_text()
    assert "No redistribution" in (ROOT/"README.md").read_text()

def test_strict_exact_archive(native_shape):
    buyer,archive=native_shape
    result=VERIFY.verify(archive,ROOT,buyer)
    assert result["status"]=="PASS" and result["guids_verified"]==6 and result["source_payloads_verified"]==4

def test_reject_modified_buyer_source(native_shape):
    buyer,archive=native_shape
    (buyer/"Assets/HPRInputActionContracts/README.md").write_text("Changed")
    with pytest.raises(ValueError,match="payload differs"):VERIFY.verify(archive,ROOT,buyer)

def test_reject_extra_or_unknown_archive_payload(native_shape):
    buyer,archive=native_shape
    write_archive(archive,extras=[("a"*32+"/asset",b"unknown")])
    with pytest.raises(ValueError,match="unbound"):VERIFY.verify(archive,ROOT,buyer)

def test_reject_same_guid_but_modified_metadata(native_shape):
    buyer,archive=native_shape
    rel=ROOT/"README.md.meta";raw=rel.read_bytes()
    guid=re.search(rb"(?m)^guid: ([0-9a-f]{32})$",raw)[1].decode()
    tampered=raw+b"\n# changed importer metadata\n"
    write_archive(archive,changed={guid+"/asset.meta":tampered})
    (buyer/"Assets/HPRInputActionContracts/README.md.meta").write_bytes(tampered)
    with pytest.raises(ValueError,match="Source/archive metadata"):VERIFY.verify(archive,ROOT,buyer)
