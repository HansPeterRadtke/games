"""Validate exact first-party native export and prevent QA leakage."""
from pathlib import Path
import hashlib,json,re,sys,tarfile
def inspect(archive,source):
    base=Path(source)
    expected={"Assets/"+f.relative_to(base).as_posix():f for f in base.rglob("*") if not f.name.endswith(".meta")}
    assert set(expected)=={
        "Assets/HPRBuildSceneMatrix",
        "Assets/HPRBuildSceneMatrix/Editor",
        "Assets/HPRBuildSceneMatrix/Editor/HprBuildSceneMatrix.cs",
        "Assets/HPRBuildSceneMatrix/Editor/HprSceneMatrixCore.cs",
        "Assets/HPRBuildSceneMatrix/Editor/HprSceneBaseline.cs",
        "Assets/HPRBuildSceneMatrix/LICENSE.md",
        "Assets/HPRBuildSceneMatrix/README.md",
    },expected
    blobs={}
    with tarfile.open(archive,"r:gz") as t:
        for m in t.getmembers():
            name=m.name.removeprefix("./")
            if m.isdir():
                assert re.fullmatch(r"[0-9a-f]{32}/?",name) or name in ("",".")
                continue
            assert m.isfile() and m.size<3_000_000 and re.fullmatch(r"[0-9a-f]{32}/(pathname|asset|asset.meta)",name)
            assert name not in blobs
            blobs[name]=t.extractfile(m).read()
    observed={}
    for k,v in blobs.items():
        if not k.endswith("/pathname"):continue
        guid=k.split("/")[0]
        path=v.decode().strip()
        assert path in expected and path not in observed,path
        f=expected[path]
        meta=Path(str(f)+".meta").read_bytes()
        assert re.search(rb"(?m)^guid:\s*"+guid.encode()+rb"\s*$",meta)
        # Unity can canonicalize trailing whitespace in importer metadata.
        actual=blobs[guid+"/asset.meta"]
        assert re.search(rb"(?m)^guid:\s*"+guid.encode()+rb"\s*$",actual)
        if f.is_file():assert blobs[guid+"/asset"]==f.read_bytes(),path
        else:assert blobs.get(guid+"/asset") in (None,b"")
        observed[path]=guid
    assert set(observed)==set(expected) and len(set(observed.values()))==len(expected)
    assert all(k.split("/")[0] in observed.values() for k in blobs)
    return {"result":"PASS","sha256":hashlib.sha256(Path(archive).read_bytes()).hexdigest(),
            "paths":observed,"exact_authored_payloads":True,"guid_identity":True,"no_qa_assets":True}
def inspect_buyer(archive,source,buyer_assets):
    # Verify the archive against the authored source again, then inspect
    # only the imported vendor root. Unity-generated nonvendor assets
    # and private fixtures outside that root are not buyer payload.
    result=inspect(archive,source)
    source=Path(source)
    buyer=Path(buyer_assets)
    root=buyer/"HPRBuildSceneMatrix"
    assert buyer.is_dir() and not buyer.is_symlink()
    assert root.is_dir() and not root.is_symlink()
    inventory=[root,Path(str(root)+".meta"),*root.rglob("*")]
    for item in inventory:
        assert not item.is_symlink() and (item.is_file() or item.is_dir()),item
    expected=set(result["paths"])
    observed={"Assets/"+item.relative_to(buyer).as_posix()
              for item in inventory}
    assert observed==expected|{name+".meta" for name in expected},observed
    for name,guid in result["paths"].items():
        rel=Path(name).relative_to("Assets")
        original=source/rel
        actual=buyer/rel
        meta=Path(str(actual)+".meta")
        assert meta.is_file()
        assert re.findall(rb"(?m)^guid:\s*([0-9a-f]{32})\s*$",
                          meta.read_bytes())==[guid.encode()],name
        if original.is_file():
            assert actual.is_file() and actual.read_bytes()==original.read_bytes(),name
        else:assert actual.is_dir(),name
    result.update(exact_imported_payloads=True,imported_guid_identity=True,
                  exact_imported_vendor_inventory=True)
    return result

if __name__=="__main__":
    args=sys.argv[1:]
    if len(args)==3:result=inspect_buyer(*args)
    elif len(args)==2:result=inspect(*args)
    else:raise SystemExit("usage: verify_archive.py ARCHIVE SOURCE_ASSETS [BUYER_ASSETS]")
    print(json.dumps(result,indent=2))
