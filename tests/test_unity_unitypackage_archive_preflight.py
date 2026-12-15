"""Private original Unitypackage pre-import upgrade scan QA/publishing guards.

Source and synthetic TAR tests are not substitutes for the installed Unity
Editor author/export/fresh buyer negative fixture acceptance.
"""
from pathlib import Path
import importlib.util
import io
import re
import tarfile

ROOT=Path(__file__).resolve().parents[1]
PACKAGE=ROOT/'unity/tools/release/unitypackage_archive_preflight'
VENDOR=PACKAGE/'Assets/HPRArchivePreflight'
ALLOWED={
 'Assets/HPRArchivePreflight',
 'Assets/HPRArchivePreflight/Editor',
 'Assets/HPRArchivePreflight/Editor/HprUnitypackageArchiveReader.cs',
 'Assets/HPRArchivePreflight/Editor/HprUnitypackageArchiveWindow.cs',
 'Assets/HPRArchivePreflight/Editor/HprArchiveCoexistence.cs',
 'Assets/HPRArchivePreflight/Editor/HprArchiveSavedReferenceImpact.cs',
 'Assets/HPRArchivePreflight/Editor/HprArchiveSerializedDependencies.cs',
 'Assets/HPRArchivePreflight/README.md',
 'Assets/HPRArchivePreflight/LICENSE.md',
 'Assets/HPRArchivePreflight/Samples',
 'Assets/HPRArchivePreflight/Samples/HprExample-baseline.unitypackage',
 'Assets/HPRArchivePreflight/Samples/HprExample-additions_only.unitypackage',
 'Assets/HPRArchivePreflight/Samples/HprExample-changed_guid.unitypackage'
}


def _verifier():
    spec=importlib.util.spec_from_file_location('hpr_archive_verifier',PACKAGE/'qa/verify_archive.py')
    module=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def _synthetic_package(path:Path,tamper=False,extra=False):
    with tarfile.open(path,'w:gz') as archive:
        for sourcepath in sorted(ALLOWED):
            local=PACKAGE/'Assets'/Path(sourcepath).relative_to('Assets')
            meta=Path(str(local)+'.meta')
            guid=re.search(r'(?m)^guid:\s*([0-9a-f]{32})',meta.read_text()).group(1)
            for suffix,payload in [('pathname',sourcepath.encode()),('asset.meta',meta.read_bytes())]:
                m=tarfile.TarInfo(guid+'/'+suffix);m.size=len(payload)
                archive.addfile(m,io.BytesIO(payload))
            if local.is_file():
                raw=local.read_bytes()
                if tamper and local.name=='HprUnitypackageArchiveReader.cs':raw+=b'USER_SOURCE_MUTATION'
                m=tarfile.TarInfo(guid+'/asset');m.size=len(raw)
                archive.addfile(m,io.BytesIO(raw))
        if extra:
            raw=b'Assets/Unrelated/Injected.cs'
            m=tarfile.TarInfo('f'*32+'/pathname');m.size=len(raw)
            archive.addfile(m,io.BytesIO(raw))


def test_distinct_first_party_sources_and_metadata():
    ids=[]
    for relative in ['', 'Editor','Editor/HprUnitypackageArchiveReader.cs',
                     'Editor/HprUnitypackageArchiveWindow.cs','Editor/HprArchiveCoexistence.cs','Editor/HprArchiveSavedReferenceImpact.cs','Editor/HprArchiveSerializedDependencies.cs','README.md','LICENSE.md',
                     'Samples','Samples/HprExample-baseline.unitypackage',
                     'Samples/HprExample-additions_only.unitypackage',
                     'Samples/HprExample-changed_guid.unitypackage']:
        source=VENDOR/relative if relative else VENDOR
        meta=Path(str(source)+'.meta')
        assert source.exists() and meta.exists()
        guid=re.search(r'(?m)^guid:\s*([a-f0-9]{32})',meta.read_text())
        assert guid
        ids.append(guid.group(1))
    assert len(ids)==len(set(ids))==13
    assert not list(VENDOR.rglob('*.dll'))
    assert set(ALLOWED)==_verifier().ALLOWED
    coexist=(VENDOR/'Editor/HprArchiveCoexistence.cs').read_text()
    for contract in ('GUID_REUSED_AT_DIFFERENT_PATH',
                     'PATH_REUSED_WITH_DIFFERENT_GUID',
                     'SHARED_GUID_PATH_DIFFERENT_BYTES',
                     'NO_OVERLAP_CONFLICTS_IN_CHECKED_ARCHIVES',
                     'REVIEW_INDEPENDENT_PACKAGE_COLLISIONS',
                  'REVIEW_SHARED_IDENTITIES',
                     'FileMode.CreateNew',
                     'result.incomplete = true',
                     'report.pathsChecked != report.assets.Length'):
        assert contract in coexist
    for forbidden in ('AssetDatabase.ImportPackage(', 'AssetDatabase.DeleteAsset(',
                      'File.Delete(', 'FileMode.Create,', 'UnityWebRequest'):
        assert forbidden not in coexist


