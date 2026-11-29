"""First-party UI Toolkit Template Dependency Impact source QA.

All checks are source and test-metadata-only. This is NOT native Unity acceptance.
"""
from pathlib import Path
import re
import subprocess

ROOT=Path(__file__).resolve().parents[1]
PRODUCT=ROOT/'unity/tools/release/uxml_template_impact_map'
VENDOR=PRODUCT/'Assets/HPRUxmlTemplateImpactMap'
CORE=VENDOR/'Editor/HprUxmlTemplateImpactCore.cs'
WINDOW=VENDOR/'Editor/HprUxmlTemplateImpactWindow.cs'


def test_distinct_original_buyer_root_has_guids_and_no_private_qa():
    output=[f for f in (PRODUCT/'Assets').rglob('*') if f.is_file()]
    nonmeta={f.name for f in output if not f.name.endswith('.meta')}
    assert nonmeta=={'HprUxmlTemplateImpactCore.cs','HprUxmlTemplateImpactWindow.cs',
                     'README.md','LICENSE.md','ThirdPartyNotices.md'}
    metas=list((PRODUCT/'Assets').rglob('*.meta'))+[PRODUCT/'Assets.meta']
    assert len(metas)==8
    guids=[]
    for f in metas:
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',f.read_text())
        assert m,f
        guids.append(m.group(1))
    assert len(set(guids))==len(guids)
    for f in output:
        if not f.name.endswith('.meta'):
            assert Path(str(f)+'.meta').is_file()
    assert not (VENDOR/'qa').exists()


def test_guids_do_not_reuse_other_first_party_unity_products():
    mine=set()
    for p in list((PRODUCT/'Assets').rglob('*.meta'))+[PRODUCT/'Assets.meta']:
        mine.add(re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text()).group(1))
    other=set()
    for p in PRODUCT.parent.rglob('*.meta'):
        if PRODUCT in p.parents:
            continue
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text(errors='replace'))
        if m:other.add(m.group(1))
    assert not (mine & other)


def test_bounded_readonly_core_reports_actual_use_cycles_and_impact():
    s=CORE.read_text()
    for text in ('DtdProcessing.Prohibit','XmlResolver=null','MaximumUxml',
                 'MaximumDirectories','MaximumFilesystemEntries',
                 'MaximumDeclarations','MaximumInstances','MaximumEdges','MaximumCycles',
                 'MaximumTraversalSteps','MaximumFileBytes','MaximumTotalBytes',
                 'Regex.Match','HashSet<string> ambiguousAliases',
                 'POTENTIAL_UXML_TEMPLATE_CYCLE','INSTANCE_HAS_NO_DECLARATION_REVIEW',
                 'AMBIGUOUS_TEMPLATE_USE_REVIEW','LEGACY_RESOURCES_TEMPLATE_NOT_INSPECTED',
                 'GUID_ONLY_TEMPLATE_NOT_VERIFIED','PACKAGE_TEMPLATE_OUTSIDE_SCOPE',
                 'UNINSPECTED_LINKED_SOURCE','XmlReader.Create','templateInstancesVisited',
                 'directConsumers','transitiveConsumers','SCAN_CANCELLED'):
        assert text in s,text
    for banned in ('File.WriteAllText(', 'File.WriteAllBytes(', 'Directory.Delete(',
                   'AssetDatabase.SaveAssets(', 'AssetDatabase.DeleteAsset(',
                   'UnityWebRequest', 'Process.Start(', 'FileMode.Create,'):
        assert banned not in s,banned


def test_editor_window_never_overwrites_or_rebinds():
    s=WINDOW.read_text()
    for wanted in ('Tools/HPR/UI Toolkit Template Dependency Impact',
                   'FileMode.CreateNew','RequireUnlinkedFolder',
                   'EditorUtility.ClearProgressBar','Take(VisibleReviews)',
                   'OrderByDescending(n=>n.transitiveConsumers)',
                   'Show affected consumers:', 'Select consumer:',
                   'AffectedConsumerPaths('):
        assert wanted in s,wanted
    for banned in ('FileMode.Create,','AssetDatabase.DeleteAsset(',
                   'SetGenericBinding(', 'File.WriteAllText('):
        assert banned not in s,banned


def test_rights_market_status_and_fixture_excluded_from_vendor_assets():
    r=(PRODUCT/'README.md').read_text()
    for term in ('NEW original','NOT PUBLISHED','UUM-151655','UXMLSrcFixer',
                 'NOT NATIVE', 'not another missing-file checker', 'actual',
                 'no proof of paid demand'):
        assert term.lower() in r.lower(),term
    assert 'Private evaluation only' in (VENDOR/'LICENSE.md').read_text()
    assert 'AI assistance' in (VENDOR/'ThirdPartyNotices.md').read_text()
    native=(PRODUCT/'qa/HprTemplateImpactNativeQa.cs').read_text()
    for term in ('UNEXECUTED','NATIVE_TEMPLATE_IMPACT_QA=PASS',
                 'TemplateImpactScanner.Scan','SOURCE_UXML_BYTES_UNCHANGED=PASS'):
        assert term in native
    assert not (VENDOR/'Editor/HprTemplateImpactNativeQa.cs').exists()


def test_private_source_test_projects_explicit_and_remote_replayable():
    qa=PRODUCT/'qa'
    assert '!/*.csproj' in (qa/'.gitignore').read_text()
    for name in ('ContractTests.csproj','CompileAgainstInstalledEditor.csproj'):
        assert (qa/name).is_file()
        r=subprocess.run(['git','ls-files','--error-unmatch','--',str((qa/name).relative_to(ROOT))],
                         cwd=ROOT,text=True,capture_output=True)
        assert r.returncode==0,r.stderr
    source=(qa/'ContractTests.csproj').read_text()
    assert '../../uxml_reference_preflight/qa/StubUnity.cs' in source
    assert 'HprTemplateImpactNativeQa.cs' in (qa/'CompileAgainstInstalledEditor.csproj').read_text()
    script=(qa/'run_installed_unity_compile.sh').read_text()
    for ver in ('2022.3.22f1','6000.6.8f1'):
        assert ver in script
    assert 'SOURCE_REAL_UNITY_2022_AND_6_API_DLL_COMPILATION_PASS_NOT_NATIVE_EDITOR_IMPORT' in script


def test_no_root_qa_source_name_collisions_with_existing_uxml_preflight():
    assert CORE.name!='HprUxmlReferenceCore.cs'
    assert WINDOW.name!='HprUxmlReferenceWindow.cs'
    assert 'uxml_reference_preflight' in (PRODUCT/'README.md').read_text()
