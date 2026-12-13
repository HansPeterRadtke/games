"""Verify actual Play Mode observations against separately GLB-checked native poses."""
import argparse, pathlib, hashlib, json, math, collections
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
maximum={'position':0,'rotation':0,'scale':0};fail=[];counts=collections.Counter()
for pose in runtime['poses']:
 name=pose['clip'];r=min(refs[name],key=lambda q:abs(q['time']-pose['time']));assert abs(r['time']-pose['time'])<.00005
 expected=index(r['nodes']);actual=index(pose['nodes']);counts[name]+=1
 for n,x in actual.items():
  y=expected[n]
  assert x['path']==y['path']
  for prop,keys,tol,fn in [('position','xyz',.0002,distance),('scale','xyz',.0002,distance),('rotation','xyzw',.1,angle)]:
   v=fn(vec(x[prop],keys),vec(y[prop],keys));maximum[prop]=max(maximum[prop],v)
   if v>tol:fail.append([name,pose['time'],n,prop,v])
assert sum(counts.values())==14 and len(counts)==5 and min(counts.values())>=2
result={'result':'PASS' if not fail else 'FAIL','native_sha256':hashlib.sha256(raw).hexdigest(),'independent_glb_check_sha256':hashlib.sha256(a.independent.read_bytes()).hexdigest(),'runtime_sha256':hashlib.sha256(a.runtime.read_bytes()).hexdigest(),'pipeline':runtime['pipeline'],'clip_sample_counts':dict(counts),'pose_count':sum(counts.values()),'source_nodes':len(source_names),'local_transform_comparisons':sum(counts.values())*len(source_names)*3,'max_error':maximum,'failures':fail[:20],'failure_count':len(fail),'materials':runtime['materials'],'shaders':runtime['shaders'],'missing_materials':runtime['missingMaterials'],'unsupported_shaders':runtime['unsupportedShaders']}
a.output.write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2));raise SystemExit(bool(fail))
