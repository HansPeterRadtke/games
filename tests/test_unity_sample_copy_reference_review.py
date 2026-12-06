"""Private vendor metadata, bounded native API scope and pure matcher wiring."""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
Q = ROOT / "unity/tools/release/sample_copy_reference_review"
V = Q / "Assets/HPRSampleCopyReview"


def test_exact_original_vendor_tree():
    rows = {}
    for p in [V, *V.rglob("*")]:
        if p.suffix == ".meta":
            continue
        meta = Path(str(p) + ".meta")
        match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(), re.M)
        assert match and match.group(1) not in rows
        rows[match.group(1)] = p
    assert len(rows) == 7
    assert all(not p.is_symlink() for p in rows.values())
    assert len(list((V / "Editor").glob("*.cs"))) == 3


def test_native_scope_and_guarded_report():
    s = (V / "Editor/HprSampleCopyReview.cs").read_text()
    assert "AssetDatabase.GetDependencies(source, false)" in s
    assert "PackageInfo.GetAllRegisteredPackages()" in s
    assert "SampleCopyMatch.IsBelow(target, packageRoot)" in s
    assert "MaxCandidates = 32" in s
    assert "report.incomplete = false" in s
    assert "FileMode.CreateNew" in s
    for forbidden in ("AssetDatabase.SaveAssets(", "AssetDatabase.MoveAsset(", "AssetDatabase.DeleteAsset(",
                      "AssetDatabase.CreateAsset(", "AssetDatabase.ImportAsset(", "Client.Add(", "Client.Remove("):
        assert forbidden not in s


def test_ui_disclaims_reference_intent_and_stale_export():
    s = (V / "Editor/HprSampleCopyWindow.cs").read_text()
    assert "Multiple possible local counterparts" in s
    assert "Legitimate shared assets are possible" in s
    assert "EditorApplication.projectChanged += MarkStale" in s
    assert "EditorGUI.BeginDisabledGroup(stale)" in s
    assert "DisplayCancelableProgressBar" in s
    assert "ClearProgressBar" in s
