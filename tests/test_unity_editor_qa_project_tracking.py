"""Maintenance contract: first-party Unity QA .csproj must never disappear from Git.

Unity normally generates and ignores C# project files, but the two first-party
private QA harnesses require their *hand-authored* .csproj in Git for replay.
No native Unity Editor is run here.
"""
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[1]
QAS = (
    "unity/tools/release/prefab_override_risk_gate/qa",
    "unity/tools/release/playable_director_binding_audit/qa",
    "unity/tools/release/uxml_reference_preflight/qa",
    "unity/tools/release/uxml_template_impact_map/qa",
    "unity/tools/release/prefab_source_chain_preflight/qa",
    "unity/tools/release/preflight_bundle/qa",
    "unity/tools/release/project_preflight_delta/qa",
    "unity/tools/release/warehouse_junction_scheduler/qa",
    "unity/tools/release/timeline_signal_contract_audit/qa",
    "unity/tools/release/cargo_contact_sequence/qa",
    "unity/tools/release/deterministic_cue_clock/qa",
)


def git(*args):
    return subprocess.run(("git", *args), cwd=ROOT, capture_output=True, text=True)


def test_tracked_hand_authored_qa_project_definitions():
    for root in QAS:
        path = ROOT / root
        assert path.joinpath(".gitignore").is_file()
        source = path.joinpath(".gitignore").read_text()
        assert "!/*.csproj" in source
        for name in ("ContractTests.csproj", "CompileAgainstInstalledEditor.csproj"):
            file = path / name
            assert file.is_file() and file.stat().st_size > 50
            tracked = git("ls-files", "--error-unmatch", "--", f"{root}/{name}")
            assert tracked.returncode == 0, tracked.stderr


def test_future_hand_authored_qa_projects_not_hidden_by_unity_generated_ignore():
    for root in QAS:
        hypothetical = f"{root}/FutureFirstPartyQa.csproj"
        ignored = git("check-ignore", "-q", "--no-index", "--", hypothetical)
        assert ignored.returncode == 1, (hypothetical, ignored.stderr)
