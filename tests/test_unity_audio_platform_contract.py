from pathlib import Path
import re,subprocess,sys,wave,hashlib,yaml
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/'unity/tools/release/audio_platform_contract'
V=Q/'Assets/HPRAudioPlatformContract'
def test_audio_contract_vendor_identity_and_no_duplicate_paths():
    ids=[]
    for p in (V,*V.rglob('*')):
        if p.suffix=='.meta':continue
        m=re.search(r'^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m[1])
    assert len(ids)==len(set(ids))==12
def test_audio_contract_uses_public_target_translated_settings_and_is_read_only():
    code=(V/'Editor/AudioPlatformContract.cs').read_text()
    for x in ('GetOverrideSampleSettings(target)','ContainsSampleSettingsOverride(target)',
              'BuildTargetGroup','MaxClips=2048','FindAssets("t:AudioClip"',
              'TryGetGUIDAndLocalFileIdentifier','StringComparer.Ordinal',
              'SAMPLE_RATE_MODE','OVERRIDE_SAMPLE_RATE','COMPRESSION_QUALITY',
              'targetOverrideMissing=requireExplicitTarget',
              'FileMode.CreateNew','JsonUtility.ToJson(fresh,true)!=json',
              'EditorApplication.isPlayingOrWillChangePlaymode'):
        assert x in code
    for x in ('SetOverrideSampleSettings(', 'SaveAndReimport(', 'SaveAssets(',
              'AssetDatabase.ImportAsset(', 'AssetDatabase.CreateAsset(',
              'SwitchActiveBuildTarget(', 'EditorUtility.SetDirty(',
              'UnityWebRequest', 'Process.Start('):
        assert x not in code
    assert 'GetOverrideSampleSettings(target)' in code
    assert 'importer.defaultSampleSettings' not in code
def test_audio_contract_window_invalidates_play_policy_and_preserves_filters():
    code=(V/'Editor/AudioPlatformContractWindow.cs').read_text()
    for x in ('EditorApplication.playModeStateChanged+=PlayChanged',
              'EditorApplication.playModeStateChanged-=PlayChanged',
              'report=null;stale=false;page=0',
              'if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}',
              'stale||busy||r.incomplete||EditorApplication.isPlayingOrWillChangePlaymode',
              'onlyDifferences','Filter paths / fields','Take(20)'):
        assert x in code
def test_audio_contract_original_waveforms_and_exact_native_override_fixture(tmp_path):
    p=tmp_path/'generated'
    subprocess.run([sys.executable,'-B',str(Q/'qa/generate_original_sounds.py'),str(p)],check=True,capture_output=True)
    expected={'Click':(6615,{1}), 'Pad':(55125,{1,7}), 'Pulse':(22050,set())}
    for name,(frames,overrides) in expected.items():
        f=V/'Samples'/(name+'.wav')
        assert f.read_bytes()==(p/f.name).read_bytes()
        with wave.open(str(f),'rb') as w:assert (w.getnchannels(),w.getsampwidth(),w.getframerate(),w.getnframes())==(1,2,44100,frames)
        settings=yaml.safe_load(Path(str(f)+'.meta').read_text())['AudioImporter']
        assert settings['defaultSettings']['compressionFormat']==0
        assert settings['defaultSettings']['loadType']==0
        assert set(settings['platformSettingOverrides'])==overrides
        if name=='Pad':
            a=settings['platformSettingOverrides'][7]
            assert (a['loadType'],a['compressionFormat'],a['sampleRateSetting'],a['sampleRateOverride'],a['quality'],a['preloadAudioData'])==(1,1,2,22050,.5,0)
    assert 'private evaluation 0.1.0' in (V/'README.md').read_text()
    assert not list((V/'Samples').rglob('*.cs'))
