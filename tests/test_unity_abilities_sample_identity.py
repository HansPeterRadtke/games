"""Protect editable Package Manager demo copies and installed package identities."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
PACKAGE = ROOT / "unity/packages/com.hpr.abilities"
ORIGINAL = PACKAGE / "Demo"
SAMPLE = PACKAGE / "Samples~/Demo"
NAMES = ("AbilitiesDemo.unity", "RepairPulse.asset", "RepairPulseEffect.asset",
         "ShockPulse.asset", "ShockPulseEffect.asset")


def guid(path):
    match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(), re.M)
    assert match, path
    return match.group(1)


def test_abilities_sample_has_its_own_stable_asset_references():
    old = {name: guid(ORIGINAL / (name + ".meta")) for name in NAMES}
    new = {name: guid(SAMPLE / (name + ".meta")) for name in NAMES}
    assert len(set(old.values()) | set(new.values())) == 10
    for name in NAMES:
        expected = (ORIGINAL / name).read_bytes()
        for other in NAMES:
            expected = expected.replace(("guid: " + old[other]).encode(),
                                        ("guid: " + new[other]).encode())
        assert (SAMPLE / name).read_bytes() == expected, name

    scene = (SAMPLE / "AbilitiesDemo.unity").read_text()
    for name in ("RepairPulse", "ShockPulse"):
        assert "guid: " + new[name + ".asset"] in scene
        definition = (SAMPLE / (name + ".asset")).read_text()
        assert "guid: " + new[name + "Effect.asset"] in definition
    assert not list(SAMPLE.glob("*.cs"))
