"""Byte-exact private archive/source/buyer identity check; no Unity launch."""
import argparse,json,sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'native_candidate_qa'))
import verify_candidate as V
ROOT='Assets/HPRTimelineSignalContract'
def verify(stage,archive,buyer=None,manifest=None):
    manifest_path=Path(manifest) if manifest else stage/'SOURCE_MANIFEST.json'
    rows=json.loads(manifest_path.read_text())['files']
    files={r['path']:V.read(stage/r['path'],stage) for r in rows}
    assert len(files)==len(rows)==12 and all(len(files[r['path']])==r['bytes'] and V.sha(files[r['path']])==r['sha256'] for r in rows)
    assert set(files)=={p.relative_to(stage).as_posix() for p in (stage/'Assets').rglob('*') if p.is_file()}
    assets=V.native_assets(files,ROOT,7)
    raw=V.read(archive,V.PRIVATE,V.MAX_COMPRESSED);V.check_native(raw,assets)
    if buyer:V.check_buyer(buyer,ROOT,files,assets,work=V.PRIVATE)
    return dict(result='PASS',archive=str(archive),sha256=V.sha(raw),files=12,guid_groups=7,buyer=str(buyer) if buyer else None)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('stage',type=Path);p.add_argument('archive',type=Path);p.add_argument('--buyer',type=Path);p.add_argument('--manifest',type=Path);a=p.parse_args()
    print(json.dumps(verify(a.stage,a.archive,a.buyer,a.manifest),indent=2))
