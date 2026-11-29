#!/usr/bin/env python3
"""Verify exact native Unity screenshot crops without altering original images.

Private producer / seller technical screenshot QA. NOT an asset-store listing
generator and NOT native Unity Editor acceptance of any new product.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
from typing import Any

from PIL import Image, ImageChops

DEFAULT_ROOT = Path("/data/var/marketplace-account-setup/unity-producer-current")
MAX_IMAGE_BYTES = 24 * 1024 * 1024
MAX_IMAGE_PIXELS = 20_000_000
MAX_FILES = 12


class EvidenceFailure(ValueError):
    """A provenance or pixel-integrity requirement was not met."""


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as file:
        while chunk := file.read(1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def strict_original_file(raw: str, allowed_root: Path) -> Path:
    if not isinstance(raw, str):
        raise EvidenceFailure("A source/crop path is not a string.")
    file = Path(raw)
    if not file.is_absolute() or ".." in file.parts:
        raise EvidenceFailure("Paths must be absolute and cannot contain traversal segments.")
    try:
        root = allowed_root.resolve(strict=True)
    except (FileNotFoundError, OSError) as e:
        raise EvidenceFailure("Approved evidence root is inaccessible.") from e
    current = file
    while True:
        if current.is_symlink():
            raise EvidenceFailure("Evidence paths cannot pass through symlinks.")
        if current == allowed_root or current == root:
            break
        if current == current.parent:
            raise EvidenceFailure("Evidence path is outside the approved root.")
        current = current.parent
    try:
        resolved = file.resolve(strict=True)
    except (FileNotFoundError, OSError) as e:
        raise EvidenceFailure("Evidence file is missing or not a regular file.") from e
    if not resolved.is_relative_to(root) or not resolved.is_file():
        raise EvidenceFailure("Evidence file is outside the approved root or not a file.")
    if resolved.stat().st_size > MAX_IMAGE_BYTES:
        raise EvidenceFailure("Evidence image exceeds the maximum input size.")
    return resolved


def verified_dimensions(raw: Any, label: str) -> tuple[int, int]:
    if not isinstance(raw, list) or len(raw) != 2:
        raise EvidenceFailure(label + " must contain two dimensions.")
    if any(type(n) is not int or n < 1 or n > 8192 for n in raw):
        raise EvidenceFailure(label + " has an invalid dimension.")
    if raw[0] * raw[1] > MAX_IMAGE_PIXELS:
        raise EvidenceFailure(label + " has too many pixels.")
    return raw[0], raw[1]


def verify_one(record: dict[str, Any], allowed_root: Path) -> None:
    src = strict_original_file(record.get("original"), allowed_root)
    crop = strict_original_file(record.get("file"), allowed_root)
    if src == crop:
        raise EvidenceFailure("Original screenshot and crop must be distinct files.")
    for key, path in (("original_sha256", src), ("file_sha256", crop)):
        expected = record.get(key)
        if (not isinstance(expected, str) or len(expected) != 64 or
                not all(c in "0123456789abcdef" for c in expected)):
            raise EvidenceFailure(key + " is not a SHA-256 hex digest.")
        if sha256(path) != expected:
            raise EvidenceFailure("Screenshot bytes differ from recorded SHA-256: " + key)
    source_size = verified_dimensions(record.get("original_size_px"), "Original dimensions")
    crop_size = verified_dimensions(record.get("crop_size_px"), "Crop dimensions")
    box = record.get("box_left_upper_right_lower")
    if not isinstance(box, list) or len(box) != 4 or any(type(v) is not int for v in box):
        raise EvidenceFailure("Crop coordinates are not four exact integers.")
    left, top, right, bottom = box
    if not (0 <= left < right <= source_size[0] and
            0 <= top < bottom <= source_size[1] and
            (right - left, bottom - top) == crop_size):
        raise EvidenceFailure("Crop box is outside source dimensions or mismatches output.")
    try:
        with Image.open(src) as source, Image.open(crop) as actual:
            if source.format != "PNG" or actual.format != "PNG":
                raise EvidenceFailure("Only original PNG images can be verified as exact crops.")
            if source.size != source_size or actual.size != crop_size:
                raise EvidenceFailure("Current PNG size differs from recorded evidence.")
            # Compare RGBA so transparent pixels cannot be invisibly altered.
            expected = source.crop(tuple(box)).convert("RGBA")
            got = actual.convert("RGBA")
            if ImageChops.difference(expected, got).getbbox() is not None:
                raise EvidenceFailure("Crop image has pixels not present in original screenshot.")
    except (OSError, Image.DecompressionBombError) as e:
        raise EvidenceFailure("Unable to read a bounded original PNG image.") from e


def verify_manifest(manifest_path: str, allowed_root: str) -> int:
    base = Path(allowed_root)
    manifest = strict_original_file(manifest_path, base)
    if manifest.stat().st_size > 1024 * 1024:
        raise EvidenceFailure("Screenshot provenance manifest is too large.")
    try:
        data = json.loads(manifest.read_text())
    except (ValueError, UnicodeDecodeError) as e:
        raise EvidenceFailure("Screenshot provenance JSON cannot be parsed.") from e
    images = data.get("outputs") if isinstance(data, dict) else None
    if not isinstance(images, list) or not 1 <= len(images) <= MAX_FILES:
        raise EvidenceFailure("Screenshot evidence contains no bounded list of images.")
    for item in images:
        if not isinstance(item, dict):
            raise EvidenceFailure("A screenshot record is not an object.")
        verify_one(item, base)
    return len(images)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--allowed-root", default=str(DEFAULT_ROOT))
    args = parser.parse_args()
    try:
        count = verify_manifest(args.manifest, args.allowed_root)
    except EvidenceFailure as err:
        print("UNITY_SCREENSHOT_PIXEL_PROVENANCE_FAIL:", err)
        return 1
    print("UNITY_SCREENSHOT_EXACT_NATIVE_CROP_PROVENANCE_PASS", count)
    print("ONLY_EXISTING_ORIGINAL_NATIVE_EDITOR_IMAGES_VERIFIED; NOT_NEW_NATIVE_ACCEPTANCE")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
