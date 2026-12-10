"""Independent native prefab serialization, identity and report oracle."""
from pathlib import Path
import json,re,sys,hashlib,yaml
from verify_archive import verify,VENDOR
ROOT=VENDOR/'Samples'
STOP={0:'None',1:'Disable',2:'Destroy',3:'Callback'}
CULL={0:'Automatic',1:'PauseAndCatchup',2:'Pause',3:'AlwaysSimulate'}
RING={0:'Disabled',1:'PauseUntilReplaced',2:'LoopUntilReplaced'}
EXPECTED={
 'MixedLifecycle':{'MixedLifecycle':['ROOT_CALLBACK_NOT_CONFIGURED'],'LoopChild':['LOOP_REQUIRES_EXPLICIT_STOP','RETAINED_PARTICLES_REVIEW','OFFSCREEN_PAUSE_REVIEW'],
                   'DestroyChild':['DESTROY_CONFLICTS_WITH_REUSE'],'InactiveChild':[],'NoBurstChild':[]},
 'FiniteReference':{'FiniteReference':[],'DeathBurst':[]}
}
def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def documents(path):
    parts=re.split(r'^--- !u!(\d+) &(-?\d+)\s*\n',path.read_text(),flags=re.M)
    assert len(parts)%3==1
    d={}
    for i in range(1,len(parts),3):
        tag,ident,body=parts[i:i+3];assert ident not in d
        d[ident]=(int(tag),next(iter(yaml.safe_load(body).values())))
    return d
def validate(b,name,report,policies):
    path=b/'project/Assets/HPRParticleLifecycleContract/Samples'/(name+'.prefab')
    assert path.read_bytes()==(ROOT/path.name).read_bytes()
    d=documents(path)
    objects={i:x for i,(tag,x) in d.items() if tag==1}
    transforms={i:x for i,(tag,x) in d.items() if tag==4}
    ps={i:x for i,(tag,x) in d.items() if tag==198}
    # Each shipped fixture consists only of native object, transform, particle
    # and renderer records. No runtime script or nonlocal object references.
    assert set(tag for tag,_ in d.values())=={1,4,198,199}
    assert len(objects)==len(ps)==len(transforms)==len(EXPECTED[name])
    assert report['prefabGuid']==yaml.safe_load(Path(str(path)+'.meta').read_text())['guid']
    assert report['rootId'] in objects and objects[report['rootId']]['m_Name']==name
    assert not report['incomplete'] and report['rootFindings']==[]
    assert (report['naturalFinish'],report['preserveObjects'],report['rootCallback'])==(policies,policies,policies)
    assert set(ps)=={r['localId'] for r in report['emitters']}
    assert report['activeEmitters']==sum(x['m_IsActive'] for x in objects.values())
    assert report['emitterCount']==len(ps)
    by_id={r['localId']:r for r in report['emitters']}
    edges=[]
    for i,x in ps.items():
        row=by_id[i];objid=str(x['m_GameObject']['fileID']);o=objects[objid];n=o['m_Name']
        assert row['root']==(objid==report['rootId'])
        assert row['path'].split('/')[-1].startswith(n+'[')
        assert row['enabledHierarchy']==bool(o['m_IsActive'])
        assert row['stopAction']==STOP[x['stopAction']] and row['cullingMode']==CULL[x['cullingMode']] and row['ringBufferMode']==RING[x['ringBufferMode']]
        for field,y in [('loop','looping'),('playOnAwake','playOnAwake'),('useUnscaledTime','useUnscaledTime')]:
            assert row[field]==bool(x[y])
        assert row['duration']==x['lengthInSec'] and row['simulationSpeed']==x['simulationSpeed']
        assert row['maxParticles']==x['InitialModule']['maxNumParticles']
        assert row['burstCount']==x['EmissionModule']['m_BurstCount']
        assert row['emissionEnabled']==bool(x['EmissionModule']['enabled'])
        sub=x['SubModule']
        assert row['subEmittersEnabled']==bool(sub['enabled'])
        assert row['findings']==(EXPECTED[name][n] if policies else [])
        if sub['enabled']:
            for j,entry in enumerate(sub['subEmitters']):
                target=str(entry['emitter']['fileID']);assert target in ps
                assert entry['type']==2 and entry['emitProbability']==1
                edges.append((i,j,target))
        else:
            assert all(y['emitter']['fileID']==0 for y in sub['subEmitters'])
    assert len(edges)==report['edgeCount']==len(report['edges'])==1
    e=report['edges'][0];src,index,tgt=edges[0]
    assert (e['sourceId'],e['index'],e['targetId'])==(src,index,tgt)
    assert e['sourcePath']==by_id[src]['path'] and e['targetPath']==by_id[tgt]['path']
    assert e['moduleEnabled'] and e['eventType']=='Death' and e['probability']==1 and e['scope']=='Inside selected prefab'
    assert e['findings']==(['NON_BIRTH_EVENT_BURST_REVIEW'] if name=='MixedLifecycle' else [])
    assert report['flaggedEmitters']==sum(bool(r['findings']) for r in report['emitters'])
    assert report['flaggedEdges']==sum(bool(r['findings']) for r in report['edges'])
    return dict(prefab=name,sha256=sha(path),guid=report['prefabGuid'],root=report['rootId'],emitter_ids=sorted(ps),active=report['activeEmitters'],flagged=report['flaggedEmitters'],edges=report['flaggedEdges'])
def main(base):
    archive=base/'HPR_Particle_Lifecycle_Contract_0.1.0_PRIVATE.unitypackage'
    rows=[];normalized=[]
    for v in ('2022.3.22f1','6000.6.8f1'):
        b=base/('buyer-'+v);a=verify(archive,b/'project')
        reports=[]
        for file,name,policy in [('mixed-report','MixedLifecycle',True),('finite-report','FiniteReference',True),('policy-off-report','MixedLifecycle',False)]:
            r=json.loads((b/(file+'.json')).read_text());assert r['unityVersion']==v
            reports.append(validate(b,name,r,policy))
            if file=='mixed-report':assert json.loads((b/'mixed-export.json').read_text())==r
        normalized.append(reports)
        assert (b/'result.txt').read_text().strip()=='HPR_PARTICLE_NATIVE_PASS '+v
        rows.append(dict(editor=v,archive=a,reports=reports))
    assert normalized[0]==normalized[1]
    print(json.dumps(rows,indent=2))
if __name__=='__main__':main(Path(sys.argv[1]))
