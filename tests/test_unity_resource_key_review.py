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
    assert len(actual) == 21
    guids = set()
    for p in actual:
        meta = Path(str(p) + ".meta")
        assert meta.is_file()
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text()).group(1)
        assert guid not in guids
        guids.add(guid)
    assert len([p for p in paths if p.is_file()]) + 1 == 29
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

def test_original_six_guids_preserved_and_clean_practice_keys():
    original = {
        Path(str(BUYER) + ".meta"): "47fb91ea63274bef8729f74372b706fb",
        BUYER / "Editor.meta": "eca7fa321c62499181b59a175115a33a",
        Path(str(SRC) + ".meta"): "dd2242a6b9be4bdf92af212dd8db6d00",
        BUYER / "LICENSE.md.meta": "848860ffe7bb4d7b9f4bbe44b156888e",
        BUYER / "README.md.meta": "4a558a39ca1445e4b29a47dc14767b44",
        BUYER / "ThirdPartyNotices.md.meta": "195e3fa551c24874b7b6cfb4419868fb",
    }
    for p, guid in original.items():
        assert re.search(r"(?m)^guid: ([0-9a-f]{32})$", p.read_text()).group(1) == guid
    ex = BUYER / "Examples"
    files = [p for p in ex.rglob("*") if p.is_file() and not p.name.endswith(".meta")
             and "Resources" in p.parts]
    keys = ["/".join(p.parts[p.parts.index("Resources")+1:]) for p in files]
    assert set(keys) == {"HPRResourceKeyPractice/Items/Sword.txt",
                         "HPRResourceKeyPractice/Other/Sword.txt"}
    assert len(files) == 2 and len({k.casefold() for k in keys}) == 2
    assert {p.read_text().strip() for p in files} == {
        "ARMORY: iron training sword", "ARCHIVE: ceremonial sword"}
    assert not (BUYER / "HPRResourceKeyExercise").exists()

def test_genuine_sample_scene_and_optional_runtime_component():
    ex = BUYER / "Examples"
    script = ex / "Scripts/HprResourceKeyPractice.cs"
    guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$",
                     Path(str(script)+".meta").read_text()).group(1)
    scene = (ex / "Scenes/ResourceKeyPractice.unity").read_text()
    assert "m_Script: {fileID: 11500000, guid: "+guid+", type: 3}" in scene
    assert "m_Name: Practice Camera" in scene and "orthographic: 1" in scene
    assert "Resource Key Practice" in scene
    text = script.read_text()
    assert "Resources.Load<TextAsset>(key)" in text and "void Start()" in text
    assert "ItemsObserved = Read(ItemsKey)" in text and "OtherObserved = Read(OtherKey)" in text
    assert "UnityEditor" not in text and "File.Write" not in text and "UnityWebRequest" not in text
    guide = (BUYER / "README.md").read_text()
    for token in ("exactly two supported candidates", "HPRResourceKeyExercise/Items/Sword.txt",
                  "HPRResourceKeyExercise/Renamed/Sword.txt", "not a built Player certification"):
        assert token in guide
    assert "HPR_RESOURCE_PRACTICE_NATIVE_PASS" in (BASE / "qa/qualified_practice/HprResourcePracticeQa.cs").read_text()
    assert not any("Qa" in p.name for p in ex.rglob("*"))

def test_registered_package_scope_and_independent_baselines():
    text = SRC.read_text()
    for token in ("bool includePackages = false", "GetAllRegisteredPackages()",
                  'p.assetPath != "Packages/" + p.name',
                  "PACKAGE_STREAMING_FOLDER", "UNVERIFIED_PACKAGE",
                  "Registered packages changed during inspection.",
                  "before.includePackages != after.includePackages",
                  'x.schema!=2', "scope.v2", "baseline.v2.",
                  'includePackages ? "packages" : "assets"',
                  "parsed.includePackages!=includePackages",
                  "registeringPackages+=OnPackageChange", "registeredPackages+=OnPackageChange",
                  "current=null;comparison=null;stale=true", "Include registered package assets"):
        assert token in text
    guide = (BUYER / "README.md").read_text()
    for token in ("Package names are not part of", "Capture a new baseline after upgrading",
                  "same scope", "not a content-diff"):
        assert token in guide
    qa = BASE / "qa/qualified_package_scope"
    witness = (qa / "HprResourcePackageQa.cs").read_text()
    for token in ("PackageSource.Embedded", "actual project-package conflict",
                  "actual package-package conflict", "both mismatched scope directions refused",
                  "package GUID preserved on rename", "fresh process preserves exact saved fixture"):
        assert token in witness
    assert "HPR_RESOURCE_PACKAGE_PRIOR_OMISSION_REPRODUCED" in (qa / "HprPackageBaselineQa.cs").read_text()
