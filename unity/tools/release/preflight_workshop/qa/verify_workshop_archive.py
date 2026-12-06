"""Read-only comparison of exact staged source, native tar and independent import."""
import argparse,hashlib,json,re,tarfile
from pathlib import Path
from stage_workshop import ROOT,GUID
def sha(b):return hashlib.sha256(b).hexdigest()
def verify(stage,archive,buyer=None):
    rows=json.loads((stage/"SOURCE_MANIFEST.json").read_text())["files"]
    files={}
    for row in rows:
        n=row["path"];p=stage/n
        assert p.is_file() and not p.is_symlink()
        b=p.read_bytes();assert len(b)==row["bytes"] and sha(b)==row["sha256"]
        files[n]=b
    assert len(files)==47 and {p.relative_to(stage).as_posix() for p in (stage/"Assets").rglob("*") if p.is_file()}==set(files)
    expected={}
    for n,b in files.items():
        if not n.endswith(".meta"):continue
        g=GUID.findall(b)[0].decode();a=n[:-5]
        expected[(g,"pathname")]=a.encode();expected[(g,"asset.meta")]=b
        if a in files:expected[(g,"asset")]=files[a]
    assert len(expected)==76
    assert archive.is_file() and not archive.is_symlink() and archive.stat().st_size<8*1024*1024
    actual={}
    with tarfile.open(archive,"r:gz") as t:
        for m in t:
            if m.isdir() and (m.name in (".","./") or re.fullmatch(r"(?:\./)?[0-9a-f]{32}/?",m.name)):continue
            k=re.fullmatch(r"(?:\./)?([0-9a-f]{32})/(pathname|asset|asset\.meta)",m.name)
            assert m.isfile() and k and m.size<2*1024*1024 and len(actual)<100,(m.name,m.size)
            k=k.groups();assert k not in actual
            b=t.extractfile(m).read();assert len(b)==m.size
            actual[k]=b.strip() if k[1]=="pathname" else b
    assert actual.keys()==expected.keys(),(actual.keys()-expected.keys(),expected.keys()-actual.keys())
    assert all(actual[k]==v for k,v in expected.items()),[k for k,v in expected.items() if actual[k]!=v]
    if buyer:
        observed={p.relative_to(buyer).as_posix() for p in (buyer/ROOT).rglob("*") if p.is_file()};observed.add(ROOT+".meta")
        assert observed==set(files)
        assert all((buyer/n).is_file() and not (buyer/n).is_symlink() and (buyer/n).read_bytes()==b for n,b in files.items())
    return dict(result="PASS",archive=str(archive),sha256=sha(archive.read_bytes()),files=len(files),guid_groups=29,buyer=str(buyer) if buyer else None)
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("stage",type=Path);p.add_argument("archive",type=Path);p.add_argument("--buyer",type=Path);a=p.parse_args();print(json.dumps(verify(a.stage,a.archive,a.buyer),indent=2))
