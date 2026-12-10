"""Private independent original WAV / serialized importer / native report oracle."""
from pathlib import Path
import hashlib,json,sys,wave,struct
import yaml
from verify_archive import verify, VENDOR
ROOT=VENDOR/'Samples'
FILES={'Click':(6615,{1}), 'Pad':(55125,{1,7}), 'Pulse':(22050,set())}
FIELDS={'loadType':{0:'DecompressOnLoad',1:'CompressedInMemory',2:'Streaming'},
        'sampleRateSetting':{0:'PreserveSampleRate',1:'OptimizeSampleRate',2:'OverrideSampleRate'},
        'compressionFormat':{0:'PCM',1:'Vorbis'}}
def digest(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def settings(d,explicit):
    return {'explicitOverride':explicit,'preloadAudioData':bool(d['preloadAudioData']),
            **{k:options[d[k]] for k,options in FIELDS.items()},
            'quality':float(d['quality']),'sampleRateOverride':d['sampleRateOverride']}
def validate(parent,archive):
    result=verify(archive,parent/'project')
    report=json.loads((parent/'policy-report.json').read_text())
    default=json.loads((parent/'default-report.json').read_text())
    assert json.loads((parent/'policy-export.json').read_text())==report
    assert report['schemaVersion']==1 and not report['incomplete']
    assert (report['baselineTarget'],report['candidateTarget'],report['requireExplicitTarget'])==('Standalone','Android',True)
    assert (report['compared'],report['settingsDiffer'],report['explicitnessDiffers'],report['targetOverrideMissing'])==(3,1,1,2)
    assert report['scopeGuid']==yaml.safe_load((VENDOR/'Samples.meta').read_text())['guid']
    assert set(FILES)=={Path(x['path']).stem for x in report['clips']}
    paths=parent/'project/Assets/HPRAudioPlatformContract/Samples'
    identities=set();rows=[]
    for row in report['clips']:
        name=Path(row['path']).stem;frames,overrides=FILES[name]
        p=paths/(name+'.wav');original=ROOT/p.name
        assert p.read_bytes()==original.read_bytes()
        with wave.open(str(p),'rb') as f:
            assert (f.getnchannels(),f.getsampwidth(),f.getframerate(),f.getnframes())==(1,2,44100,frames)
            x=struct.unpack('<'+'h'*frames,f.readframes(frames));assert max(map(abs,x))<16000 and max(map(abs,x))>1000
            assert x[0]==0 and abs(x[-1])<10
        m=yaml.safe_load(Path(str(p)+'.meta').read_text())
        imp=m['AudioImporter'];assert set(imp['platformSettingOverrides'])==overrides
        assert row['guid']==m['guid'] and row['localId']=='8300000'
        identities.add((row['guid'],row['localId']))
        assert not row['forceToMono'] and not row['ambisonic'] and not row['loadInBackground']
        for field,key in [('baseline',1),('candidate',7)]:
            # For these deliberately PCM source defaults, the native editor
            # returns the same serialized fields even when inherited.
            expect=settings(imp['platformSettingOverrides'].get(key,imp['defaultSettings']),key in overrides)
            assert row[field]==expect,(name,field,row[field],expect)
        assert row['differences']==(['LOAD_TYPE','COMPRESSION_FORMAT','SAMPLE_RATE_MODE','PRELOAD_AUDIO_DATA'] if name=='Pad' else [])
        assert row['targetOverrideMissing']==(name!='Pad')
        rows.append({'name':name,'guid':m['guid'],'wav_sha256':digest(p),'meta_sha256':digest(Path(str(p)+'.meta')),'frames':frames,'explicit_platform_ids':sorted(overrides)})
    assert len(identities)==3
    report_copy=json.loads(json.dumps(report));report_copy['requireExplicitTarget']=False;report_copy['targetOverrideMissing']=0
    for row in report_copy['clips']:row['targetOverrideMissing']=False
    assert report_copy==default
    for target in ('iOS','WebGL'):
        extra=json.loads((parent/(target+'-report.json')).read_text())
        assert not extra['incomplete'] and extra['compared']==3 and extra['candidateTarget']==target
        assert {(x['guid'],x['localId']) for x in extra['clips']}==identities
        assert all(not x['candidate']['explicitOverride'] for x in extra['clips'])
    assert (parent/'result.txt').read_text().strip()=='HPR_AUDIO_NATIVE_PASS '+report['unityVersion']
    return {'editor':report['unityVersion'],'source_audio':rows,'exact_native_findings':1,'explicitness_differences':1,
            'optional_policy_missing':2,'actual_policy_off_result_verified':True,'native_configured_target_observations':4,
            'report_sha256':digest(parent/'policy-report.json'),'archive':result}
if __name__=='__main__':
    base=Path(sys.argv[1]);archive=base/'HPR_Audio_Platform_Contract_0.1.0_PRIVATE.unitypackage'
    rows=[validate(base/('buyer-'+ver),archive) for ver in ('2022.3.22f1','6000.6.8f1')]
    a=json.loads((base/'buyer-2022.3.22f1/policy-report.json').read_text());b=json.loads((base/'buyer-6000.6.8f1/policy-report.json').read_text())
    a.pop('unityVersion');b.pop('unityVersion');assert a==b,'Target settings or clip identity differ across editors'
    print(json.dumps(rows,indent=2))
