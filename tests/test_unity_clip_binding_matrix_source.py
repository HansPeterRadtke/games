"""Static packaging/scope checks; executable pure resolver tests live in qa.
No assertion here implies real Unity Editor acceptance.
"""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[1] / "unity/tools/release"
MATRIX = ROOT / "clip_binding_matrix"
VENDOR = MATRIX / "Assets/HPRClipBindingMatrix"
EVENT = ROOT / "animation_event_receiver_audit"

class ClipMatrixSourceContracts(unittest.TestCase):
    def test_vendor_payload_and_metadata(self):
        actual = {p.name for p in VENDOR.iterdir()}
        self.assertEqual(actual, {"Editor", "Editor.meta", "README.md",
            "README.md.meta", "LICENSE.md", "LICENSE.md.meta",
            "ThirdPartyNotices.md", "ThirdPartyNotices.md.meta", "Examples", "Examples.meta"})
        self.assertEqual({p.name for p in (VENDOR / "Editor").iterdir()},
            {"ClipBindingMatrix.cs", "ClipBindingMatrix.cs.meta",
             "VisiblePathIndex.cs", "VisiblePathIndex.cs.meta",
             "BindingSnapshots.cs", "BindingSnapshots.cs.meta"})
        guids = set()
        for p in (VENDOR, *VENDOR.rglob("*")):
            if p.suffix == ".meta":
                continue
            meta = Path(str(p) + ".meta")
            match = re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text())
            self.assertIsNotNone(match, str(meta))
            self.assertNotIn(match.group(1), guids)
            guids.add(match.group(1))
        self.assertEqual(len(guids), 18)

    def test_actual_native_practice_source_and_scope(self):
        examples = VENDOR / "Examples"
        names = {"Blue.mat", "Green.mat", "Orange.mat", "Steel.mat",
                 "CompatibleBlue.prefab", "CompatibleGreen.prefab", "RenamedOrange.prefab",
                 "TipTravel.anim", "ClipBindingPractice.unity"}
        self.assertEqual({p.name for p in examples.iterdir()}, names | {n + ".meta" for n in names})
        scene = (examples / "ClipBindingPractice.unity").read_text()
        for name in ("CompatibleBlue", "CompatibleGreen", "RenamedOrange"):
            prefab = examples / (name + ".prefab")
            guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", Path(str(prefab) + ".meta").read_text()).group(1)
            self.assertIn("m_SourcePrefab: {fileID: 100100000, guid: " + guid, scene)
            text = prefab.read_text()
            self.assertIn("m_Name: Tip", text)
            self.assertIn("m_Name: RenamedArm" if name == "RenamedOrange" else "m_Name: Arm", text)
            self.assertNotIn("MonoBehaviour:", text)
        for name in ("PracticeCamera", "PracticeKeyLight", "PracticeDisplayPlatform"):
            self.assertIn("m_Name: " + name, scene)
        clip = (examples / "TipTravel.anim").read_text()
        self.assertIn("path: Arm/Tip", clip)
        self.assertIn("value: {x: 0.88, y: 0, z: 0}", clip)
        self.assertIn("value: {x: 0.6, y: 0, z: 0}", clip)
        guide = (VENDOR / "README.md").read_text()
        for token in ("0.1.3", "Practice example and documentation", "three resolution-loss cells", "Private evaluation only"):
            self.assertIn(token, guide)
        qa = (MATRIX / "qa/practice_013/HprClipPracticeQa.cs").read_text()
        for token in ("three saved position axes", "only deliberate copied prefab changed",
                      "three lost and three unchanged cells", "exact read-only preserved sample and other copy"):
            self.assertIn(token, qa)

    def test_visible_scope_and_native_lookup_are_explicit(self):
        s = (VENDOR / "Editor/ClipBindingMatrix.cs").read_text()
        for token in ('#if UNITY_EDITOR', 'MaxRoots=6', 'MaxBindings=256',
                      'MaxTransforms=8192', 'MaxPathLength=512',
                      'EditorUtility.IsPersistent', 'a.hasTransformHierarchy',
                      'clip.humanMotion', 'a.avatar.isHuman',
                      'GetCurveBindings(clip)', 'GetObjectReferenceCurveBindings(clip)',
                      'VisiblePathIndex<Transform>', 'AMBIGUOUS_PATH',
                      'AMBIGUOUS_COMPONENT', 'AnimationUtility.GetAnimatedObject',
                      'AnimationUtility.GetEditorCurveValueType', 'target!=expected',
                      'RESOLVED_WITH_LIMITS', 'SCOPE_REVIEW'):
            self.assertIn(token, s)
        for token in ('AssetDatabase.CreateAsset(', 'AssetDatabase.DeleteAsset(',
                      'AssetDatabase.ImportPackage(', 'EditorUtility.SetDirty(',
                      'AnimationUtility.SetEditorCurve(', 'AnimationUtility.SetAnimationEvents(',
                      'PrefabUtility.SaveAsPrefabAsset(', 'HttpClient(', 'File.Write'):
            self.assertNotIn(token, s)
        pure = (VENDOR / "Editor/VisiblePathIndex.cs").read_text()
        self.assertNotIn('using UnityEngine', pure)
        self.assertIn('StringComparer.Ordinal', pure)
        self.assertIn('maxNodes-seen', pure)
        self.assertIn('parent.children[segment]=null', pure)
        self.assertIn('PathResolution.Ambiguous', pure)

    def test_snapshot_identity_and_observation_boundary(self):
        s = (VENDOR / "Editor/ClipBindingMatrix.cs").read_text()
        for token in ("TryGetGUIDAndLocalFileIdentifier", "long localId",
                      "typeAssembly", "typeName", "bindingFlags",
                      "b.isSerializeReferenceCurve", "NO_CURVES",
                      "CaptureSnapshot", "BindingSnapshots.Compare",
                      "EditorGUIUtility.systemCopyBuffer",
                      "Paste refused; existing baseline retained"):
            self.assertIn(token, s)
        pure = (VENDOR / "Editor/BindingSnapshots.cs").read_text()
        for token in ("MaxText=2*1024*1024", "Duplicate prefab identity",
                      "Duplicate or ambiguous exact curve identity",
                      "Different Editor versions", "Different clip asset or subasset identity",
                      "Different selected prefab identity set", "RESOLUTION_LOST",
                      "RESOLUTION_UNCERTAIN", "CURVE_ADDED", "CURVE_REMOVED",
                      "UnchangedNonResolved"):
            self.assertIn(token, pure)
        for token in ("using UnityEngine", "using UnityEditor", "using System.IO",
                      "File.Write", "Process.Start", "HttpClient"):
            self.assertNotIn(token, pure)
        self.assertTrue((MATRIX / "qa/SnapshotContracts.csproj").is_file())
        self.assertTrue((MATRIX / "qa/HprClipSnapshotNativeQa.cs").is_file())

    def test_native_fixtures_are_private_and_not_claimed_as_passes(self):
        self.assertTrue((MATRIX / "qa/HprClipMatrixNativeQa.cs").is_file())
        self.assertTrue((MATRIX / "qa/HprDispatchProbe.cs").is_file())
        self.assertTrue((MATRIX / "qa/PathIndexContracts.csproj").is_file())
        self.assertFalse(any(VENDOR.rglob("*NativeQa*")))
        manual = (MATRIX / "README.md").read_text()
        self.assertIn("Historical source-only evidence", manual)
        self.assertIn("3b258f79bf338e3a7bf9086d2bc15ed145b5cba1c5719d5b9628792e7c497f08", manual)
        self.assertIn("No runtime playback", manual)
        self.assertIn("marketplace approval established", manual)
        qualified = MATRIX / "qa/qualified_012"
        native = (qualified / "HprClipMatrixNativeQa.cs").read_text()
        for token in ('keys.Length==8', 'keys.Distinct().Count()==8',
                      'r.resolved==16&&r.missing==4&&r.review==28',
                      'row.cells.Select(c=>c.code).SequenceEqual(expected[key])'):
            self.assertIn(token, native)
        snapshot = (qualified / "HprClipSnapshotNativeQa.cs").read_text()
        self.assertIn('exact single scalar native binding', snapshot)
        gui = (qualified / "HprClipBaselineGuiQa.cs").read_text()
        for token in ('invalid paste preserves baseline and assets',
                      'actual changed root comparison', 'final read-only check'):
            self.assertIn(token, gui)

    def test_saved_dispatch_reviews_do_not_replace_receiver_scan(self):
        s = (EVENT / "Assets/HPRAnimationEventAudit/Editor/HprAnimationEventAudit.cs").read_text()
        for token in ('bool dispatchObservationAdded = false',
                      'events.Length > 0 && !dispatchObservationAdded',
                      'dispatchObservationAdded = true', '!animator.enabled',
                      '!t.gameObject.activeSelf', 'if (t == prefab.transform) break',
                      '"REVIEW", "ANIMATOR_DISABLED_SAVED"',
                      '"REVIEW", "ANIMATOR_INACTIVE_SAVED"',
                      'NO_RECEIVER_METHOD', 'INVALID_RECEIVER_SIGNATURE',
                      'It does not verify runtime Animator.fireEvents'):
            self.assertIn(token, s)
        start = s.index('if (events.Length > 0 && !dispatchObservationAdded)')
        end = s.index('var firstFunctionAtTime', start)
        self.assertNotIn('continue;', s[start:end])
        self.assertNotIn('animator.fireEvents =', s)
