"""Source/package invariants; actual native results belong to private receipts."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "unity/tools/release/resource_key_review"
BUYER = BASE / "Assets/HPRResourceKeyReview"
SRC = BUYER / "Editor/HprResourceKeyReview.cs"

def test_buyer_metadata_scope_and_private_rights():
    paths = [BUYER, *BUYER.rglob("*")]
    actual = [p for p in paths if not p.name.endswith(".meta")]
    assert len(actual) == 6
    guids = set()
    for p in actual:
        meta = Path(str(p) + ".meta")
        assert meta.is_file()
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text()).group(1)
        assert guid not in guids
        guids.add(guid)
    assert len([p for p in paths if p.is_file()]) + 1 == 10
    assert {p.name for p in BUYER.iterdir() if p.is_file() and p.suffix != ".meta"} == {
        "README.md", "LICENSE.md", "ThirdPartyNotices.md"}
    assert "private evaluation" in (BUYER / "LICENSE.md").read_text().lower()
    assert "ChatGPT" in (BUYER / "ThirdPartyNotices.md").read_text()
    assert not any("Qa" in p.name for p in actual)

def test_file_level_read_only_scan_and_comparison_contract():
    s = SRC.read_text()
    for text in ("GetAllAssetPaths()", "GetMainAssetTypeAtPath(path)",
                 "GUIDToAssetPath(guid)!=path", "StringComparer.OrdinalIgnoreCase",
                 "NESTED_RESOURCES", "UNUSUAL_SPECIAL_FOLDER_CASE", "EDITOR_EXCLUDED",
                 "STREAMING_EXCLUDED", "UNSUPPORTED_MAIN_ASSET",
                 "KEY_COLLISION", "KEY_CHANGED", "PATH_MOVED_KEY_STABLE",
                 "KEY_SPELLING_CHANGED", "MAIN_TYPE_CHANGED", "KEY_REASSIGNED",
                 "REMOVED_OR_OUT_OF_SCOPE", "ADDED_CANDIDATE",
                 'result.status="INCOMPLETE"', "OperationCanceledException",
                 "if (!Usable(before) || !Usable(after))"):
        assert text in s
    for forbidden in ("AssetDatabase.MoveAsset(", "AssetDatabase.DeleteAsset(",
                      "AssetDatabase.CreateAsset(", "AssetDatabase.SaveAssets(",
                      "AssetDatabase.ImportPackage(", "Resources.Load(",
                      "Resources.Load<", "File.Write", "UnityWebRequest",
                      "System.Net.Http", "/data/"):
        assert forbidden not in s

def test_session_and_stale_identity_workflow():
    s = SRC.read_text()
    for text in ("SessionState.SetString", "SessionState.GetString",
                 "SessionState.EraseString", "MaxBaselineChars=2000000",
                 "EditorApplication.projectChanged+=Invalidate",
                 "EditorApplication.playModeStateChanged+=OnPlayChange",
                 "stale||!HprResourceKeys.Stable", "DisplayCancelableProgressBar",
                 "ClearProgressBar", "Capture baseline", "Scan current / compare"):
        assert text in s
    guide = (BUYER / "README.md").read_text()
    for text in ("not a durable project", "subasset identities", "Addressables",
                 "not runtime assurance", "No commercial distribution"):
        assert text in guide

def test_actual_native_qa_is_separate():
    s = (BASE / "qa/HprResourceKeyQa.cs").read_text()
    for text in ("AssetDatabase.MoveAsset(old,next)", "Resources.Load<TextAsset>",
                 "real different-type collision", "case-insensitive same-type pair",
                 "actual unique key replacement", "canceled incomplete, cannot compare",
                 "fresh process preserves saved fixture and vendor bytes",
                 "HPR_RESOURCE_KEY_NATIVE_PASS", "HPR_RESOURCE_KEY_REOPEN_PASS"):
        assert text in s
    assert not (BUYER / "Editor/HprResourceKeyQa.cs").exists()
