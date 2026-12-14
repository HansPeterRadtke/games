"""Verify every staged native payload and GUID; report metadata normalization."""
import hashlib,json,sys,tarfile,io,re
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'native_candidate_qa'))
import verify_candidate as V
def verify(stage,archive,buyer=None):
 stage,archive=Path(stage),Path(archive)
 rows=json.loads((stage/'SOURCE_MANIFEST.json').read_text())['files']
 files={r['path']:V.read(stage/r['path'],stage) for r in rows}
 assert len(files)==len(rows)==34
 assert all(len(files[r['path']])==r['bytes'] and V.sha(files[r['path']])==r['sha256'] for r in rows)
 root='Assets/HPRBuildProfileReview'
 assets=V.native_assets(files,root,sum(n.endswith('.meta') for n in files))
 raw=V.read(archive,V.PRIVATE,V.MAX_COMPRESSED)
 V.check_native(raw,assets)
 if buyer:
  buyer=Path(buyer);V.check_buyer(buyer,root,files,assets,work=V.PRIVATE)
  for n in ('HPRBuildSceneMatrix','HPRDefineMatrix'):
   assert not (buyer/'Assets'/n).exists() and not (buyer/'Assets'/(n+'.meta')).exists()
 return dict(result='PASS',archive=str(archive),sha256=V.sha(raw),files=len(files),guid_groups=len(assets),buyer=str(buyer) if buyer else None)
if __name__=='__main__':print(json.dumps(verify(*sys.argv[1:]),indent=2))
