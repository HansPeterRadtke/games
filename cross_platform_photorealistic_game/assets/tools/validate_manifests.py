#!/usr/bin/env python3
"""Dependency-free checks for required asset provenance and interchange metadata."""
import argparse
import json
from pathlib import Path

REQUIRED = {"asset_id", "source", "license", "units", "coordinates", "geometry",
            "materials", "collision", "lods", "provenance"}

def validate(path):
    data = json.loads(path.read_text(encoding="utf-8"))
    errors = []
    missing = sorted(REQUIRED - data.keys())
    if missing:
        errors.append("missing fields: " + ", ".join(missing))
    if data.get("units") != "meters":
        errors.append("units must be meters")
    lic = data.get("license", {})
    if lic.get("status") not in {"verified", "restricted", "unknown", "original"}:
        errors.append("license status must be explicit")
    if lic.get("status") == "verified" and not (lic.get("name") and lic.get("url")):
        errors.append("verified license requires name and source URL")
    coords = data.get("coordinates", {})
    if not all(coords.get(k) for k in ("up", "forward", "handedness")):
        errors.append("coordinate convention is incomplete")
    geometry = data.get("geometry", {})
    if geometry.get("vertex_count", -1) < 0 or geometry.get("triangle_count", -1) < 0:
        errors.append("geometry counts must be non-negative")
    if not data.get("lods"):
        errors.append("at least one LOD record is required")
    for lod in data.get("lods", []):
        if lod.get("hysteresis_m", 0) < 0:
            errors.append("LOD hysteresis cannot be negative")
    provenance = data.get("provenance", {})
    if not provenance.get("creator") or not provenance.get("created_utc"):
        errors.append("creator and creation timestamp are required")
    return errors

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("paths", nargs="+", type=Path)
    args = parser.parse_args()
    failed = False
    for path in args.paths:
        errors = validate(path)
        if errors:
            failed = True
            for error in errors:
                print(f"FAIL {path}: {error}")
        else:
            print(f"PASS {path}")
    return 1 if failed else 0

if __name__ == "__main__":
    raise SystemExit(main())