def test_read_only_parser_covers_tar_checksum_footer_sha_crc_unsafe_inputs():
    source=(VENDOR/'Editor/HprUnitypackageArchiveReader.cs').read_text()
    assert 'var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)' in source
    for contract in ('GZipStream(', 'CheckHeaderChecksum(header)',
                     'Invalid Unity package member GUID or path',
                     'Unsafe/unsupported TAR entry type',
                     'Truncated TAR', 'MetaGuid.Matches(meta)',
                     'MaxDecompressedBytes', 'MaxHeaders', 'MaxAssets',
                     'input.FinalCrc', 'input.SizeModulo32',
                     'ReadExactly(file, trailer, 0, 8, false)',
                     'GUID_REPLACED_AT_PATH', 'SOURCE_BYTES_CHANGED',
                     'IMPORT_SETTINGS_CHANGED', 'REVIEW_POTENTIAL_REFERENCE_BREAKAGE',
                     'REVIEW_CONTENT_OR_IMPORT_CHANGES', 'FileMode.CreateNew'):
        assert contract in source
    forbidden=('AssetDatabase.ImportPackage(', 'SaveAndReimport(',
               'FileMode.Create,', 'File.Delete(', 'UnityWebRequest',
               'System.Diagnostics.Process', 'AssetDatabase.DeleteAsset(')
    for keyword in forbidden:
        assert keyword not in source
    ui=(VENDOR/'Editor/HprUnitypackageArchiveWindow.cs').read_text()
    for contract in ('MenuItem(', 'DisplayCancelableProgressBar',
                     'OpenFilePanel(', 'Review an UPGRADE (old replaced by new)',
                     'Check COEXISTENCE (both packages together)',
                     'Export result to a NEW JSON file', 'INCOMPLETE'):
        assert contract in ui
    for keyword in ('AssetDatabase.ImportPackage(', 'AssetDatabase.DeleteAsset(', 'SaveAndReimport('):
        assert keyword not in ui
    for entry in ('Check COEXISTENCE (both packages together)',
                  'Try coexistence: competing packages use the same path',
                  'HprArchiveCoexistence.Compare(previous, updated)',
                  'BeginScan(true)', 'BeginScan(false)',
                  'HprArchiveCoexistence.ExportNew(coexistencePreview, destination)'):
        assert entry in ui


def test_strict_verifier_rejects_wrong_source_or_added_package_paths(tmp_path):
    verify=_verifier().verify
    good=tmp_path/'good.unitypackage';_synthetic_package(good)
    assert verify(good)['verified_vendor_paths']==13
    tamper=tmp_path/'tamper.unitypackage';_synthetic_package(tamper,tamper=True)
    try:verify(tamper)
    except ValueError as e:assert 'source bytes' in str(e)
    else:raise AssertionError('Source tamper accepted')
    expanded=tmp_path/'expanded.unitypackage';_synthetic_package(expanded,extra=True)
    try:verify(expanded)
    except ValueError as e:assert 'vendor path' in str(e) or 'Extra' in str(e)
    else:raise AssertionError('Extra injected asset accepted')


