"""Private native packaging preparation negative controls. Synthetic archives are not native proof."""
import io
import json
import sys
import tarfile
from pathlib import Path
import shutil
import pytest

REPO=Path(__file__).resolve().parents[1]
QA=REPO/"unity/tools/release/preflight_bundle/qa"
sys.path.insert(0,str(QA))
import stage_single_root_source as S
import prepare_single_root_buyer_docs as D
import prepare_single_root_native_stage as N

@pytest.fixture
def candidate(tmp_path):
    private=tmp_path/"private";private.mkdir()
    base=private/"base";docs=private/"docs";stage=private/"native-stage"
    S.stage_source(base,repo=REPO,approved_root=private)
    D.create_stage(base,docs,approved_root=private,repo=REPO)
    result=N.prepare(base,docs,stage,approved=private)
    return private,base,docs,stage,result

def write_archive(stage,path,extra=None):
    with tarfile.open(path,"w:gz") as tar:
        for meta in sorted((stage/"Assets").rglob("*.meta")):
            raw=meta.read_bytes()
            guid=N.GUID.findall(raw)[0].decode()
            asset=Path(str(meta)[:-5])
            payloads={"pathname":str(asset.relative_to(stage)).encode(),
                      "asset.meta":raw}
            if asset.is_file():payloads["asset"]=asset.read_bytes()
            for key,data in payloads.items():
                item=tarfile.TarInfo(guid+"/"+key);item.size=len(data)
                tar.addfile(item,io.BytesIO(data))
        if extra:
            item=tarfile.TarInfo(extra);item.size=1;tar.addfile(item,io.BytesIO(b"x"))

def test_exact_version_neutral_guide_and_meta_preservation(candidate):
    _,base,docs,stage,result=candidate
    assert len(result["files"])==35 and len(result["changed_docs"])==4
    for row in result["files"]:
        p=row["path"]
        if not p.endswith(".md"):
            assert (stage/p).read_bytes()==(docs/p).read_bytes()
    guide=(stage/N.ROOT/"START_HERE.md").read_text()
    assert "separate release receipt" in guide and "No commercial licence" in guide
    assert "NOT been exported from" not in guide
    assert (base/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json").is_file()
    for readme in (stage/N.ROOT).rglob("README.md"):
        text=readme.read_text().lower()
        for obsolete in ("source-only buyer ux revision", "not native-tested",
                         "the revised gui has not been opened", "source-only correction",
                         "actual native validation was performed", "native engineering checks were performed",
                         "default animator section displays no more than twelve"):
            assert obsolete not in text, (readme, obsolete)
    combined=(stage/N.ROOT/"HPRProjectPreflight/README.md").read_text()
    assert "separate receipt for this exact archive" in combined
    assert "same conservative overall result" in combined
    assert "Search findings" in combined


def test_refuses_existing_output(candidate):
    private,base,docs,stage,result=candidate
    sentinel=stage/"owner-original";sentinel.write_text("preserve")
    with pytest.raises(ValueError):N.prepare(base,docs,stage,approved=private)
    assert sentinel.read_text()=="preserve"

def test_exact_archive_identity_and_reject_extra_buyer_file(candidate):
    private,_,_,stage,_=candidate
    buyer=private/"buyer";shutil.copytree(stage/"Assets",buyer/"Assets")
    package=private/"fixture.unitypackage";write_archive(stage,package)
    report=N.verify_package(stage,package,buyer)
    assert report["native_asset_identities"]==22 and report["exact_payloads"]==13
    rogue=buyer/N.ROOT/"unreviewed.cs";rogue.write_text("wrong")
    with pytest.raises(ValueError,match="Buyer root"):N.verify_package(stage,package,buyer)

def test_archive_tamper_or_missing_metadata_rejected(candidate):
    private,_,_,stage,_=candidate
    buyer=private/"buyer";shutil.copytree(stage/"Assets",buyer/"Assets")
    package=private/"fixture.unitypackage";write_archive(stage,package,"0"*32+"/asset")
    with pytest.raises(ValueError,match="unexpected or missing"):N.verify_package(stage,package,buyer)
    package.unlink();write_archive(stage,package)
    p=buyer/N.ROOT/"START_HERE.md.meta"
    p.write_bytes(p.read_bytes()+b"\n# tamper")
    with pytest.raises(ValueError,match="metadata differs"):N.verify_package(stage,package,buyer)
