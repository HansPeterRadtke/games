"""Read-only examination of a disposable negative native import."""
from pathlib import Path
import sys,json,hashlib,collections,re
sys.path.insert(0,str(Path(__file__).resolve().parent))
import portfolio_coexistence as C
import verify_candidate as V
d=V.ordinary(Path(sys.argv[1]),V.PRIVATE,directory=True)
project=V.ordinary(Path(sys.argv[2]),d,directory=True);phase=sys.argv[3]
if project!=d/'conflict/project' or phase not in ('before','after','after-recheck','after-final'):
    raise ValueError('Require exact disposable negative project and known observation phase')
specs={x['id']:x for x in V.unique_json(V.read(d/'portfolio-input.json',d))['packages']}
maps={k:C.load_one(specs[k])[1] for k in ('workshop','animation')}
shared=set(a[0] for a in maps['workshop'].values())&set(a[0] for a in maps['animation'].values())
assert len(shared)==4
observed=collections.defaultdict(list)
for p in (project/'Assets').rglob('*.meta'):
 if p.is_file() and not p.is_symlink():
  raw=V.read(p,project)
  gs=V.GUID.findall(raw)
  if len(gs)==1:
   g=gs[0].decode()
   if g in shared:
    rel=p.relative_to(project).as_posix()
    asset=p.with_suffix('')
    observed[g].append(dict(path=rel[:-5],meta_sha256=V.sha(raw),exists=asset.exists(),
                            source_sha256=V.sha(V.read(asset,project)) if asset.is_file() else None))
rows=[]
for g in sorted(shared):
 a=next(p for p,x in maps['workshop'].items() if x[0]==g)
 b=next(p for p,x in maps['animation'].items() if x[0]==g)
 rows.append(dict(guid=g,workshop_expected=a,animation_expected=b,actual=sorted(observed[g],key=lambda x:x['path'])))
# Check both full roots, including native exact source. Do not equate any
# importer exit status with successful coexistence.
results={}
for k in ('workshop','animation'):
 try:
  files,assets=C.load_one(specs[k]);V.check_buyer(project,specs[k]['root'],files,assets,work=V.PRIVATE)
  results[k]='EXACT'
 except (OSError,ValueError) as e:
  results[k]='NOT_EXACT: '+str(e)
out=dict(phase=phase,archive_identity_conflicts=4,observations=rows,exact_roots=results,
         interpretation='Disposable negative import only. Both exact root inventories cannot coexist with four globally shared GUIDs. No repair or production project changed.')
with (d/'conflict'/('identity-'+phase+'.json')).open('x') as f:json.dump(out,f,indent=2);f.write('\n')
print(json.dumps(out))
