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
            "ThirdPartyNotices.md", "ThirdPartyNotices.md.meta"})
        self.assertEqual({p.name for p in (VENDOR / "Editor").iterdir()},
            {"ClipBindingMatrix.cs", "ClipBindingMatrix.cs.meta",
             "VisiblePathIndex.cs", "VisiblePathIndex.cs.meta"})
        guids = set()
        for p in (VENDOR, *VENDOR.rglob("*")):
            if p.suffix == ".meta":
                continue
            meta = Path(str(p) + ".meta")
            match = re.search(r"(?m)^guid: ([0-9a-f]{32})$", meta.read_text())
            self.assertIsNotNone(match, str(meta))
            self.assertNotIn(match.group(1), guids)
            guids.add(match.group(1))
        self.assertEqual(len(guids), 7)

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

    def test_native_fixtures_are_private_and_not_claimed_as_passes(self):
        self.assertTrue((MATRIX / "qa/HprClipMatrixNativeQa.cs").is_file())
        self.assertTrue((MATRIX / "qa/HprDispatchProbe.cs").is_file())
        self.assertTrue((MATRIX / "qa/PathIndexContracts.csproj").is_file())
        self.assertFalse(any(VENDOR.rglob("*NativeQa*")))
        self.assertIn("No new native package", (MATRIX / "README.md").read_text())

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
