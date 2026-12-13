"""Stage the exact original 0.1.2 suite with the versioned 0.1.3 reference overlay."""
import argparse,hashlib,json,re,zipfile,stat
from pathlib import Path
ROOT="Assets/HPRProjectPreflightSuite"
WORKSHOP=ROOT+"/HPRPreflightWorkshop"
PRIOR="efeffe73992dd6e3a932c40f19342027f52742c558e1b19e06e3e487bdcc08b1"
GUID=re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
NAMES=("Amber.mat","Closed.anim","Neutral.mat","Raised.anim","ReferenceGate.controller","ReferenceGate.prefab","Slate.mat","Teal.mat","WorkshopReference.shader","WorkshopReference.unity")
def sha(b):return hashlib.sha256(b).hexdigest()
def stage(base,out,overlay):
    assert base.is_file() and not base.is_symlink() and base.stat().st_size<4*1024*1024 and sha(base.read_bytes())==PRIOR
    assert out.is_absolute() and not out.exists() and not out.is_symlink()
    assert overlay.is_absolute() and overlay.is_dir() and overlay.resolve()==overlay
    with zipfile.ZipFile(base) as z:
        names=z.namelist();assert len(names)==len(set(names))==47
        assert all(n==ROOT+".meta" or n.startswith(ROOT+"/") for n in names)
        assert all(x.file_size<2*1024*1024 and not x.is_dir() and stat.S_IFMT(x.external_attr>>16) in (0,stat.S_IFREG) for x in z.infolist())
        old={n:z.read(n) for n in names}
    expected={"Examples.meta","README.md","ThirdPartyNotices.md"}|{"Examples/"+n+e for n in NAMES for e in ("",".meta")}
    actual={p.relative_to(overlay).as_posix() for p in overlay.rglob("*") if p.is_file()}
    assert actual==expected and all(not p.is_symlink() for p in overlay.rglob("*"))
    files=dict(old)
    for n in sorted(expected):files[WORKSHOP+"/"+n]=(overlay/n).read_bytes()
    assert len(files)==68
    assert {n for n in old if old[n]!=files[n]}=={WORKSHOP+"/README.md",WORKSHOP+"/ThirdPartyNotices.md"}
    guids={}
    for n,b in files.items():
        assert 0<len(b)<2*1024*1024
        if n.endswith(".meta"):
            g=GUID.findall(b);assert len(g)==1 and g[0] not in guids;guids[g[0]]=n
        else:assert n+".meta" in files
    assert len(guids)==40 and all(files[n]==b for n,b in old.items() if n.endswith(".meta") or n.endswith("LICENSE.md"))
    out.mkdir(mode=0o700)
    for n,b in sorted(files.items()):
        p=out/n;p.parent.mkdir(parents=True,exist_ok=True)
        with p.open("xb") as f:f.write(b)
    rows=[dict(path=n,bytes=len(b),sha256=sha(b),origin="historical_exact" if old.get(n)==b else "corrected_guide" if n in old else "native_reference_example") for n,b in sorted(files.items())]
    with (out/"SOURCE_MANIFEST.json").open("x") as f:
        json.dump(dict(base_sha256=PRIOR,files=rows,original_guids=29,total_guids=40,private_only=True),f,indent=2);f.write("\n")
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("base",type=Path);p.add_argument("out",type=Path);p.add_argument("overlay",type=Path);a=p.parse_args();stage(a.base,a.out,a.overlay)
