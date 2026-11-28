"""Private source/shipping safety checks, not substitutes for native Unity tests."""
import re
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
PACKAGE = ROOT / 'unity/tools/release/managed_reference_risk_audit'
ASSETS = PACKAGE / 'Assets/HPRManagedReferenceRisk'
SOURCE = ASSETS / 'Editor/HprManagedReferenceRiskAudit.cs'

class ManagedReferenceRiskAuditSource(unittest.TestCase):
    def test_all_buyer_assets_have_unique_stable_unity_meta(self):
        used = set()
        count = 0
        for path in [ASSETS, *sorted(ASSETS.rglob('*'))]:
            if path.name.endswith('.meta'): continue
            meta = Path(str(path) + '.meta')
            self.assertTrue(meta.is_file(), str(meta))
            match = re.search(r'^guid: ([0-9a-f]{32})$', meta.read_text(), re.M)
            self.assertIsNotNone(match, str(meta))
            self.assertNotIn(match.group(1), used)
            used.add(match.group(1)); count += 1
        self.assertEqual(count, 6)
        self.assertEqual(len(used), count)
        self.assertFalse(list(ASSETS.rglob('HprPrivateRiskNativeQa.cs')))
        self.assertFalse(list(ASSETS.rglob('HprPrivateRiskSetup.cs')))
        self.assertFalse(list(ASSETS.rglob('HprPrivateRiskVanishingType.cs')))

    def test_public_read_only_unity_editor_api_and_reporting_scopes(self):
        code = SOURCE.read_text()
        for marker in ('#if UNITY_EDITOR','namespace HPR.ManagedReferenceRisk',
                       'UnityEditor.SerializationUtility.HasManagedReferencesWithMissingTypes',
                       'UnityEditor.SerializationUtility.GetManagedReferencesWithMissingTypes',
                       'PrefabUtility.HasManagedReferencesWithMissingTypes(prefab)',
                       'PrefabUtility.LoadPrefabContents(path)',
                       'PrefabUtility.UnloadPrefabContents(scanRoot)',
                       'PREFAB_MISSING_TYPE_DETAILS_UNRESOLVED',
                       'Nested prefab sources must be scanned as separate saved prefab assets',
                       'AssetDatabase.FindAssets("t:Prefab"',
                       'AssetDatabase.FindAssets("t:ScriptableObject"',
                       'AssetDatabase.LoadAllAssetsAtPath(path)',
                       'GetComponentsInChildren<MonoBehaviour>(true)',
                       'MISSING_SERIALIZED_TYPE','MISSING_MONOBEHAVIOUR_SCRIPT',
                       'INCOMPLETE','CLEAR_WITH_LIMITS','SCAN_INCOMPLETE',
                       'MaxPrefabPaths','MaxScriptablePaths','MaxFindings',
                       'MaxExportBytes'):
            self.assertIn(marker, code)
        for bad in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.CreateAsset(',
                    'AssetDatabase.SaveAssets(', 'PrefabUtility.SaveAsPrefabAsset(',
                    'SerializationUtility.ClearManagedReference',
                    'PrefabUtility.ApplyPrefab', 'EditorUtility.SetDirty(',
                    'UnityWebRequest', 'HttpClient(', 'System.Net.',
                    'entry.serializedData', 'missing.serializedData'):
            self.assertNotIn(bad,code)

    def test_export_create_only_outside_project_with_size_limit(self):
        text=SOURCE.read_text()
        for marker in ('FileMode.CreateNew','Path.GetFullPath',
                       'Application.dataPath','StartsWith(projectRoot',
                       'Report exceeds export cap','JsonUtility.ToJson(report, true)',
                       'namespaceName','className','assemblyName','managedReferenceId'):
            self.assertIn(marker,text)

    def test_private_domain_reload_disabled_playmode_qa_is_not_in_buyer_package(self):
        qa = (PACKAGE / 'qa/HprManagedRiskFastPlaymodeAcceptance.cs').read_text()
        for marker in ('#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER',
                       'EnterPlayModeOptions.DisableDomainReload',
                       'EditorApplication.EnterPlaymode()',
                       'EditorApplication.ExitPlaymode()',
                       'PlayModeStateChange.EnteredPlayMode',
                       'PlayModeStateChange.EnteredEditMode',
                       'HPR_MANAGED_RISK_FAST_PLAYMODE_DOMAIN_RELOAD_DISABLED_PASS',
                       'source_prefab_asset_and_manifest_sha256_unchanged=PASS',
                       'read_only_missing_type_scan_in_both_states=PASS',
                       'FileMode.CreateNew'):
            self.assertIn(marker, qa)
        self.assertFalse((ASSETS / 'Editor/HprManagedRiskFastPlaymodeAcceptance.cs').exists())

    def test_seller_documentation_safety_and_rights(self):
        for name in ('README.md','LICENSE.md','ThirdPartyNotices.md'):
            self.assertTrue((ASSETS/name).is_file())
        text=(ASSETS/'README.md').read_text().lower()
        for term in ('not published','no auto', 'scriptableobject',
                     'saved prefab', 'incomplete', 'field content',
                     'data', 'commercial', 'unity asset store',
                     'nested prefab source risk must be checked'):
            self.assertIn(term,text)

    def test_native_fixture_is_explicit_real_missing_type_after_removal(self):
        bash=(PACKAGE/'qa/run_native_acceptance.sh').read_text()
        setup=(PACKAGE/'qa/HprPrivateRiskSetup.cs').read_text()
        verify=(PACKAGE/'qa/HprPrivateRiskNativeQa.cs').read_text()
        for name in ('HprPrivateRiskAssetHost','HprPrivateRiskBehaviourHost','HprPrivateRiskStableData'):
            source = PACKAGE / ('qa/' + name + '.cs')
            self.assertTrue(source.is_file())
            self.assertIn('class ' + name, source.read_text())
            self.assertIn(name + '.cs', bash)
        self.assertFalse((PACKAGE/'qa/HprPrivateRiskFixtureHost.cs').exists())
        for marker in ('author-create','author-export','buyer-create','buyer-import',
                       'buyer-prepare','buyer-verify','cmp "$file"',
                       'HprPrivateRiskVanishingType.cs','verify_archive.py'):
            self.assertIn(marker,bash)
        for marker in ('AssetDatabase.CreateAsset(', 'PrefabUtility.SaveAsPrefabAsset(',
                       'new HprPrivateRiskVanishingType()',
                       'HPR_MANAGED_RISK_NATIVE_PREPARE_PASS'):
            self.assertIn(marker,setup)
        for marker in ('HPR_MANAGED_RISK_REAL_NATIVE_PASS',
                       'HasManagedReferencesWithMissingTypes',
                       'HprPrivateRiskVanishingType',
                       'PRIVATE_FIELD_SENTINEL_NEVER_INCLUDE_IN_REPORT_7321',
                       'real_editor_window=PASS',
                       'PrefabUtility.HasManagedReferencesWithMissingTypes(prefab)',
                       'PrefabUtility.LoadPrefabContents(missPrefab)',
                       'original_asset_prefab_and_manifest_hashes_unchanged=PASS'):
            self.assertIn(marker,verify)
        self.assertNotIn('HprPrivateRiskVanishingType',
                         verify.split('public static void Verify()')[1].split('Require(report.findings.Count')[0])

if __name__=='__main__': unittest.main()
