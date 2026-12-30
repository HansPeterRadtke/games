import copy
import hashlib
import tempfile
import importlib.util
import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location(
    "manifest_validator", ROOT / "assets/tools/validate_manifests.py"
)
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)


class ManifestContractTests(unittest.TestCase):
    def setUp(self):
        self.valid = json.loads(
            (ROOT / "assets/schema/primitive-workshop.manifest.json").read_text()
        )

    def test_project_blockout_manifest_is_valid(self):
        self.assertEqual(MODULE.validate_data(self.valid), [])

    def test_unknown_license_is_allowed_but_not_misrepresented(self):
        data = copy.deepcopy(self.valid)
        data["license"] = {"name": "unverified source", "status": "unknown"}
        self.assertEqual(MODULE.validate_data(data), [])

    def test_verified_license_requires_source_url(self):
        data = copy.deepcopy(self.valid)
        data["license"] = {"name": "CC-BY", "status": "verified"}
        self.assertTrue(any("source URL" in e for e in MODULE.validate_data(data)))

    def test_rejects_invalid_coordinate_convention(self):
        data = copy.deepcopy(self.valid)
        data["coordinates"]["handedness"] = "left"
        self.assertTrue(any("neutral right-handed" in e for e in MODULE.validate_data(data)))

    def test_rejects_noncanonical_up_axis(self):
        data = copy.deepcopy(self.valid)
        data["coordinates"]["up"] = "Z"
        self.assertTrue(any("neutral Y-up" in e for e in MODULE.validate_data(data)))

    def test_rejects_noncanonical_forward_axis(self):
        data = copy.deepcopy(self.valid)
        data["coordinates"]["forward"] = "X"
        self.assertTrue(any("neutral Z-forward" in e for e in MODULE.validate_data(data)))

    def test_rejects_negative_lod_hysteresis(self):
        data = copy.deepcopy(self.valid)
        data["lods"][0]["hysteresis_m"] = -0.1
        self.assertTrue(any("hysteresis" in e for e in MODULE.validate_data(data)))

    def test_rejects_duplicate_lod_levels(self):
        data = copy.deepcopy(self.valid)
        data["lods"].append(copy.deepcopy(data["lods"][0]))
        self.assertTrue(any("unique" in e for e in MODULE.validate_data(data)))

    def test_rejects_non_integer_geometry_counts(self):
        data = copy.deepcopy(self.valid)
        data["geometry"]["triangle_count"] = 1.5
        self.assertTrue(any("triangle_count" in e for e in MODULE.validate_data(data)))

    def test_rejects_missing_provenance_hash(self):
        data = copy.deepcopy(self.valid)
        data["provenance"].pop("content_hash_sha256", None)
        data["provenance"].pop("source_identity_sha256", None)
        self.assertTrue(any("content_hash_sha256 or source_identity_sha256" in e for e in MODULE.validate_data(data)))

    def test_rejects_bad_provenance_hash(self):
        data = copy.deepcopy(self.valid)
        data["provenance"]["content_hash_sha256"] = "not-a-hash"
        self.assertTrue(any("64 hexadecimal" in e for e in MODULE.validate_data(data)))

    def test_accepts_procedural_source_identity_hash(self):
        data = copy.deepcopy(self.valid)
        data["provenance"].pop("content_hash_sha256", None)
        data["provenance"]["source_identity_sha256"] = "a" * 64
        self.assertEqual(MODULE.validate_data(data), [])

    def test_malformed_exchange_manifest_returns_errors_not_exception(self):
        with tempfile.TemporaryDirectory() as folder:
            manifest = Path(folder) / "broken.manifest.json"
            for broken in ({"geometry": None, "provenance": None},
                           {"geometry": [], "provenance": []},
                           {"geometry": "GLB", "provenance": "bad"}):
                manifest.write_text(json.dumps(broken))
                self.assertTrue(MODULE.validate(manifest))

    def test_exchange_rejects_non_sidecar_name(self):
        with tempfile.TemporaryDirectory() as folder:
            manifest = Path(folder) / "bad.json"
            data = copy.deepcopy(self.valid)
            data["geometry"]["format"] = "GLB"
            data["provenance"]["content_hash_sha256"] = "a" * 64
            manifest.write_text(json.dumps(data))
            self.assertTrue(any("sidecar filename" in e for e in MODULE.validate(manifest)))

    def test_exchange_requires_content_hash(self):
        data = copy.deepcopy(self.valid)
        data["geometry"]["format"] = "GLB"
        self.assertTrue(any("require content_hash_sha256" in e for e in MODULE.validate_data(data)))

    def test_exchange_payload_hash_checked(self):
        with tempfile.TemporaryDirectory() as folder:
            payload = Path(folder) / "test.glb"
            manifest = Path(folder) / "test.manifest.json"
            payload.write_bytes(b"valid example exchange bytes")
            data = copy.deepcopy(self.valid)
            data["geometry"]["format"] = "GLB"
            data["provenance"]["content_hash_sha256"] = hashlib.sha256(payload.read_bytes()).hexdigest()
            manifest.write_text(json.dumps(data))
            self.assertEqual(MODULE.validate(manifest), [])
            payload.write_bytes(b"tampered example exchange bytes")
            self.assertTrue(any("does not match" in e for e in MODULE.validate(manifest)))
            payload.unlink()
            self.assertTrue(any("payload missing" in e for e in MODULE.validate(manifest)))

    def test_rejects_invalid_timestamp(self):
        data = copy.deepcopy(self.valid)
        data["provenance"]["created_utc"] = "yesterday"
        self.assertTrue(any("ISO-8601" in e for e in MODULE.validate_data(data)))


if __name__ == "__main__":
    unittest.main(verbosity=2)
