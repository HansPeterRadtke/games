from pathlib import Path
import sys,json,hashlib,zipfile
R=Path(__file__).resolve().parents[2]/'native_candidate_qa'
sys.path.insert(0,str(R));import verify_candidate as V
d=Path(sys.argv[1]);project=Path(sys.argv[2]);mode=sys.argv[3]
root='Assets/HPRBuildProfileReviewExamples';archive=d/'HPR_Build_Profile_Review_Examples_PRIVATE.unitypackage'
if mode=='author':
 names=[project/(root+'.meta'),*sorted(p for p in (project/root).rglob('*') if p.is_file())]
 files={p.relative_to(project).as_posix():V.read(p,project) for p in names}
 assert len(files)==19 and sum(n.endswith('.meta') for n in files)==10
 assert not any(n.endswith('.cs') or n.endswith('.dll') for n in files)
 assert all('/data/' not in b.decode('utf-8',errors='ignore') and 'file:/data' not in b.decode('utf-8',errors='ignore') for b in files.values())
 rows=[dict(path=n,bytes=len(b),sha256=V.sha(b)) for n,b in sorted(files.items())]
 stage=d/'examples-source';stage.mkdir()
 for n,b in files.items():
  p=stage/n;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(b)
 with (d/'examples-manifest.json').open('x') as f:json.dump({'files':rows},f,indent=2);f.write('\n')
 with zipfile.ZipFile(d/'HPR_Build_Profile_Review_Examples_PRIVATE_SOURCE.zip','x',zipfile.ZIP_DEFLATED) as z:
  for n,b in sorted(files.items()):z.writestr(n,b)
else:
 rows=json.loads((d/'examples-manifest.json').read_text())['files']
 files={r['path']:V.read(d/'examples-source'/r['path'],d/'examples-source') for r in rows}
 assert all(len(files[r['path']])==r['bytes'] and V.sha(files[r['path']])==r['sha256'] for r in rows)
assets=V.native_assets(files,root,10)
raw=V.read(archive,V.PRIVATE,V.MAX_COMPRESSED);V.check_native(raw,assets);V.check_buyer(project,root,files,assets,work=V.PRIVATE)
print(json.dumps(dict(result='PASS',sha256=V.sha(raw),files=len(files),guid_groups=len(assets),project=str(project)),indent=2))