def test_native_qa_requires_genuine_archives_corruption_and_fresh_buyer():
    qa=(PACKAGE/'qa/HprArchivePreflightNativeQa.cs').read_text()
    for name in ('real_Unity_packages_strict_readable',
                 'three_genuine_unity_authored_example_archives_parse',
                 'included_example_explains_one_addition_not_an_engine_error',
                 'included_example_warns_about_intentionally_replaced_guid',
                 'genuine_renamed_path_reusing_guid_is_collision_if_both_installed',
                 'same_renamed_guid_can_be_upgrade_migration_not_safe_coexistence',
                 'independent_packages_different_bytes_warn_overwrite',
                 'independent_collision_report_export_create_only',
                 'real_existing_buyer_upgrade_exposes_content_changes_not_just_GUIDs',
                 'metadata_GUID_mismatch_fails_closed',
                 'genuine_archive_GUID_change_warns_before_import',
                 'path_traversal_fails_closed', 'truncated_gzip_tar_fails_closed',
                 'symlink_tar_member_rejected', 'user_cancelled_scan_cannot_pass',
                 'both_archives_unchanged_by_scanning', 'HPR_ARCHIVE_PREFLIGHT_NATIVE_PASS'):
        assert name in qa
    run=(PACKAGE/'qa/run_native_acceptance.sh').read_text()
    assert 'Refusing replay of existing native QA project' in run
    assert 'buyer-create' in run and 'buyer-real-import' in run and 'buyer-native-qa' in run
    assert 'verified-buyer-archive.json' in run
    assert 'HprArchivePreflightExporter.Run' in run


def test_actual_buyer_documentation_explains_statuses_and_limits():
    readme=(VENDOR/'README.md').read_text()
    for term in ('documentation', 'existing', 'proposed', 'INCOMPLETE',
                 'REVIEW_POTENTIAL_REFERENCE_BREAKAGE', 'REVIEW_PATH_MIGRATION',
                 'REVIEW_CONTENT_OR_IMPORT_CHANGES', 'ADDITIONS_ONLY',
                 'real buyer project', 'serialized references', 'No archive is imported',
                 'Try the included original examples first',
                 'Try example: additions only', 'Try example: replaced GUID'):
        assert term in readme


def test_example_onboarding_buttons_only_read_existing_original_archives():
    window=(VENDOR/'Editor/HprUnitypackageArchiveWindow.cs').read_text()
    assert 'Try included original examples' in window  # Collapsible group; individual example button labels remain stable.
    for term in ('Try example: additions only', 'Try example: replaced GUID',
                 'private void TryIncludedExample(bool deliberateGuidChange)',
                 'HprExample-baseline.unitypackage',
                 'HprExample-additions_only.unitypackage',
                 'HprExample-changed_guid.unitypackage', 'BeginScan(false);'):
        assert term in window
    method=window.split('private void TryIncludedExample',1)[1].split('private void BeginScan',1)[0]
    for forbidden in ('AssetDatabase.ImportPackage','ExportPackage(', 'File.WriteAllBytes',
                      'File.Copy(', 'File.Delete(', 'WWW(', 'UnityWebRequest'):
        assert forbidden not in method


def test_new_native_dependency_acceptance_is_separate_from_vendor_export():
    qa=(PACKAGE/'qa/HprArchiveDependencyNativeQa.cs').read_text()
    runner=(PACKAGE/'qa/run_native_acceptance.sh').read_text()
    for term in ('ExportPackageOptions.Default','TryGetGUIDAndLocalFileIdentifier',
                 'SerializationMode.ForceText','HprArchiveSerializedDependencies.Analyze',
                 'HprArchiveSavedReferenceImpact.Analyze','holder.target==null',
                 'CheckResolvedTarget','HPR_ARCHIVE_DEP_NATIVE_BUYER_RESTORED_PASS'):
        assert term in qa
    assert not list((PACKAGE/'Assets').rglob('HprArchiveDependencyFixture.cs'))
    assert runner.index('author-real-export') < runner.index('author-dependency-prepare') < runner.index('author-dependency-preview')
    assert runner.index('buyer-real-import') < runner.index('buyer-dependency-omitted-import') < runner.index('buyer-dependency-omitted-audit') < runner.index('buyer-dependency-complete-import') < runner.index('buyer-dependency-restored-audit')
    assert 'real_native_dependency_fixture_and_buyer_resolution' in runner


def test_current_dependency_ui_preserves_result_scope_and_details():
    window=(VENDOR/'Editor/HprUnitypackageArchiveWindow.cs').read_text()
    assert 'References outside the proposed archive' in window
    assert 'Target appears only in the baseline archive' in window
    assert 'Technical identifiers and status' in window and 'Per-file scan coverage' in window
    assert 'showInputs = false;' in window
    assert 'useDependencyBaseline = baseline;' in window
    changed=window.split('if (baseline != useDependencyBaseline)',1)[1].split('EditorGUI.BeginDisabledGroup',1)[0]
    assert 'ClearResult();' in changed
    assert 'Path.GetFileName(path)' in window
    assert 'd.limitation' in window
