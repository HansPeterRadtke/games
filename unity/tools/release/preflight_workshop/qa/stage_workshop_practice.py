"""Stage 0.1.4 from the preserved exact 0.1.3 archive; change only four owned files."""
import argparse,hashlib,json,re,stat,zipfile
from pathlib import Path
ROOT="Assets/HPRProjectPreflightSuite"
WORKSHOP=ROOT+"/HPRPreflightWorkshop"
PRIOR="78390e416b02bf1aa7abb424b96bdcb10cbf02ef5e3915c304904d1931a10b18"
CHANGED=("Editor/HprWorkshop.cs","Editor/HprWorkshopWindow.cs","README.md","ThirdPartyNotices.md")
def sha(b):return hashlib.sha256(b).hexdigest()
def stage(base,out,source):
    assert base.is_file() and not base.is_symlink() and base.stat().st_size<4*1024*1024 and sha(base.read_bytes())==PRIOR
    assert out.is_absolute() and not out.exists() and not out.is_symlink()
    assert source.is_absolute() and source.resolve()==source
    with zipfile.ZipFile(base) as z:
        names=z.namelist();assert len(names)==len(set(names))==68
        assert all((n==ROOT+".meta" or n.startswith(ROOT+"/")) and all(x not in ("",".","..") for x in n.split("/")) and "\\" not in n for n in names)
        assert all(0<x.file_size<2*1024*1024 and not x.is_dir() and stat.S_IFMT(x.external_attr>>16) in (0,stat.S_IFREG) for x in z.infolist())
        old={n:z.read(n) for n in names}
    files=dict(old)
    for n in CHANGED:
        p=source/n;assert p.is_file() and p.resolve()==p and not p.is_symlink()
        files[WORKSHOP+"/"+n]=p.read_bytes()
    assert len(files)==68
    assert {n for n in old if old[n]!=files[n]}=={WORKSHOP+"/"+n for n in CHANGED}
    guids={}
    for n,b in files.items():
        assert 0<len(b)<2*1024*1024
        if n.endswith(".meta"):
            g=re.findall(rb"(?m)^guid: ([0-9a-f]{32})\r?$",b);assert len(g)==1 and g[0] not in guids;guids[g[0]]=n
        else: assert n+".meta" in files
    assert len(guids)==40 and all(files[n]==b for n,b in old.items() if n.endswith(".meta") or n.endswith("LICENSE.md") or "/Examples/" in n)
    out.mkdir(mode=0o700)
    for n,b in sorted(files.items()):
        p=out/n;p.parent.mkdir(parents=True,exist_ok=True)
        with p.open("xb") as f:f.write(b)
    rows=[dict(path=n,bytes=len(b),sha256=sha(b),origin="historical_exact" if old[n]==b else "practice_revision") for n,b in sorted(files.items())]
    with (out/"SOURCE_MANIFEST.json").open("x") as f:
        json.dump(dict(base_sha256=PRIOR,files=rows,total_guids=40,private_only=True),f,indent=2);f.write("\n")
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("base",type=Path);p.add_argument("out",type=Path);p.add_argument("source",type=Path);a=p.parse_args();stage(a.base,a.out,a.source)
