"""Read exact source TRS tracks and independently compare native animation curves.
The midpoint arm verifies component curves, not a physical mechanism or a Player.
"""
import argparse, json, pathlib, hashlib, struct, math, collections, bisect
p=argparse.ArgumentParser();p.add_argument('glb',type=pathlib.Path);p.add_argument('native',type=pathlib.Path);p.add_argument('output',type=pathlib.Path);p.add_argument('--sha',required=True);a=p.parse_args()
raw=a.glb.read_bytes();assert hashlib.sha256(raw).hexdigest()==a.sha and raw[:4]==b'glTF';n,typ=struct.unpack_from('<II',raw,12);assert typ==0x4e4f534a;g=json.loads(raw[20:20+n]);data=memoryview(raw)[28+n:]
def acc(i):
 x=g['accessors'][i];v=g['bufferViews'][x['bufferView']];assert x['componentType']==5126 and 'sparse' not in x;size={'SCALAR':1,'VEC3':3,'VEC4':4}[x['type']];stride=v.get('byteStride',size*4);off=v.get('byteOffset',0)+x.get('byteOffset',0);assert off+max(0,x['count']-1)*stride+size*4<=len(data);return [struct.unpack_from('<'+'f'*size,data,off+j*stride) for j in range(x['count'])]
def norm(q):
 d=math.sqrt(sum(x*x for x in q));assert d>0;return tuple(x/d for x in q)
def qangle(q,r):
 q=norm(q);r=norm(r);return math.degrees(2*math.acos(min(1,abs(sum(x*y for x,y in zip(q,r))))))
def slerp(q,r,t):
 q=norm(q);r=norm(r);dot=sum(x*y for x,y in zip(q,r))
 if dot<0:r=tuple(-x for x in r);dot=-dot
 dot=min(1,dot)
 if dot>.9995:return norm(tuple((1-t)*x+t*y for x,y in zip(q,r)))
 z=math.acos(dot);d=math.sin(z);return tuple((math.sin((1-t)*z)*x+math.sin(t*z)*y)/d for x,y in zip(q,r))
def convert(prop,x):
 return (-x[0],x[1],x[2]) if prop=='translation' else (x[0],-x[1],-x[2],x[3]) if prop=='rotation' else tuple(x)
def err(prop,x,y):return qangle(x,y) if prop=='rotation' else math.sqrt(sum((a-b)**2 for a,b in zip(x,y)))
native=json.loads(a.native.read_text());nc={c['name']:c for c in native['clips']};assert set(nc)=={c['name'] for c in g['animations']}
names=[x['name'] for x in g['nodes']];assert len(names)==len(set(names))
counts=collections.Counter();maxima=collections.defaultdict(float);bad=[];mid_diagnostics=[];initial_extra=0
for clip in g['animations']:
 c=nc[clip['name']];groups={}
 for curve in c['curves']:
  prop=curve['property'].lower();kind='translation' if 'localposition' in prop else 'rotation' if 'localrotation' in prop else 'scale' if 'localscale' in prop else None
  assert kind and curve['path'];k=(curve['path'].rsplit('/',1)[-1],kind);axis=prop.rsplit('.',1)[-1];assert axis in ('x','y','z','w');assert axis not in groups.setdefault(k,{});groups[k][axis]=curve
 expected=set()
 for ch in clip['channels']:
  s=clip['samplers'][ch['sampler']];prop=ch['target']['path'];assert prop in ('translation','rotation','scale') and s.get('interpolation','LINEAR')=='LINEAR';key=(names[ch['target']['node']],prop);expected.add(key)
  ts=[x[0] for x in acc(s['input'])];vs=[convert(prop,x) for x in acc(s['output'])];curves=groups[key];axes='xyzw' if prop=='rotation' else 'xyz';assert set(curves)==set(axes)
  cs=[curves[x] for x in axes];nts=cs[0]['times'];assert all(x['times']==nts and x['midTimes']==cs[0]['midTimes'] for x in cs);assert len(nts)==len(ts)+1 and abs(nts[0])<1e-7;initial_extra+=1
  assert all(abs(x-y)<.00005 for x,y in zip(nts[1:],ts)) and len(vs)==len(ts)
  for i,w in enumerate(vs,1):
   observed=tuple(x['values'][i] for x in cs);e=err(prop,observed,w);counts['source_key_values']+=1;maxima['key_'+prop]=max(maxima['key_'+prop],e)
   if e>(.1 if prop=='rotation' else .0002):bad.append((clip['name'],key,i,e))
  for i in range(len(ts)-1):
   t=cs[0]['midTimes'][i+1];frac=(t-ts[i])/(ts[i+1]-ts[i]);assert 0<=frac<=1
   w=slerp(vs[i],vs[i+1],frac) if prop=='rotation' else tuple((1-frac)*x+frac*y for x,y in zip(vs[i],vs[i+1]));observed=tuple(x['midValues'][i+1] for x in cs);e=err(prop,observed,w);counts['component_curve_midpoints']+=1;maxima['mid_'+prop]=max(maxima['mid_'+prop],e)
   if e>(.5 if prop=='rotation' else .0002):mid_diagnostics.append((clip['name'],key,i,e))
 assert set(groups)==expected
out={'result':'PASS' if not bad else 'FAIL','source_sha256':a.sha,'native_sha256':hashlib.sha256(a.native.read_bytes()).hexdigest(),'unity':native['unity'],'source_track_count':initial_extra,'inserted_zero_keys_per_track':1,'counts':dict(counts),'max_error':dict(maxima),'source_key_failures':bad[:20],'source_key_failure_count':len(bad),'midpoint_diagnostic_count':len(mid_diagnostics),'midpoint_diagnostics':mid_diagnostics[:10],'midpoint_scope':'Independent SLERP/linear expected values versus native component-curve Evaluate; not actual Animator playback for every midpoint.'}
a.output.write_text(json.dumps(out,indent=2)+'\n');print(json.dumps(out,indent=2));raise SystemExit(bool(bad))
