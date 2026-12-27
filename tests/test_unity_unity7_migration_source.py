from pathlib import Path

ROOT = Path(__file__).parents[1]
SCANNER = ROOT / 'unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprUnity7MigrationScanner.cs'
WINDOW = ROOT / 'unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs'


def test_scanner_exists_and_uses_conservative_review_rules():
    s = SCANNER.read_text()
    for token in (
        'CORECLR_MANAGED_DEBUGGER',
        'CORECLR_APPDOMAIN_GETASSEMBLIES',
        'CORECLR_APPDOMAIN_DOMAINUNLOAD',
        'CORECLR_BINARYFORMATTER',
        'CORECLR_MONOPOSIX_PINVOKE',
        'UNITY7_SURFACE_SHADER',
        'UNITY7_DOTS_JOURNALING',
        'UNITY7_DOTS_HIERARCHY_MENU',
        'UNITY7_PROGRESSIVE_CPU',
        'UNITY7_OPTIX_DENOISER',
    ):
        assert token in s
    assert 'NO_ISSUES_IN_CHECKED_CONTRACTS' in s
    assert 'filesSkipped' in s


def test_project_preflight_exposes_unity7_area_and_combines_status():
    s = WINDOW.read_text()
    assert '"Unity 7"' in s
    assert 'HprUnity7MigrationReport unity7' in s
    assert 'HprUnity7MigrationScanner.Scan(project)' in s
    assert 'Classify(report.input,report.animator,report.rendering,report.pipeline,report.unity7)' in s
    assert 'add(5,f.severity,f.code,f.assetPath' in s


def test_meta_identity_exists():
    meta = Path(str(SCANNER) + '.meta')
    text = meta.read_text()
    assert 'guid: ' in text
