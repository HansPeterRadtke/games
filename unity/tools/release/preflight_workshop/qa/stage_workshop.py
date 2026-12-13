"""Reproducibly stage the exact historical v6 plus a private Workshop variant.
No extraction of arbitrary paths or overwrite of any prior output.
"""
import argparse, hashlib, json, re, zipfile
from pathlib import Path
BASE_SHA = "a76ae8dda785693007805d73128af182719a1c90ca5dd2916c35a52c0d1de088"
ROOT = "Assets/HPRProjectPreflightSuite"
REPO = Path(__file__).resolve().parents[5]
Q = REPO / "unity/tools/release/preflight_workshop"
R = REPO / "unity/tools/release/render_readiness_audit/Assets/HPRRenderReadiness"
B = REPO / "unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight"
GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
def sha(b): return hashlib.sha256(b).hexdigest()
def replace(s,a,b):
    if s.count(a)!=1: raise ValueError("Unexpected historical documentation")
    return s.replace(a,b)
def stage(base,out):
    base,out=Path(base),Path(out)
    assert base.is_file() and not base.is_symlink() and base.stat().st_size<4*1024*1024
    assert sha(base.read_bytes())==BASE_SHA
    assert out.is_absolute() and not out.exists() and not out.is_symlink()
    with zipfile.ZipFile(base) as z:
        names=z.namelist()
        assert len(names)==len(set(names))==35
        assert all((n==ROOT+".meta" or n.startswith(ROOT+"/")) and all(x not in ("",".","..") for x in n.split("/")) and "\\" not in n for n in names)
        assert all(z.getinfo(n).file_size<2*1024*1024 for n in names)
        old={n:z.read(n) for n in names}
    files=dict(old)
    rel=ROOT+"/HPRRenderReadiness/Editor/HprRenderReadinessAudit.cs"
    new=(R/"Editor/HprRenderReadinessAudit.cs").read_bytes()
    assert new!=old[rel]
    files[rel]=new
    rel=ROOT+"/HPRRenderReadiness/README.md"
    files[rel]=replace(old[rel].decode(),"it cannot overwrite an existing report.","it cannot overwrite an existing report. Existing ordinary output directories are required; linked directory paths are refused.").encode()
    rel=ROOT+"/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs"
    new=(B/"Editor/HprProjectPreflightWindow.cs").read_bytes()
    assert new!=old[rel]
    files[rel]=new
    rel=ROOT+"/START_HERE.md"
    files[rel]=replace(old[rel].decode(),"## Known private release requirements","## Optional guided Workshop\n\nIn a disposable project, open Tools > HPR > Project Preflight Workshop.\nThe optional lesson creates intentionally flagged and reference assets only\nafter explicit confirmation in a new folder. Ordinary audits are read-only.\nSee HPRPreflightWorkshop/README.md for scope and instructions.\n\n## Known private release requirements").encode()
    files[rel]=replace(files[rel].decode(),"Select source asset to highlight its saved asset.","Select source asset to highlight only an identity captured during the audit. Project, Undo, Play Mode or rendering-folder changes require a fresh audit before selection or UI export. Unsupported saved identities must be inspected manually.").encode()
    rel=ROOT+"/HPRProjectPreflight/README.md"
    files[rel]=replace(old[rel].decode(),"## Scope and evaluation","## Optional guided Workshop\n\nThe separate HPRPreflightWorkshop module creates matched teaching examples\nonly after explicit opt-in in a new folder. It is not part of an ordinary\naudit. Use a disposable project and read its README.\n\n## Scope and evaluation").encode()
    files[rel]=replace(files[rel].decode(),"**Select source asset** highlights an existing saved asset.","**Select source asset** highlights only a source whose saved identity still matches the audit. Project, Undo, Play Mode or rendering-folder changes mark the displayed report historical; re-audit before navigation or UI export. Source identity checks are bounded to 256 paths, eight MiB per file and 32 MiB total per audit, including metadata. Unsupported, dirty, linked, oversized or unverified sources remain readable as findings but must be inspected manually. This does not certify unchanged dependencies or all project files.").encode()
    rel=ROOT+"/HPRProjectPreflight/ThirdPartyNotices.md"
    files[rel]=old[rel]+b"\nThe optional Workshop and linked-directory export correction were developed\nwith OpenAI ChatGPT assistance. See the Workshop notice for the new code,\ndocumentation and verified value-add; the specific historical base tool\nidentity is still unconfirmed. No commercial licence is granted.\n"
    files[rel]+=b"\nThe combined window saved-source navigation and historical-report UI correction\nwere developed with OpenAI ChatGPT assistance. The specific historical base\ntool identity remains unconfirmed. No commercial licence is granted.\n"
    v=Q/"Assets/HPRPreflightWorkshop"
    for p in [Path(str(v)+".meta"),*sorted(v.rglob("*"))]:
        if p.is_symlink(): raise ValueError("Linked source")
        if p.is_file():
            n=ROOT+"/"+p.relative_to(v.parent).as_posix()
            assert n not in files
            files[n]=p.read_bytes()
    assert len(files)==47, len(files)
    guids={}
    for n,b in files.items():
        if n.endswith(".meta"):
            g=GUID.findall(b);assert len(g)==1 and g[0] not in guids
            guids[g[0]]=n
        else: assert n+".meta" in files
    assert len(guids)==29 and all(files[n]==b for n,b in old.items() if n.endswith(".meta"))
    out.mkdir(mode=0o700)
    for n,b in sorted(files.items()):
        p=out/n;p.parent.mkdir(parents=True,exist_ok=True)
        with p.open("xb") as f:f.write(b)
    rows=[dict(path=n,bytes=len(b),sha256=sha(b),origin="historical_exact" if old.get(n)==b else "corrected" if n in old else "new_workshop") for n,b in sorted(files.items())]
    with (out/"SOURCE_MANIFEST.json").open("x") as f:json.dump(dict(base_sha256=BASE_SHA,files=rows,original_guids=22,total_guids=29,private_only=True),f,indent=2);f.write("\n")
if __name__=="__main__":
    p=argparse.ArgumentParser();p.add_argument("base",type=Path);p.add_argument("out",type=Path);a=p.parse_args();stage(a.base,a.out)
