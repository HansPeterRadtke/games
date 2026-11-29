"""Exact-pixel screenshot provenance guards for private Unity seller media.

Synthetic evidence only. No Unity Editor execution or product publication.
"""
import hashlib
import importlib.util
import json
from pathlib import Path

from PIL import Image
import pytest

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "unity/tools/release/preflight_bundle/qa/verify_native_screenshot_crop_provenance.py"
SPEC = importlib.util.spec_from_file_location("unity_photo_verify_private", SOURCE)
CHECK = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CHECK)


def sha(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def original_fixture(tmp_path):
    root = tmp_path / "private"
    root.mkdir()
    source = root / "native-editor-original.png"
    crop = root / "crop-private-only.png"
    picture = Image.new("RGBA", (48, 32))
    for y in range(32):
        for x in range(48):
            picture.putpixel((x, y),
                             ((x * 11 + y) % 256, (x * 4 + y * 3) % 256,
                              (x + y * 23) % 256, 128 if x % 7 == 0 else 255))
    picture.save(source, "PNG")
    coords = [6, 8, 32, 26]
    picture.crop(tuple(coords)).save(crop, "PNG")
    record = {
        "original": str(source), "original_sha256": sha(source),
        "original_size_px": [48, 32],
        "file": str(crop), "file_sha256": sha(crop),
        "box_left_upper_right_lower": coords,
        "crop_size_px": [26, 18],
        "rgb_pixels_equal_to_original_crop": True,
    }
    manifest = root / "provenance.json"
    manifest.write_text(json.dumps({"outputs": [record]}))
    return root, source, crop, manifest, record


def test_exact_pixel_and_hash_valid_provenance(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    before = (sha(source), sha(crop))
    assert CHECK.verify_manifest(str(manifest), str(root)) == 1
    assert (sha(source), sha(crop)) == before


def test_original_png_content_change_detected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    with Image.open(source) as picture:
        mutated = picture.copy()
    mutated.putpixel((10, 11), (0, 0, 0, 0))
    mutated.save(source)
    with pytest.raises(CHECK.EvidenceFailure, match="SHA-256"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_cropped_png_change_even_with_matching_new_hash_detected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    with Image.open(crop) as picture:
        mutated = picture.copy()
    mutated.putpixel((2, 3), (22, 44, 66, 77))
    mutated.save(crop)
    record["file_sha256"] = sha(crop)
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="pixels not present"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_misleading_shifted_box_cannot_verify(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    record["box_left_upper_right_lower"] = [7, 8, 33, 26]
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="pixels not present"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_illegal_box_dimension_or_traversal_rejected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    record["box_left_upper_right_lower"] = [6, 8, 33, 26]
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="Crop box"):
        CHECK.verify_manifest(str(manifest), str(root))
    record["box_left_upper_right_lower"] = [6, 8, 32, 26]
    record["file"] = str(root / ".." / "private" / "crop-private-only.png")
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="traversal"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_symlinked_evidence_output_rejected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    alias = root / "aliased.png"
    alias.symlink_to(crop)
    record["file"] = str(alias)
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="symlinks"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_outside_approved_source_root_rejected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    foreign = tmp_path / "external-native.png"
    foreign.write_bytes(source.read_bytes())
    record["original"] = str(foreign)
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="outside the approved root"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_provenance_not_allowed_to_be_same_source_and_output(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    record["file"] = str(source)
    record["file_sha256"] = sha(source)
    record["crop_size_px"] = [48, 32]
    record["box_left_upper_right_lower"] = [0, 0, 48, 32]
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="distinct"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_non_png_image_detected_even_when_hash_updated(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    output = root / "looks-like-native.png"
    with Image.open(crop) as picture:
        picture.convert("RGB").save(output, format="JPEG")
    record["file"] = str(output)
    record["file_sha256"] = sha(output)
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="Only original PNG"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_empty_or_unbounded_evidence_list_rejected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    manifest.write_text(json.dumps({"outputs": []}))
    with pytest.raises(CHECK.EvidenceFailure, match="no bounded list"):
        CHECK.verify_manifest(str(manifest), str(root))
    manifest.write_text(json.dumps({"outputs": [record] * 13}))
    with pytest.raises(CHECK.EvidenceFailure, match="no bounded list"):
        CHECK.verify_manifest(str(manifest), str(root))


def test_wrong_original_dimensions_or_png_size_rejected(tmp_path):
    root, source, crop, manifest, record = original_fixture(tmp_path)
    record["original_size_px"] = [50, 32]
    manifest.write_text(json.dumps({"outputs": [record]}))
    with pytest.raises(CHECK.EvidenceFailure, match="PNG size differs"):
        CHECK.verify_manifest(str(manifest), str(root))
