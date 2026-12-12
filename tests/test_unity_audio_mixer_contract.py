"""Source and saved fixture invariants; actual native acceptance in private receipts."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "unity/tools/release/audio_mixer_contract"
BUYER = BASE / "Assets/HPRAudioMixerContract"
SOURCE = BUYER / "Editor/HprAudioMixerContract.cs"

def test_exact_private_asset_membership_and_guid_uniqueness():
    all_paths = [BUYER, *BUYER.rglob("*")]
    objects = [p for p in all_paths if not p.name.endswith(".meta")]
    assert len(objects) == 14
    assert len([p for p in all_paths if p.is_file()]) + 1 == 22
    guids = []
    for p in objects:
        meta = Path(str(p) + ".meta")
        assert meta.is_file()
        guids.append(re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text()).group(1))
    assert len(set(guids)) == 14
    assert "private evaluation" in (BUYER / "LICENSE.md").read_text().lower()
    assert "ChatGPT" in (BUYER / "ThirdPartyNotices.md").read_text()
    assert not any("Qa" in p.name for p in objects)

def test_public_native_api_and_fail_closed_identity():
    s = SOURCE.read_text()
    for token in ("AssetDatabase.IsMainAsset(mixer)", "AssetDatabase.TryGetGUIDAndLocalFileIdentifier",
                  "AssetDatabase.GUIDToAssetPath(guid)!=path", "AssetDatabase.LoadMainAssetAtPath(path)!=mixer",
                  "AssetDatabase.LoadAllAssetsAtPath(path)", "EditorUtility.IsDirty(x)",
                  "AssetDatabase.GetAssetDependencyHash(path)", "Equal(Identify(mixers[i]),identities[i])",
                  "mixers[i].GetFloat(name,out _)", "report.findings.Clear()", "report.mixers.Clear()"):
        assert token in s
    for forbidden in ("SetFloat(", "ClearFloat(", "SaveAssets(", "ImportAsset(", "CreateAsset(",
                      "MoveAsset(", "ApplyModifiedProperties(", "System.Reflection", "System.IO", "/data/"):
        assert forbidden not in s

def test_literal_bounded_name_matrix_and_current_copy():
    s = SOURCE.read_text()
    for token in ("MaxMixers = 8, MaxNames = 64, MaxNameLength = 256", "StringComparer.Ordinal",
                  "string.IsNullOrWhiteSpace(x)", "x.Any(char.IsControl)", "names.Length",
                  "A mixer is selected more than once", "cancel(done,total)",
                  "ALL_REQUIRED_NAMES_PRESENT", "MISSING_REQUIRED_NAMES",
                  "var fresh=Inspect(mixers,requirements)", "JsonUtility.ToJson(fresh)!=JsonUtility.ToJson(snapshot)"):
        assert token in s
    copy = s.split("public static bool TryCopy(", 1)[1].split("internal sealed class", 1)[0]
    assert copy.index("json=null") < copy.index("Inspect(mixers,requirements)") < copy.index("json=JsonUtility.ToJson(fresh,true)")
    assert "missingOnly" not in copy
    assert "new EditorGUI.DisabledScope(stale)" in s
    assert "playModeStateChanged+=PlayChanged" in s

def test_real_saved_mixers_and_scene_references():
    ex = BUYER / "Examples"
    a, b = ex / "Mixers/Current.mixer", ex / "Mixers/Legacy.mixer"
    for p, name in [(a, "MasterVolume"), (b, "MasterVol")]:
        s = p.read_text()
        assert "AudioMixerController:" in s and "AudioMixerGroupController:" in s
        assert re.search(r"(?m)^    name: " + name + "$", s)
    scene = (ex / "Scenes/MixerContractPractice.unity").read_text()
    script = ex / "Scripts/HprMixerPractice.cs"
    for p in (a, b, script):
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", Path(str(p)+".meta").read_text()).group(1)
        assert "guid: " + guid in scene
    assert "currentMixer:" in scene and "legacyMixer:" in scene
    assert "m_Name: Practice Camera" in scene
    assert "currentMixer.GetFloat(RequiredName,out _)" in script.read_text()
    assert "SetFloat(" not in script.read_text()
    assert "UnityEditor" not in script.read_text()

def test_private_native_and_graphical_qa_has_independent_oracles():
    qa = (BASE / "qa/HprMixerContractQa.cs").read_text()
    for token in ("row independently matches native lookup", "literal leading trailing spaces",
                  "dirty native sub-asset refused", "actual renamed copy now matches",
                  "changed path refuses old snapshot even with same GUID",
                  "all saved project assets, package locks and audio settings unchanged by inspection",
                  "HPR_MIXER_NATIVE_PASS", "HPR_MIXER_REOPEN_PASS"):
        assert token in qa
    g = (BASE / "qa/HprMixerGuiQa.cs").read_text()
    assert "action-time fresh scan refused actual moved identity" in g
    assert "HPR_MIXER_GUI_PASS" in g
    play = (BASE / "qa/HprMixerPlayQa.cs").read_text()
    assert "actual native runtime lookup values" in play
    assert "Editor review refuses actual Play Mode" in play
    assert "HPR_MIXER_PLAY_PASS" in play
