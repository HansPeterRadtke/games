from pathlib import Path
import re,hashlib,yaml
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/'unity/tools/release/particle_lifecycle_contract'
V=Q/'Assets/HPRParticleLifecycleContract'
def test_particle_lifecycle_vendor_meta_and_exact_original_fixtures():
    ids=[]
    for p in (V,*V.rglob('*')):
        if p.suffix=='.meta':continue
        m=re.search(r'^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m[1])
    assert len(ids)==len(set(ids))==11
    expected={'FiniteReference':'d8e79cf979c838813f29a2579d1a802f195bf76f83030b29b7a508c1cc9092a6',
              'MixedLifecycle':'2410ebf39f6452a03a7a99933b6bd8445dfd043c8938480b3b922d1106f0ad36'}
    for n,h in expected.items():
        p=V/'Samples'/(n+'.prefab')
        assert hashlib.sha256(p.read_bytes()).hexdigest()==h
        types=re.findall(r'^--- !u!(\d+) &-?\d+',p.read_text(),re.M)
        assert set(types)=={'1','4','198','199'}
        assert types.count('198')==types.count('199')==(5 if n=='MixedLifecycle' else 2)
        assert not re.search(r'(?m)^  m_Script:',p.read_text())
        parts=re.split(r'^--- !u!(\d+) &(-?\d+)\s*\n',p.read_text(),flags=re.M)
        for i in range(1,len(parts),3):
            if parts[i]=='199':
                a=yaml.safe_load(parts[i+2])['ParticleSystemRenderer']
                assert a['m_Enabled']==0
    assert 'private evaluation 0.1.0' in (V/'README.md').read_text()
def test_particle_lifecycle_public_api_bounded_read_only_contract():
    c=(V/'Editor/ParticleLifecycleContract.cs').read_text()
    for x in ('GetComponentsInChildren<ParticleSystem>(true)','PrefabAssetType.Regular',
              'TryGetGUIDAndLocalFileIdentifier','IsPartOfPrefabInstance','MaxEmitters=512','MaxEdges=2048',
              'GetSubEmitterSystem(i)','GetSubEmitterEmitProbability(i)','GetSubEmitterType(i)',
              'LOOP_REQUIRES_EXPLICIT_STOP','DESTROY_CONFLICTS_WITH_REUSE','ROOT_CALLBACK_NOT_CONFIGURED',
              'NON_BIRTH_EVENT_BURST_REVIEW','if(row.enabledHierarchy)','FileMode.CreateNew',
              'JsonUtility.ToJson(fresh,true)!=json','EditorApplication.isPlayingOrWillChangePlaymode'):
        assert x in c
    for x in ('.Simulate(','.Play(','.Stop(','.Clear(','.AddSubEmitter(','.SetSubEmitter',
              'SaveAsPrefabAsset(', 'LoadPrefabContents(', 'SaveAssets(', 'SetDirty(', 'DestroyImmediate(',
              'AssetDatabase.ImportAsset(', 'AssetDatabase.CreateAsset(', 'UnityWebRequest','Process.Start('):
        assert x not in c
def test_particle_lifecycle_window_has_distinct_scopes_and_invalidates_old_report():
    c=(V/'Editor/ParticleLifecycleWindow.cs').read_text()
    for x in ('EditorApplication.playModeStateChanged+=PlayChanged','EditorApplication.playModeStateChanged-=PlayChanged',
              'report=null;stale=false;page=0','if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}',
              'stale||busy||r.incomplete','Sub-emitter references','Show flagged entries only','Take(16)'):
        assert x in c
    d=(V/'README.md').read_text()
    assert 'not a measured completion time' in d and 'does not inspect or execute user scripts' in d
