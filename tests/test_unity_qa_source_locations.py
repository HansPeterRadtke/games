"""Private maintenance regression: resolve helpers without running native effects."""
from pathlib import Path
import hashlib
import re
import subprocess
import pytest

RELEASE = Path(__file__).resolve().parents[1] / "unity/tools/release"
CASES = (
    ("animation_import_preflight_bundle/qa/run_fast_enter_playmode_existing_buyer.sh",
     ("qa", "source"), "source", "animation_import_preflight_bundle/qa/HprOriginalFastEnterPlaymodeQa.cs"),
    ("animation_import_preflight_bundle/qa/run_original_scene_preview_xvfb.sh",
     ("qa", "source"), "source", "animation_import_preflight_bundle/qa/HprOriginalScenePreviewCapture.cs"),
    ("fbx_clip_identity_audit/qa/run_original_prefab_author.sh",
     ("vendor",), "vendor", "fbx_clip_identity_audit"),
    ("fbx_source_take_visibility/qa/run_official_asset_store_tools.sh",
     ("release", "runner"), "runner", "HprAssetStoreToolsValidatorRunner.cs"),
    ("fbx_source_take_visibility/qa/run_original_caption_repair_author.sh",
     ("vendor", "source", "qa"), "qa", "fbx_source_take_visibility/qa/HprOriginalSampleCaptionRepair.cs"),
    *(
        ("unitypackage_archive_preflight/qa/" + name, (directory, "first"),
         "first", "unitypackage_archive_preflight/Assets/HPRArchivePreflight/Samples/HprExample-baseline.unitypackage")
        for name, directory in (
            ("run_actual_buyer_collision_probe.sh", "qa"),
            ("run_actual_case_only_buyer_probe.sh", "qa"),
            ("run_real_case_only_serialized_reference.sh", "root"),
        )
    ),
)

@pytest.mark.parametrize("relative,variables,result,target", CASES)
def test_retired_worktree_is_not_a_source_dependency(relative, variables, result, target, tmp_path):
    p = RELEASE / relative
    text = p.read_text()
    assert "/data/src/worktrees/unity-package-boundary-audit-20261121" not in text
    subprocess.run(["bash", "-n", str(p)], check=True)
    # Execute only explicitly allowed assignment expressions. Never source or
    # launch the actual one-shot native script or its historical fixed outputs.
    assignments = []
    for key in variables:
        lines = [line for line in text.splitlines() if line.startswith(key+"=")]
        assert len(lines) == 1
        line = lines[0]
        rhs = line.split("=", 1)[1]
        assert (rhs in ('$(cd -- "$(dirname -- "$0")" && pwd)',
                        '$(cd -- "$(dirname -- "$0")/.." && pwd)',
                        '$(cd -- "$(dirname -- "$0")/../.." && pwd)',
                        '$(cd "$(dirname "$0")" && pwd)')
                or re.fullmatch(r'"\$[a-z]+/[A-Za-z0-9_./-]+"', rhs))
        assignments.append(line)
    found = subprocess.check_output(
        ["bash", "-c", "set -eu\n" + "\n".join(assignments) +
         '\nprintf "%s" "$' + result + '"', str(p)],
        cwd=tmp_path, text=True)
    actual = Path(found).resolve(strict=True)
    assert actual == (RELEASE / target).resolve(strict=True)
    if actual.suffix == ".unitypackage":
        assert actual.is_file()
        # The original bytes remain in the canonical Git source.
        pinned = subprocess.check_output(
            ["git", "-C", str(RELEASE), "show",
             "0500cdf2926ee791d2faa3fced11563ac90898df:" +
             str(actual.relative_to(RELEASE.parents[2]))])
        assert hashlib.sha256(actual.read_bytes()).digest() == hashlib.sha256(pinned).digest()
