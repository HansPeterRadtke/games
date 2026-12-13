"""Independent, bounded exact-key readback of a rigid glTF scene and Unity samples.
No engine imports or product source modifications. Only TRS + LINEAR/STEP supported.
"""
import argparse, hashlib, json, math, pathlib, struct, collections
p=argparse.ArgumentParser()
p.add_argument('glb',type=pathlib.Path);p.add_argument('native',type=pathlib.Path);p.add_argument('result',type=pathlib.Path);p.add_argument('--sha',required=True)
a=p.parse_args()
raw=a.glb.read_bytes();assert hashlib.sha256(raw).hexdigest()==a.sha
assert raw[:4]==b'glTF' and struct.unpack_from('<I',raw,4)[0]==2 and struct.unpack_from('<I',raw,8)[0]==len(raw)
n,t=struct.unpack_from('<II',raw,12);assert t==0x4e4f534a
g=json.loads(raw[20:20+n]);bn,bt=struct.unpack_from('<II',raw,20+n);assert bt==0x004e4942 and 28+n+bn==len(raw)
binary=memoryview(raw)[28+n:]
def acc(i):
 x=g['accessors'][i];v=g['bufferViews'][x['bufferView']];assert 'sparse' not in x and v.get('buffer',0)==0 and x['componentType']==5126
 k={'SCALAR':1,'VEC3':3,'VEC4':4}[x['type']];size=k*4;stride=v.get('byteStride',size);off=v.get('byteOffset',0)+x.get('byteOffset',0)
 assert stride>=size and off>=0 and off+max(0,x['count']-1)*stride+size<=len(binary)
 return [struct.unpack_from('<'+'f'*k,binary,off+j*stride) for j in range(x['count'])]
def v3(x):return tuple(float(x[c]) for c in ('x','y','z'))
def q4(x):return tuple(float(x[c]) for c in ('x','y','z','w'))
def dist(x,y):return math.sqrt(sum((a-b)**2 for a,b in zip(x,y)))
def angle(x,y):
 lx=math.sqrt(sum(v*v for v in x));ly=math.sqrt(sum(v*v for v in y));assert lx>0 and ly>0
 dot=abs(sum(a*b for a,b in zip(x,y))/(lx*ly));return math.degrees(2*math.acos(min(1,dot)))
# Reflect across X to convert glTF right-handed coordinates to Unity left-handed.
def convert(prop,x):
 if prop=='translation':return (-x[0],x[1],x[2])
 if prop=='rotation':return (x[0],-x[1],-x[2],x[3])
 assert prop=='scale';return tuple(x)
nodes=g['nodes']; names=[n['name'] for n in nodes];assert len(names)==len(set(names))
assert all('matrix' not in n for n in nodes)
parents={c:i for i,x in enumerate(nodes) for c in x.get('children',[])}
roots=set(g['scenes'][g.get('scene',0)]['nodes'])
assert set(range(len(nodes)))-set(parents)==roots
props=('translation','rotation','scale')
defaults={'translation':(0,0,0),'rotation':(0,0,0,1),'scale':(1,1,1)}
rest={(name,prop):convert(prop,node.get(prop,defaults[prop])) for name,node in zip(names,nodes) for prop in props}
def pose_index(rows):
 out={}
 for r in rows:
  if r['name'] in names:
   assert r['name'] not in out
   out[r['name']]=r
 assert set(out)==set(names),(len(out),len(names),sorted(set(names)-set(out))[:15])
 return out
def actual(r,prop):return q4(r['rotation']) if prop=='rotation' else v3(r['position' if prop=='translation' else 'scale'])
def val(rows,key):return actual(rows[key[0]],key[1])
def error(prop,x,y):return angle(x,y) if prop=='rotation' else dist(x,y)
tol={'translation':.0002,'rotation':.1,'scale':.0002}
report=json.loads(a.native.read_text());fail=[];maxerr={};count=collections.Counter();details=[]
def check(ok,reason):
 if not ok:fail.append(reason)
