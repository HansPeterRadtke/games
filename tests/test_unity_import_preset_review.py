"""Private source invariants; actual native results belong to producer receipts."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "unity/tools/release/import_preset_review"
BUYER = BASE / "Assets/HPRImportPresetReview"
SRC = BUYER / "Editor/HprImportPresetReview.cs"

def test_buyer_metadata_scope_and_private_rights():
    paths = [BUYER, *BUYER.rglob("*")]
    actual = [p for p in paths if not p.name.endswith(".meta")]
    assert len(actual) == 16
    guids = set()
    for p in actual:
        meta = Path(str(p) + ".meta")
        assert meta.is_file()
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text()).group(1)
        assert guid not in guids
        guids.add(guid)
    assert len([p for p in paths if p.is_file()]) + 1 == 25
    assert {p.name for p in BUYER.iterdir() if p.is_file() and p.suffix != ".meta"} == {
        "README.md", "LICENSE.md", "ThirdPartyNotices.md"}
    assert "private evaluation" in (BUYER / "LICENSE.md").read_text().lower()
    assert "ChatGPT" in (BUYER / "ThirdPartyNotices.md").read_text()
    assert not any("Qa" in p.name for p in actual)

def test_native_matching_order_and_read_only_scalar_boundary():
    s = SRC.read_text()
    for token in ("Preset.GetDefaultPresetsForObject(importer)", "preset.excludedProperties",
                  "preset.PropertyModifications", "Excluded(mod.propertyPath, exclusions)",
                  "expected[mod.propertyPath]", "SerializedPropertyType.Boolean",
                  "SerializedPropertyType.Integer", "SerializedPropertyType.Enum",
                  'modification.propertyPath.Contains(".Array.")', "modification.objectReference != null",
                  "NO_MATCHED_DEFAULTS", "NO_COMPARABLE_FIELDS", "MATCHED_SCALARS_ONLY",
                  "report.unexaminedFields++", "report.differences.Clear()", "MaxTextures = 5000"):
        assert token in s
    for forbidden in ("preset.ApplyTo(", "SetDefaultPresetsForType(", "SaveAndReimport(",
                      "AssetDatabase.ImportAsset(", "AssetDatabase.SaveAssets(", "AssetDatabase.CreateAsset(",
                      "ApplyModifiedProperties(", "EditorUserBuildSettings.SwitchActiveBuildTarget(",
                      "File.Write", "UnityWebRequest", "/data/"):
        assert forbidden not in s
    guide = (BUYER / "README.md").read_text()
    for token in ("Differences", "non-array Boolean", "Platform arrays", "does not", "No commercial distribution"):
        assert token.lower() in guide.lower()

def test_stale_results_cancel_and_private_native_witness():
    s = SRC.read_text()
    for token in ("EditorApplication.projectChanged += Invalidate",
                  "EditorApplication.playModeStateChanged += PlayChanged",
                  "EditorApplication.isPlayingOrWillChangePlaymode",
                  "DisplayCancelableProgressBar", "ClearProgressBar",
                  "new EditorGUI.DisabledScope(stale)", "PageSize = 40"):
        assert token in s
    q = (BASE / "qa/HprImportPresetQa.cs").read_text()
    for token in ("native default preset registration", "disabled.enabled=false",
                  "native per-field winning preset", "fresh imports have no reported scalar mismatch",
                  "actual scan preserves all source, preset and settings bytes",
                  "HPR_IMPORT_PRESET_NATIVE_PASS", "HPR_IMPORT_PRESET_REOPEN_PASS"):
        assert token in q

def test_copy_rechecks_report_and_identity_even_if_notification_missed():
    s = SRC.read_text()
    for token in ("HprPresetReviewImportObserver.Changed += Invalidate",
                  "HprPresetReviewImportObserver.Changed -= Invalidate",
                  "OnPostprocessAllAssets", "var fresh = HprPresetReview.Scan(report.folder)",
                  "JsonUtility.ToJson(fresh) != JsonUtility.ToJson(report)",
                  "AssetDatabase.GUIDToAssetPath(row.guid) != row.asset",
                  "Saved snapshot, not a live monitor"):
        assert token in s
    copy = s.split("void CopyCurrent(PresetDifference row)", 1)[1].split("void OnGUI()", 1)[0]
    assert copy.index("Invalidate(); return;") < copy.index("systemCopyBuffer = row.asset")
    qa = (BASE / "qa/HprImportPresetGuiQa.cs").read_text()
    for token in ("HPR_IMPORT_PRESET_ACTION_RECHECK_REFUSED",
                  "action-time fresh scan refuses changed observed report",
                  "HPR_IMPORT_PRESET_STALE_COPY_REFUSED"):
        assert token in qa

def test_genuine_preset_practice_scene_and_no_automatic_defaults():
    ex = BUYER / "Examples"
    a, b = ex / "Textures/Existing.png", ex / "Textures/Reference.png"
    assert a.read_bytes() == b.read_bytes()
    assert a.read_bytes().startswith(b"\x89PNG\r\n\x1a\n")
    for p, expected in ((a, ("isReadable: 0", "enableMipMap: 1", "filterMode: 0")),
                        (b, ("isReadable: 1", "enableMipMap: 0", "filterMode: 1"))):
        meta = Path(str(p)+".meta").read_text()
        assert all(t in meta for t in expected)
    scene = (ex / "Scenes/ImportPresetPractice.unity").read_text()
    script = ex / "Scripts/HprPresetPractice.cs"
    for p in (a,b,script):
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", Path(str(p)+".meta").read_text()).group(1)
        assert "guid: " + guid in scene
    assert "m_Name: Practice Camera" in scene and "orthographic: 1" in scene
    assert "existingTexture" in scene and "referenceTexture" in scene
    preset = (ex / "Presets/ReferenceTexture.preset").read_text()
    assert "m_Properties" in preset and "m_IsReadable" in preset
    text = script.read_text()
    assert "GUI.DrawTexture" in text and "texture.filterMode" in text and "texture.mipmapCount" in text
    assert "UnityEditor" not in text and "ApplyTo(" not in text and "File.Write" not in text
    guide = (BUYER / "README.md").read_text()
    assert "never registers" in guide and "without its .meta file" in guide
    assert not any("Qa" in p.name for p in ex.rglob("*"))
    qa = (BASE / "qa/qualified_practice/HprPresetPracticeQa.cs").read_text()
    assert "no default preset installed by archive" in qa
    assert "only old copied texture differs" in qa

def test_filtered_report_complete_current_and_bounded():
    s = SRC.read_text()
    copy = s.split("public static bool TryBuildCopy(", 1)[1].split("public static PresetReviewReport Scan(", 1)[0]
    for token in ('snapshot.status == "INCOMPLETE"', 'Scan(snapshot.folder, cancel)',
                  'JsonUtility.ToJson(fresh) != JsonUtility.ToJson(snapshot)',
                  'MatchesFilter(r, filter)', 'Take(MaxCopyRows+1)', 'rows.Count > MaxCopyRows',
                  'totalDifferences=fresh.differences.Count', 'includedDifferences=rows.Count',
                  'unexaminedFields=fresh.unexaminedFields', 'text.Length > MaxCopyCharacters'):
        assert token in copy
    assert copy.index('output = null') < copy.index('Scan(snapshot.folder, cancel)') < copy.index('output = text')
    assert 'MaxCopyRows = 1000, MaxCopyCharacters = 2000000' in s
    assert 'HprPresetReview.MatchesFilter(r,search)' in s
    action = s.split('void CopyFilteredReport()', 1)[1].split('void OnGUI()', 1)[0]
    assert action.index('HprPresetReview.TryBuildCopy(') < action.index('systemCopyBuffer = text')
    assert 'finally { EditorUtility.ClearProgressBar(); }' in action
    assert 'new EditorGUI.DisabledScope(stale || rows.Length > HprPresetReview.MaxCopyRows)' in s
    guide = (BUYER / 'README.md').read_text()
    for token in ('complete matching set across all', 'whole-scan counts', 'zero-row filter', 'No truncated report'):
        assert token in guide
    qa = (BASE / 'qa/qualified_copy/HprPresetCopyQa.cs').read_text()
    for token in ('every copied row exact', 'zero filter explicitly not clean', 'cancellation produces no payload',
                  'actual changed native importer refused', 'copy preserves exact saved assets and settings bytes'):
        assert token in qa
    gui = (BASE / 'qa/qualified_copy/HprPresetCopyGuiQa.cs').read_text()
    for token in ('disabled stale report copy', 'copy-time fresh scan refused actual changed native importer',
                  'HPR_PRESET_JSON_GUI_PASS'):
        assert token in gui
