#!/usr/bin/env python3
"""Dependency-free validation for neutral game-asset manifests."""
import argparse
import hashlib
import json
import re
from datetime import datetime
from pathlib import Path

REQUIRED = {"asset_id", "source", "license", "units", "coordinates", "geometry",
            "materials", "collision", "lods", "provenance"}
FORMATS = {"glTF", "GLB", "FBX", "OBJ", "USD", "BLEND", "procedural"}
LICENSE_STATES = {"verified", "restricted", "unknown", "original"}
HASH_RE = re.compile(r"^[0-9a-fA-F]{64}$")


def validate_data(data):
    errors = []
    if not isinstance(data, dict):
        return ["manifest root must be an object"]
    missing = sorted(REQUIRED - data.keys())
    if missing:
        errors.append("missing fields: " + ", ".join(missing))
    for key in ("asset_id", "source"):
        if key in data and (not isinstance(data[key], str) or not data[key].strip()):
            errors.append(f"{key} must be a non-empty string")
    if data.get("units") != "meters":
        errors.append("units must be meters")

    license_data = data.get("license")
    if not isinstance(license_data, dict):
        errors.append("license must be an object")
        license_data = {}
    status = license_data.get("status")
    if status not in LICENSE_STATES:
        errors.append("license status must be explicit")
    if status == "verified" and not all(
        isinstance(license_data.get(k), str) and license_data[k].strip()
        for k in ("name", "url")
    ):
        errors.append("verified license requires name and source URL")

    coords = data.get("coordinates")
    if not isinstance(coords, dict):
        errors.append("coordinates must be an object")
        coords = {}
    if coords.get("up") != "Y":
        errors.append("coordinates.up must be the neutral Y-up convention")
    if coords.get("forward") != "Z":
        errors.append("coordinates.forward must be the neutral Z-forward convention")
    if coords.get("handedness") != "right":
        errors.append("coordinates.handedness must be the neutral right-handed convention")

    geometry = data.get("geometry")
    if not isinstance(geometry, dict):
        errors.append("geometry must be an object")
        geometry = {}
    if geometry.get("format") not in FORMATS:
        errors.append("geometry.format is unsupported")
    for key in ("vertex_count", "triangle_count"):
        value = geometry.get(key)
        if not isinstance(value, int) or isinstance(value, bool) or value < 0:
            errors.append(f"geometry.{key} must be a non-negative integer")
    bounds = geometry.get("bounds_m")
    if bounds is not None and (
        not isinstance(bounds, list) or len(bounds) != 3 or
        any(not isinstance(v, (int, float)) or isinstance(v, bool) or v < 0 for v in bounds)
    ):
        errors.append("geometry.bounds_m must contain three non-negative numbers")

    materials = data.get("materials")
    if not isinstance(materials, list):
        errors.append("materials must be an array")
    else:
        for index, material in enumerate(materials):
            if not isinstance(material, dict) or not material.get("name"):
                errors.append(f"materials[{index}] requires a name")

    collision = data.get("collision")
    if not isinstance(collision, dict) or collision.get("mode") not in {
        "none", "convex", "decomposed", "primitive", "custom"
    }:
        errors.append("collision.mode is missing or unsupported")

    lods = data.get("lods")
    if not isinstance(lods, list) or not lods:
        errors.append("at least one LOD record is required")
    else:
        seen = set()
        for index, lod in enumerate(lods):
            if not isinstance(lod, dict):
                errors.append(f"lods[{index}] must be an object")
                continue
            level = lod.get("level")
            triangles = lod.get("triangle_count")
            distance = lod.get("switch_distance_m")
            hysteresis = lod.get("hysteresis_m", 0)
            if not isinstance(level, int) or level < 0 or level in seen:
                errors.append(f"lods[{index}].level must be a unique non-negative integer")
            else:
                seen.add(level)
            if not isinstance(triangles, int) or triangles < 0:
                errors.append(f"lods[{index}].triangle_count must be non-negative")
            if not isinstance(distance, (int, float)) or distance < 0:
                errors.append(f"lods[{index}].switch_distance_m must be non-negative")
            if not isinstance(hysteresis, (int, float)) or hysteresis < 0:
                errors.append(f"lods[{index}].hysteresis_m must be non-negative")

    provenance = data.get("provenance")
    if not isinstance(provenance, dict):
        errors.append("provenance must be an object")
        provenance = {}
    if not isinstance(provenance.get("creator"), str) or not provenance["creator"].strip():
        errors.append("provenance.creator is required")
    created = provenance.get("created_utc")
    if not isinstance(created, str):
        errors.append("provenance.created_utc is required")
    else:
        try:
            datetime.fromisoformat(created.replace("Z", "+00:00"))
        except ValueError:
            errors.append("provenance.created_utc must be ISO-8601")
    digest = provenance.get("content_hash_sha256")
    source_digest = provenance.get("source_identity_sha256")
    if digest is None and source_digest is None:
        errors.append("provenance must contain content_hash_sha256 or source_identity_sha256")
    if geometry.get("format") != "procedural" and digest is None:
        errors.append("non-procedural exchange assets require content_hash_sha256")
    if digest is not None and not HASH_RE.fullmatch(str(digest)):
        errors.append("provenance.content_hash_sha256 must be 64 hexadecimal characters")
    if source_digest is not None and not HASH_RE.fullmatch(str(source_digest)):
        errors.append("provenance.source_identity_sha256 must be 64 hexadecimal characters")
    return errors


def validate(path):
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as exc:
        return [f"cannot read valid JSON: {exc}"]
    errors = validate_data(data)
    # The exporter's sidecar naming convention is <file>.manifest.json.
    # Never mistake a syntactically valid digest for verified file bytes.
    if path.name.endswith(".manifest.json") and data.get("geometry", {}).get("format") != "procedural":
        payload = path.with_name(path.name[:-len(".manifest.json")] + "." +
                                 str(data.get("geometry", {}).get("format", "")).lower())
        if not payload.is_file():
            errors.append(f"exchange payload missing: {payload.name}")
        elif not errors:
            digest = hashlib.sha256()
            with payload.open("rb") as stream:
                for block in iter(lambda: stream.read(1024 * 1024), b""):
                    digest.update(block)
            if digest.hexdigest().lower() != data["provenance"]["content_hash_sha256"].lower():
                errors.append("exchange payload SHA-256 does not match manifest")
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