def compare(stage,rows,expected):
 maxima={k:0.0 for k in props};bad=[]
 for key,target in expected.items():
  prop=key[1];e=error(prop,val(rows,key),target);count[stage]+=1;maxima[prop]=max(maxima[prop],e)
  if e>tol[prop]:bad.append((key,e))
 maxerr[stage]={k:max(maxerr.get(stage,{}).get(k,0),v) for k,v in maxima.items()}
 if bad:fail.append([stage,'pose mismatches',len(bad),sorted(bad,key=lambda x:-x[1])[:10]])
 return maxima
idx=pose_index(report['rest'])
for i,n in enumerate(nodes):
 if i in parents:check(idx[names[i]]['parent']==names[parents[i]],['parent',names[i],idx[names[i]]['parent'],names[parents[i]]])
compare('rest',idx,rest)
# Verify exact logical node/property curve targets, not just clip names.
native={c['name']:c for c in report['clips']};check(len(native)==len(g['animations']),'clip count')
check(report['packageVersion']=='6.21.0','exact glTFast version')
check(report['missingMaterials']==0,'missing materials')
# Headless shader support not a graphical acceptance criterion.
source_triangles=sum((g['accessors'][pr['indices']]['count'] if 'indices' in pr else g['accessors'][pr['attributes']['POSITION']]['count'])//3 for n in nodes if 'mesh' in n for pr in g['meshes'][n['mesh']]['primitives'] if pr.get('mode',4)==4)
check(report['triangles']==source_triangles,['triangles',report['triangles'],source_triangles])
for animation in g['animations']:
 c=native[animation['name']];expected={}
 for ch in animation['channels']:
  s=animation['samplers'][ch['sampler']];prop=ch['target']['path'];assert prop in props and s.get('interpolation','LINEAR') in ('LINEAR','STEP');k=(names[ch['target']['node']],prop)
  ts=[v[0] for v in acc(s['input'])];vs=[convert(prop,x) for x in acc(s['output'])];assert len(ts)==len(vs)
  assert k not in expected;expected[k]=(ts,vs)
 path_to_node={r['path']:r['name'] for r in report['rest']}
 targets=set();other=[]
 for b in c['bindings']:
  prop=b['property'].lower()
  q='translation' if 'localposition' in prop else 'rotation' if ('localrotation' in prop or 'localeuler' in prop) else 'scale' if 'localscale' in prop else None
  if q is None or b['path'] not in path_to_node:other.append(b);continue
  targets.add((path_to_node[b['path']],q))
 check(targets==set(expected),['curve targets',c['name'],sorted(targets-set(expected)),sorted(set(expected)-targets),other[:3]])
 check(not other,['unexpected curve bindings',c['name'],other[:5]])
 expected_len=max(ts[-1] for ts,_ in expected.values());check(abs(c['length']-expected_len)<.0002,['length',c['name'],c['length'],expected_len])
 check(len(c['samples'])==7 and len(c['playables'])==7,['sample count',c['name'],len(c['samples']),len(c['playables'])])
 for stage in ('samples','playables'):
  for sample in c[stage]:
   t=sample['time'];rows=pose_index(sample['nodes']);want=dict(rest)
   for k,(ts,vs) in expected.items():
    i=min(range(len(ts)),key=lambda i:abs(ts[i]-t));assert abs(ts[i]-t)<.00005,(c['name'],t,ts[i])
    want[k]=vs[i]
   compare(stage,rows,want)
 details.append({'name':c['name'],'source_targets':len(expected),'native_targets':len(targets),'curve_bindings':len(c['bindings']),'length':c['length'],'samples':len(c['samples']),'playables':len(c['playables'])})
result={'glb_sha256':a.sha,'native_sha256':hashlib.sha256(a.native.read_bytes()).hexdigest(),'unity':report['unity'],'importer':report['importer'],'package_version':report['packageVersion'],'pipeline':report['pipeline'],'source_nodes':len(nodes),'native_nodes':len(report['rest']),'source_triangles':source_triangles,'native_triangles':report['triangles'],'renderers':report['renderers'],'materials':report['materials'],'missing_materials':report['missingMaterials'],'headless_shader_support_observation':report['unsupportedShaders'],'bounds_size':report['boundsSize'],'clips':details,'comparison_counts':dict(count),'max_error':maxerr,'tolerances':tol,'failures':fail,'result':'PASS' if not fail else 'FAIL'}
a.result.write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2));raise SystemExit(bool(fail))
