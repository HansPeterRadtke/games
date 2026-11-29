"""Original source/package QA for private HPR Preflight Release Delta Review.

These tests cannot constitute native Unity Editor acceptance or selling rights.
"""
from pathlib import Path
import re
import subprocess

ROOT=Path(__file__).resolve().parents[1]
PRODUCT=ROOT/'unity/tools/release/project_preflight_delta'
VENDOR=PRODUCT/'Assets/HPRProjectPreflightDelta'
CORE=VENDOR/'Editor/HprPreflightDeltaCore.cs'
WINDOW=VENDOR/'Editor/HprPreflightDeltaWindow.cs'


def test_new_buyer_root_contains_original_source_and_provenance_only():
    payload=[p for p in (PRODUCT/'Assets').rglob('*') if p.is_file()]
    assert {p.name for p in payload if not p.name.endswith('.meta')} == {
        'HprPreflightDeltaCore.cs','HprPreflightDeltaWindow.cs',
        'README.md','LICENSE.md','ThirdPartyNotices.md'}
    for p in payload:
        if not p.name.endswith('.meta'):
            assert Path(str(p)+'.meta').exists(),p
    assert not (VENDOR/'qa').exists()
    assert not (VENDOR/'Editor/HprPreflightDeltaNativeQa.cs').exists()


def test_unique_original_guids_in_all_release_modules():
    metas=list((PRODUCT/'Assets').rglob('*.meta'))+[PRODUCT/'Assets.meta']
    assert len(metas)==8
    mine=[]
    for path in metas:
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',path.read_text())
        assert m,path
        mine.append(m.group(1))
    assert len(set(mine))==len(mine)
    others=set()
    for path in PRODUCT.parent.rglob('*.meta'):
        if PRODUCT in path.parents:continue
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',path.read_text(errors='replace'))
        if m: others.add(m.group(1))
    assert not (set(mine) & others)


def test_findings_diff_is_bounded_deterministic_and_readonly():
    source=CORE.read_text()
    for required in ('namespace HPR.ProjectPreflightDelta',
                     'MaximumReportFindings','MaximumDiffItems','MaximumFieldLength',
                     'sourceCoverageChanged','summaryStatusChanged',
                     'findingsTruncated','scriptScanTruncated','rendering.unverified == 0',
                     'validField' if False else 'ValidField(',
                     'NEW','CLEARED','REGRESSIONS_FOUND',
                     'INCOMPLETE','REVIEW_REQUIRED','NO_NEW_FINDINGS_WITH_LIMITS',
                     'JoinFields','StringComparer.Ordinal','occurrences',
                     'baselineUnityVersion','currentUnityVersion','baselineRenderFolder'):
        assert required in source,required
    for forbidden in ('File.WriteAllText(', 'File.Delete(', 'Directory.Delete(',
                      'AssetDatabase.SaveAssets(', 'UnityWebRequest',
                      'Process.Start(', 'FileMode.Create,'):
        assert forbidden not in source,forbidden


def test_exact_saved_json_window_is_safe_and_outside_project():
    source=WINDOW.read_text()
    for required in ('Tools/HPR/Project Preflight Delta Review',
                     'FileMode.CreateNew','MaximumInputJsonBytes',
                     'MaximumOutputJsonBytes','FileAttributes.ReparsePoint',
                     'OpenFilePanel','SaveFilePanel','JsonUtility.FromJson',
                     'OrdinaryProjectRoot','RequireOrdinaryPath(',
                     'Assets/','Locate source: ','Take(MaximumVisible)',
                     'No NEW findings were detected',
                     'sourceCoverageChanged','summaryStatusChanged'):
        assert required in source,required
    for forbidden in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.SaveAssets(',
                      'File.WriteAllText(', 'File.Delete(',
                      'UnityWebRequest','HttpClient(', 'Process.Start('):
        assert forbidden not in source,forbidden


def test_private_qa_and_authored_project_files_stay_available_on_git_main():
    qa=PRODUCT/'qa'
    assert '!/*.csproj' in (qa/'.gitignore').read_text()
    assert '../../preflight_bundle/qa/StubPreflightEditor.cs' in (qa/'ContractTests.csproj').read_text()
    for name in ('ContractTests.csproj','CompileAgainstInstalledEditor.csproj'):
        file=qa/name
        assert file.is_file()
        tracked=subprocess.run(['git','ls-files','--error-unmatch','--',str(file.relative_to(ROOT))],
                               cwd=ROOT,text=True,capture_output=True)
        assert tracked.returncode==0,tracked.stderr
    for version in ('2022.3.22f1','6000.6.8f1'):
        assert version in (qa/'run_installed_unity_compile.sh').read_text()
    assert 'HprPreflightDeltaNativeQa.cs' in (qa/'CompileAgainstInstalledEditor.csproj').read_text()
    assert 'ORIGINAL_NATIVE_BASELINE_IN_MEMORY_NEW_REGRESSION_CONSERVATIVE_REVIEW_PASS' in (qa/'ContractTests.cs').read_text()
    assert '--native-change-check' in (qa/'README.md').read_text()
    assert 'UNEXECUTED' in (qa/'HprPreflightDeltaNativeQa.cs').read_text()


def test_license_ai_and_marketplace_claims_limit_distribution():
    doc=(PRODUCT/'README.md').read_text()
    vendor=(VENDOR/'README.md').read_text()
    license=(VENDOR/'LICENSE.md').read_text()
    attribution=(VENDOR/'ThirdPartyNotices.md').read_text()
    assert 'NOT PUBLISHED' in doc and 'NOT NATIVE-ACCEPTED' in doc
    assert 'not been verified' in vendor
    assert 'Private evaluation only' in license
    assert 'OpenAI ChatGPT' in attribution
    assert 'Build Size Guard' in doc
    assert 'Project Preflight' in doc
