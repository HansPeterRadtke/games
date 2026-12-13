"""Verify repeated native fast play against independently GLB-checked exact poses."""
import argparse, pathlib, hashlib, json, math
p=argparse.ArgumentParser()
p.add_argument('native',type=pathlib.Path);p.add_argument('independent',type=pathlib.Path);p.add_argument('runtime',type=pathlib.Path);p.add_argument('output',type=pathlib.Path)
a=p.parse_args()
raw=a.native.read_bytes();evidence=json.loads(a.independent.read_text());native=json.loads(raw);runtime=json.loads(a.runtime.read_text())
assert evidence['result']=='PASS' and evidence['native_sha256']==hashlib.sha256(raw).hexdigest()
assert native['unity']==runtime['unity'] and runtime['clips']==len(native['clips'])==5
assert runtime['missingMaterials']==runtime['unsupportedShaders']==0 and runtime['renderers']==504 and runtime['materials']==8
source_names={r['name'] for r in native['rest'] if r['path']};assert len(source_names)==559
def index(nodes):
 found={r['name']:r for r in nodes if r['name'] in source_names}
 assert len(found)==len(source_names) and len(nodes)==len(source_names)+1
 return found
def vec(o,k):return [o[x] for x in k]
def distance(a,b):return math.sqrt(sum((x-y)**2 for x,y in zip(a,b)))
def angle(a,b):return math.degrees(2*math.acos(min(1,abs(sum(x*y for x,y in zip(a,b))/math.sqrt(sum(x*x for x in a)*sum(y*y for y in b))))))
refs={c['name']:c['samples'] for c in native['clips']}
maximum={'position':0,'rotation':0,'scale':0};fail=[];counts=[];cycles=runtime['cycles']
assert len(cycles)==6
for i,cycle in enumerate(cycles,1):
 assert cycle['number']==cycle['enteredCount']==cycle['returnedCount']==i and cycle['staticDomainPreserved']
 assert cycle['flags']==(1 if i<=3 else 3)
 poses=cycle['poses'];assert len(poses)==6 and len({x['clip'] for x in poses})==5
 for pose in poses:
  name=pose['clip'];r=min(refs[name],key=lambda q:abs(q['time']-pose['time']));assert abs(r['time']-pose['time'])<.00005
  expected=index(r['nodes']);actual=index(pose['nodes'])
  for n,x in actual.items():
   y=expected[n];assert x['path']==y['path']
   for prop,keys,tol,fn in [('position','xyz',.0002,distance),('scale','xyz',.0002,distance),('rotation','xyzw',.1,angle)]:
    v=fn(vec(x[prop],keys),vec(y[prop],keys));maximum[prop]=max(maximum[prop],v)
    if v>tol:fail.append([i,name,pose['time'],n,prop,v])
 counts.append({'cycle':i,'flags':cycle['flags'],'poses':len(poses),'local_transform_comparisons':len(poses)*len(source_names)*3})
result={'result':'PASS' if not fail else 'FAIL','native_sha256':hashlib.sha256(raw).hexdigest(),'independent_glb_check_sha256':hashlib.sha256(a.independent.read_bytes()).hexdigest(),'runtime_sha256':hashlib.sha256(a.runtime.read_bytes()).hexdigest(),'unity':runtime['unity'],'pipeline':runtime['pipeline'],'cycles':counts,'comparison_count':sum(x['local_transform_comparisons'] for x in counts),'max_error':maximum,'failure_count':len(fail),'failures':fail[:20]}
a.output.write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2));raise SystemExit(bool(fail))
