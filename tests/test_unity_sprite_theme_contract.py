from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/'unity/tools/release/sprite_theme_contract'
V=Q/'Assets/HPRSpriteThemeContract'
def test_sprite_theme_exact_vendor_identity():
    ids=[]
    for p in (V,*V.rglob('*')):
        if p.suffix=='.meta':continue
        m=re.search(r'^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m[1])
    assert len(ids)==len(set(ids))==25
def test_sprite_theme_is_read_only_bounded_and_exact_names():
    s=(V/'Editor/SpriteThemeContract.cs').read_text()
    for x in ('StringComparer.Ordinal','TryGetGUIDAndLocalFileIdentifier','GetPackables()','atlas.isVariant','LoadAllAssetsAtPath','AMBIGUOUS_NAME','CASE_ONLY_HINT','LAYOUT_METADATA_DIFFERS','FileMode.CreateNew','JsonUtility.ToJson(fresh,true)!=json','MaxSources = 4096','No imported source sprites found'):
        assert x in s
    for x in ('SaveAndReimport(', 'SaveAssets(', 'AssetDatabase.ImportAsset(', 'AssetDatabase.CreateAsset(', 'PackAtlases(', 'ApplyModifiedProperties(', 'SetDirty(', 'DestroyImmediate('):
        assert x not in s
def test_sprite_theme_window_clears_on_play_and_refuses_incomplete_export():
    s=(V/'Editor/SpriteThemeContractWindow.cs').read_text()
    assert 'EditorApplication.playModeStateChanged+=PlayChanged' in s
    assert 'EditorApplication.playModeStateChanged-=PlayChanged' in s
    assert 'report=null;stale=false;page=0' in s
    assert 'stale||r.incomplete||busy||EditorApplication.isPlayingOrWillChangePlaymode' in s

def test_sprite_theme_included_examples_are_original_bounded_imported_sprites():
    import struct
    samples=V/'Samples'
    baseline=samples/'Baseline';candidate=samples/'Candidate'
    expected={
        "Baseline/Close":(64,64,100,0),
        "Baseline/Confirm":(64,64,100,0),
        "Baseline/Settings":(64,64,100,0),
        "Baseline/Inventory":(64,64,100,0),
        "Baseline/Panel":(128,64,100,16),
        "Baseline/Shop":(64,64,100,0),
        "Baseline/InGame/Shop":(64,64,100,0),
        "Candidate/close":(64,64,100,0),
        "Candidate/Confirm":(64,64,100,0),
        "Candidate/Settings":(128,128,200,0),
        "Candidate/Panel":(128,64,100,24),
        "Candidate/Shop":(64,64,100,0),
        "Candidate/Help":(64,64,100,0),
    }
    observed={}
    for p in samples.rglob("*.png"):
        raw=p.read_bytes()
        assert raw[:8]==b"\x89PNG\r\n\x1a\n"
        assert raw[12:16]==b"IHDR" and raw[24:26]==bytes((8,6))
        w,h=struct.unpack(">II",raw[16:24])
        meta=Path(str(p)+".meta").read_text()
        assert "spriteMode: 1" in meta and "textureType: 8" in meta and "enableMipMap: 0" in meta
        ppu=int(re.search(r"^  spritePixelsToUnits: ([0-9]+)$",meta,re.M)[1])
        border=tuple(map(int,re.search(r"^  spriteBorder: \{x: ([0-9]+), y: ([0-9]+), z: ([0-9]+), w: ([0-9]+)\}$",meta,re.M).groups()))
        assert len(set(border))==1
        observed[p.relative_to(samples).with_suffix("").as_posix()]=(w,h,ppu,border[0])
    assert observed==expected
    assert len(list(samples.rglob("*.png")))==13
    assert "eight findings" in (samples/"START_HERE.md").read_text()
    assert "0.1.1" in (V/"README.md").read_text()
    assert not list(samples.rglob("*.cs"))
    assert not list(samples.rglob("*.unity"))

def test_sprite_theme_migration_acceptance_is_specific_and_rejects_changes(tmp_path):
    import copy
    import subprocess
    import sys
    import yaml
    old=V/"Samples/Baseline/Panel.png.meta"
    image=old.with_suffix("")
    base=yaml.safe_load(old.read_text())
    new=copy.deepcopy(base)
    importer=new["TextureImporter"]
    importer["serializedVersion"]=13
    importer["internalIDToNameTable"]=[{"first":{213:42},"second":"Panel_0"}]
    importer["spriteTessellationMethod"]=0
    importer["spriteGeometrySubdivision"]=-1
    for setting in importer["platformSettings"]:
        setting["serializedVersion"]=4
    sheet=importer["spriteSheet"]
    sheet["sprites"]=[{"serializedVersion":2,"name":"Panel_0",
        "rect":{"serializedVersion":2,"x":0,"y":0,"width":128,"height":64},
        "alignment":0,"pivot":{"x":0,"y":0},"border":{"x":0,"y":0,"z":0,"w":0},
        "customData":None,"outline":[],"physicsShape":[],"tessellationDetail":-1,
        "bones":[],"spriteID":"abcdef0123456789abcdef0123456789","internalID":42,
        "vertices":[],"indices":None,"edges":[],"weights":[]}]
    sheet["customData"]=None
    sheet["spriteCustomMetadata"]={"entries":[]}
    def invoke(doc):
        f=tmp_path/"buyer.png.meta"
        f.write_text(yaml.safe_dump(doc,sort_keys=False))
        return subprocess.run([sys.executable,"-B","-c",
            "from pathlib import Path; import sys; sys.path.insert(0,sys.argv[1]); "
            "from verify_sample_buyer import validate_upgrade; "
            "validate_upgrade(*map(Path,sys.argv[2:]))",
            str(Q/"qa"),str(old),str(f),str(image)],capture_output=True,text=True)
    assert invoke(new).returncode==0
    for field,value in (("spriteMode",2),("spritePixelsToUnits",200),
                        ("spriteBorder",{"x":0,"y":0,"z":0,"w":0}),
                        ("spriteGeometrySubdivision",2),("unexpected",1)):
        altered=copy.deepcopy(new);altered["TextureImporter"][field]=value
        assert invoke(altered).returncode!=0
    altered=copy.deepcopy(new);altered["guid"]="1234567890abcdef1234567890abcdef"
    assert invoke(altered).returncode!=0
    altered=copy.deepcopy(new);altered["TextureImporter"]["spriteSheet"]["sprites"][0]["internalID"]=43
    assert invoke(altered).returncode!=0
