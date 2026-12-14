"""Private source layout/qualification guard; real behavior in C# contract tests."""
from pathlib import Path
import re
import unittest

ROOT=Path(__file__).resolve().parents[1]/"unity/tools/release/package_lock_review"
V=ROOT/"Assets/HPRPackageLockReview"

class PackageLockSource(unittest.TestCase):
    def test_exact_vendor_layout(self):
        self.assertEqual({x.name for x in V.iterdir()}, {"Editor","Editor.meta","README.md","README.md.meta","LICENSE.md","LICENSE.md.meta","ThirdPartyNotices.md","ThirdPartyNotices.md.meta"})
        scripts={"LockJson.cs","PackageLockReview.cs","PackageLockReviewWindow.cs","SavedPackageFiles.cs"}
        self.assertEqual({p.name for p in (V/"Editor").iterdir()}, scripts|{n+".meta" for n in scripts})
        guids=set()
        for p in (V,*V.rglob("*")):
            if p.suffix==".meta": continue
            m=re.findall(r"(?m)^guid: ([0-9a-f]{32})$", Path(str(p)+".meta").read_text())
            self.assertEqual(len(m),1)
            self.assertNotIn(m[0],guids)
            guids.add(m[0])
        self.assertEqual(len(guids),9)
    def test_read_only_boundary(self):
        alltext="\n".join(p.read_text() for p in (V/"Editor").glob("*.cs"))
        for token in ("FileAccess.Read","FileMode.Open","FileShare.Read","FileAttributes.ReparsePoint","MaxBytes=1048576","MaxPackages=512","MaxEdges=8192","DIRECT_NOT_IN_LOCK","EDGE_NOT_IN_LOCK","EMBEDDED_PATH_NOT_OBSERVED","REGISTRY_ROUTING_CHANGED","REQUEST_DIFFERS","EditorGUIUtility.systemCopyBuffer"):
            self.assertIn(token,alltext)
        for token in ("File.Write","File.Delete","File.Move","Directory.Delete","FileMode.Create","FileAccess.Write","PackageManager.Client.","AssetDatabase.ImportPackage","HttpClient","Process.Start"):
            self.assertNotIn(token,alltext)
        self.assertIn("not a security sandbox", (V/"README.md").read_text())
        self.assertTrue((ROOT/"qa/LockContracts.csproj").is_file())
        self.assertIn("No native installation", (ROOT/"README.md").read_text())

    def test_explicit_copy_rechecks_captured_inputs(self):
        reader=(V/"Editor/SavedPackageFiles.cs").read_text()
        window=(V/"Editor/PackageLockReviewWindow.cs").read_text()
        for token in ("CaptureIdentity","SameCapture","SameInventory(inventory,second)","Identity(m,l,before,inventory)"):
            self.assertIn(token,reader)
        self.assertIn("add(Hash(m));add(Hash(l));add(embedded)",reader)
        self.assertIn("ClearBaseline()",window)
        self.assertIn("SameCapture(current,SavedPackageFiles.Read(currentFolder,out _))",window)
        self.assertIn("SameCapture(baseline,SavedPackageFiles.Read(baselineFolder,out _))",window)
        self.assertLess(window.index("SameCapture(baseline"),window.index("EditorGUIUtility.systemCopyBuffer=summary"))
        self.assertIn("Summary exceeds the supported copy limit",window)
        self.assertIn("not a live package status",window)

    def test_explicit_baseline_draft_does_not_replace_capture_implicitly(self):
        s=(V/"Editor/PackageLockReviewWindow.cs").read_text()
        self.assertIn('string baselineDraft="";',s)
        self.assertIn('void OnDisable(){baselineDraft="";}',s)
        self.assertIn('string draft=baselineDraft;',s)
        self.assertIn('GUIUtility.keyboardControl=0;',s)
        self.assertIn('EditorGUIUtility.editingTextField=false;',s)
        self.assertLess(s.index('GUIUtility.keyboardControl=0;'),s.index('Scan(draft,true);'))
        self.assertIn('!Path.IsPathFullyQualified(draft)',s)
        self.assertIn('draft.Any(char.IsControl)',s)
        self.assertIn('Scan(draft,true);',s)
        self.assertIn('Capture typed path',s)
        self.assertIn('it has not changed the captured baseline',s)
        self.assertIn('EditorUtility.OpenFolderPanel',s)
        self.assertNotIn('[SerializeField] string baselineDraft',s)
        readme = (V/"README.md").read_text()
        self.assertIn("paste its exact absolute path", readme)
        self.assertIn("manifest.json and packages-lock.json, not the project root", readme)
