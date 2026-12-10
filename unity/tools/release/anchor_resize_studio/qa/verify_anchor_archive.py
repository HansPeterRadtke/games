"""Private byte-exact archive check using the existing strict native QA gate."""
from pathlib import Path
import argparse,sys,json
ROOT=Path(__file__).resolve().parents[1]
GATE=Path("/data/src/worktrees/unity-integrated-20261128-repair/unity/tools/release/native_candidate_qa")
sys.path.insert(0,str(GATE))
import verify_candidate as V

def verify(archive,buyer=None):
    private=Path("/data/var/marketplace-account-setup/unity-producer-current")
    assets_root=ROOT/"Assets"
    root="Assets/HPRAnchorResizeStudio"
    files={"Assets/"+p.relative_to(assets_root).as_posix():V.read(p,ROOT)
           for p in sorted(assets_root.rglob("*")) if p.is_file()}
    if len(files)!=14:raise ValueError("Unexpected source count")
    assets=V.native_assets(files,root,8)
    raw=V.read(archive,private,V.MAX_COMPRESSED)
    V.check_native(raw,assets)
    if buyer is not None:V.check_buyer(buyer,root,files,assets,work=private)
    return dict(result="PASS",source_files=len(files),guid_groups=len(assets),archive_bytes=len(raw),sha256=V.sha(raw),
        exact_buyer=buyer is not None,source=[dict(path=n,bytes=len(b),sha256=V.sha(b)) for n,b in sorted(files.items())])
if __name__=="__main__":
    a=argparse.ArgumentParser();a.add_argument("archive",type=Path);a.add_argument("--buyer",type=Path);x=a.parse_args()
    print(json.dumps(verify(x.archive,x.buyer),indent=2))
