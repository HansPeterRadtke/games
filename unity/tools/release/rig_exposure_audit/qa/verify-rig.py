import sys,json,hashlib,zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/'native_candidate_qa'))
from verify_candidate import native_assets,check_native,check_buyer,ordinary,PRIVATE,WORK
sha=lambda b:hashlib.sha256(b).hexdigest()
manifest,pin,mode,project,archive,receipt=sys.argv[1:]
p=ordinary(Path(manifest),PRIVATE);raw=p.read_bytes()
assert sha(raw)==pin
m=json.loads(raw);assert m['version']=='0.1.0' and m['commercial_distribution'] is False
z=ordinary(Path(m['source_archive']),PRIVATE);assert sha(z.read_bytes())==m['source_sha256']
files={}
with zipfile.ZipFile(z) as f:
 assert len(f.namelist())==12
 for row in m['files']:
  b=f.read(row['path']);assert len(b)==row['bytes'] and sha(b)==row['sha256']
  files[row['path']]=b
assert len(files)==12
a=native_assets(files,'Assets/HPRRigExposureAudit',7)
w=ordinary(Path(project),WORK,directory=True)
if mode=='materialize':
 for k,b in files.items():
  p=w/k;p.parent.mkdir(parents=True,exist_ok=True)
  with p.open('xb') as f:f.write(b)
elif mode=='verify':
 p=ordinary(Path(archive),PRIVATE);check_native(p.read_bytes(),a)
else:raise ValueError('mode')
check_buyer(w,'Assets/HPRRigExposureAudit',files,a)
with Path(receipt).open('x') as f:json.dump({'source_sha256':m['source_sha256'],'files':len(files),'asset_guids':len(a),'native_sha256':sha(Path(archive).read_bytes()) if mode=='verify' else None},f,indent=2)
