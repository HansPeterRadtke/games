from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/'unity/tools/release/sprite_theme_contract'
V=Q/'Assets/HPRSpriteThemeContract'
def test_sprite_theme_exact_vendor_identity():
    ids=[]
    for p in (V,*V.rglob('*')):
        if p.suffix=='.meta':continue
        m=re.search(r'^guid: ([a-f0-9]{32})$',Path(str(p)+'.meta').read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m[1])
    assert len(ids)==len(set(ids))==7
def test_sprite_theme_is_read_only_bounded_and_exact_names():
    s=(V/'Editor/SpriteThemeContract.cs').read_text()
    for x in ('StringComparer.Ordinal','TryGetGUIDAndLocalFileIdentifier','GetPackables()','atlas.isVariant','LoadAllAssetsAtPath','AMBIGUOUS_NAME','CASE_ONLY_HINT','LAYOUT_METADATA_DIFFERS','FileMode.CreateNew','JsonUtility.ToJson(fresh,true)!=json','MaxSources = 4096','No imported source sprites found'):
        assert x in s
    for x in ('SaveAndReimport(', 'SaveAssets(', 'AssetDatabase.ImportAsset(', 'AssetDatabase.CreateAsset(', 'PackAtlases(', 'ApplyModifiedProperties(', 'SetDirty(', 'DestroyImmediate('):
        assert x not in s
def test_sprite_theme_window_clears_on_play_and_refuses_incomplete_export():
    s=(V/'Editor/SpriteThemeContractWindow.cs').read_text()
    assert 'EditorApplication.playModeStateChanged+=PlayChanged' in s
    assert 'EditorApplication.playModeStateChanged-=PlayChanged' in s
    assert 'report=null;stale=false;page=0' in s
    assert 'stale||r.incomplete||busy||EditorApplication.isPlayingOrWillChangePlaymode' in s
