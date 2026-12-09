"""Private, explicitly scoped cross-version acceptance of shipped single-sprite samples.
The classic archive verifier remains exact. Only known Unity 2022 -> 6.6
TextureImporter metadata evolution for these 13 samples is allowed; native
actual sprite identity and layout are checked separately in the buyer reports.
"""
from pathlib import Path
import argparse,copy,hashlib,json,re,struct,sys
import yaml
from verify_archive import verify,ASSETS,VENDOR

class UniqueLoader(yaml.SafeLoader):
    pass
def mapping(loader,node,deep=False):
    pairs=loader.construct_pairs(node,deep=deep);d={}
    for k,v in pairs:
        if k in d:raise ValueError("Duplicate importer metadata key")
        d[k]=v
    return d
UniqueLoader.add_constructor(yaml.resolver.BaseResolver.DEFAULT_MAPPING_TAG,mapping)

def doc(p):
    return yaml.load(p.read_text(),Loader=UniqueLoader)

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def validate_upgrade(old,new,png):
    a=doc(old);b=doc(new)
    assert a["fileFormatVersion"]==b["fileFormatVersion"]==2
    assert a["guid"]==b["guid"]
    before=a["TextureImporter"];after=b["TextureImporter"]
    assert before["spriteMode"]==after["spriteMode"]==1
    assert before["serializedVersion"]==12 and after["serializedVersion"]==13
    assert before["internalIDToNameTable"]==[]
    assert after["spriteTessellationMethod"]==0 and after["spriteGeometrySubdivision"]==-1
    w,h=struct.unpack(">II",png.read_bytes()[16:24])
    sheet=after["spriteSheet"]
    assert before["spriteSheet"]["sprites"]==[]
    assert len(sheet["sprites"])==1
    generated=sheet["sprites"][0];iid=generated["internalID"]
    assert isinstance(iid,int) and -(1<<63)<=iid<(1<<63) and iid!=0
    assert re.fullmatch(r"[a-f0-9]{32}",str(generated["spriteID"]))
    assert after["internalIDToNameTable"]==[{"first":{213:iid},"second":png.stem+"_0"}]
    expected={"serializedVersion":2,"name":png.stem+"_0",
        "rect":{"serializedVersion":2,"x":0,"y":0,"width":w,"height":h},
        "alignment":0,"pivot":{"x":0,"y":0},"border":{"x":0,"y":0,"z":0,"w":0},
        "customData":None,"outline":[],"physicsShape":[],"tessellationDetail":-1,
        "bones":[],"spriteID":generated["spriteID"],"internalID":iid,
        "vertices":[],"indices":None,"edges":[],"weights":[]}
    assert generated==expected,"Unexpected generated single-sprite metadata"
    assert sheet["customData"] is None and sheet["spriteCustomMetadata"]=={"entries":[]}
    c=copy.deepcopy(b);v=c["TextureImporter"]
    v["serializedVersion"]=12;v["internalIDToNameTable"]=[]
    del v["spriteTessellationMethod"];del v["spriteGeometrySubdivision"]
    assert len(v["platformSettings"])==len(before["platformSettings"])
    for z,o in zip(v["platformSettings"],before["platformSettings"]):
        assert z["serializedVersion"]==4 and o["serializedVersion"]==3
        z["serializedVersion"]=3
    v["spriteSheet"]["sprites"]=[]
    del v["spriteSheet"]["customData"];del v["spriteSheet"]["spriteCustomMetadata"]
    assert c==a,"Unapproved importer metadata change"
    return {"guid":a["guid"],"original_meta_sha256":sha(old),
            "buyer_meta_sha256":sha(new),"source_width":w,"source_height":h,
            "single_sprite_schema_12_to_13":True,"generated_table_id":str(iid)}

def check(archive,buyer):
    result=verify(archive)
    assert result["vendor_paths"]==25
    version=(buyer/"ProjectSettings/ProjectVersion.txt").read_text()
    assert "m_EditorVersion: 6000.6.8f1" in version
    base=buyer/"Assets/HPRSpriteThemeContract"
    expected=[VENDOR,*sorted(VENDOR.rglob("*"))]
    observed=[base,*sorted(base.rglob("*"))]
    assert {p.relative_to(VENDOR).as_posix() for p in expected}=={p.relative_to(base).as_posix() for p in observed}
    assert (buyer/"Assets/HPRSpriteThemeContract.meta").read_bytes()==Path(str(VENDOR)+".meta").read_bytes()
    upgrades=[]
    for f in expected:
        p=base/f.relative_to(VENDOR)
        assert not f.is_symlink() and not p.is_symlink()
        if f.is_dir():
            assert p.is_dir();continue
        assert p.is_file()
        if p.read_bytes()==f.read_bytes():continue
        rel=f.relative_to(VENDOR)
        assert rel.parts[0]=="Samples" and f.name.endswith(".png.meta")
        png=f.with_suffix("")
        assert png.is_file()
        u=validate_upgrade(f,p,png);u["path"]=rel.as_posix();upgrades.append(u)
    assert len(upgrades)==13
    assert len({x["guid"] for x in upgrades})==13
    return {"result":"PASS_WITH_EXPLICIT_TEXTURE_IMPORTER_SCHEMA_MIGRATION",
            "archive":result,"all_other_vendor_bytes_exact":True,
            "native_buyer_version":"6000.6.8f1","upgraded_sample_meta":upgrades,
            "actual_native_sprite_identity_and_layout":"Requires separate native report verification"}

if __name__=="__main__":
    a=argparse.ArgumentParser();a.add_argument("archive",type=Path);a.add_argument("--buyer",type=Path,required=True)
    x=a.parse_args();print(json.dumps(check(x.archive,x.buyer),indent=2))
