"""Private Workshop source constraints; native proof is a separate receipt."""
from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/"unity/tools/release/preflight_workshop"
V=Q/"Assets/HPRPreflightWorkshop"

def test_complete_unique_vendor_identities():
    ids=[]
    for p in (V,*V.rglob("*")):
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m.group(1))
    assert len(ids)==len(set(ids))==7

def test_create_only_and_real_scanner_integration():
    s=(V/"Editor/HprWorkshop.cs").read_text()
    for token in ("NewPath(root)","FileAttributes.ReparsePoint","AssetDatabase.CreateFolder","AssetDatabase.SaveAssetIfDirty(controller)","AssetDatabase.SaveAssetIfDirty(material)","AnimatorConditionMode.IfNot","HprAnimatorContractAudit.ScanController","HprRenderReadinessScanner.Scan","UNSATISFIABLE_TRANSITION_CONDITIONS","BROKEN_SHADER_REFERENCE"):
        assert token in s
    for forbidden in ("AssetDatabase.SaveAssets(","AssetDatabase.DeleteAsset(","File.Delete(","Directory.Delete(","EditorSceneManager.","new GameObject(","PlayerSettings.","GraphicsSettings.defaultRenderPipeline","UnityWebRequest"):
        assert forbidden not in s
    assert "EditorApplication.isPlayingOrWillChangePlaymode" in s
    w=(V/"Editor/HprWorkshopWindow.cs").read_text()
    assert "EditorUtility.DisplayDialog" in w and "Create new examples" in w
    assert "[InitializeOnLoad]" not in w+s

def test_readme_and_license_scope():
    r=(V/"README.md").read_text()
    assert "disposable" in r and "intentionally trigger" in r and "No assets" in r
    assert "No public Asset Store publication" in (V/"LICENSE.md").read_text()
    assert "OpenAI ChatGPT" in (V/"ThirdPartyNotices.md").read_text()
