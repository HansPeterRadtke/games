"""Private one-root assembly of original modules, no Unity or external actions."""
from pathlib import Path
import hashlib,json,shutil,sys,zipfile
Q=Path(__file__).resolve().parent
W=Q.parent; RELEASE=W.parent
def stage(dest):
 dest=Path(dest);assert dest.is_absolute() and not dest.exists()
 root=dest/'Assets/HPRBuildProfileReview'
 shutil.copytree(W/'Assets',dest/'Assets')
 for kind,name in (('build_scene_matrix','HPRBuildSceneMatrix'),('define_matrix','HPRDefineMatrix')):
  original=RELEASE/kind/'Assets'
  shutil.copytree(original/name,root/name)
  shutil.copyfile(original/(name+'.meta'),root/(name+'.meta'))
  for p in (original/name).rglob('*'):
   if p.is_file():assert p.read_bytes()==(root/name/p.relative_to(original/name)).read_bytes()
 rows=[]
 for p in sorted((dest/'Assets').rglob('*')):
  if p.is_file():
   b=p.read_bytes();rows.append({'path':p.relative_to(dest).as_posix(),'bytes':len(b),'sha256':hashlib.sha256(b).hexdigest()})
 (dest/'SOURCE_MANIFEST.json').write_text(json.dumps({'files':rows},indent=2)+'\n')
 print('assembled',len(rows),'private source files')
if __name__=='__main__':stage(sys.argv[1])
