"""Minimum declaration of the exact existing private dependency closure."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "unity/packages"

def test_three_package_minimum_metadata():
    data = {}
    for short in ("abilities", "stats", "eventbus"):
        name = "com.hpr." + short
        data[short] = json.loads((ROOT / name / "package.json").read_text())
        assert data[short]["name"] == name
        assert data[short]["version"] == "0.1.0"
        assert data[short]["unity"] == "6000.4"
        assert data[short]["unityRelease"] == "0f1"
    assert data["abilities"]["dependencies"] == {
        "com.hpr.eventbus": "0.1.0",
        "com.hpr.stats": "0.1.0",
        "com.unity.ugui": "2.0.0",
    }
    assert data["stats"]["dependencies"] == {"com.hpr.eventbus": "0.1.0"}
    assert data["eventbus"]["dependencies"] == {}
