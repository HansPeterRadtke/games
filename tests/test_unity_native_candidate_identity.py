"""Private archive QA. Generated tar data is never a genuine Unity export."""
import hashlib
import io
import json
import re
import shutil
import stat
import sys
import tarfile
import zipfile
from pathlib import Path

import pytest

REPO = Path(__file__).resolve().parents[1]
QA = REPO / "unity/tools/release/native_candidate_qa"
sys.path.insert(0, str(QA))
import verify_candidate as V


def source_files(kind):
    if kind in ("production-flow-v013", "input-contracts-v5", "input-contracts-v6"):
        product = "input_action_contract_audit" if kind in ("input-contracts-v5","input-contracts-v6") else "production_flow_lab"
        root = REPO / "unity/tools/release" / product / "Assets"
        return {"Assets/" + p.relative_to(root).as_posix(): p.read_bytes()
                for p in root.rglob("*") if p.is_file()}
    if kind in ("production-flow", "production-flow-v011", "production-flow-v012"):
        # Historical structural test fixture, not actual historical source or
        # native acceptance. Do not silently use today's expanded vendor tree.
        root = V.SCOPES[kind][0]
        dirs = [root, root + "/Editor"]
        files = {root + "/Editor/HprProductionFlowCore.cs": b"// synthetic historical core\n",
                 root + "/Editor/HprProductionFlowWindow.cs": b"// synthetic historical window\n"}
        for doc in ("README.md", "LICENSE.md", "ThirdPartyNotices.md"):
            files[root + "/" + doc] = ("synthetic historical fixture " + kind + "\n").encode()
        for target in list(files) + dirs:
            files[target + ".meta"] = (b"fileFormatVersion: 2\nguid: " +
                hashlib.sha256((kind + ":" + target).encode()).hexdigest()[:32].encode() + b"\n")
        assert len(files) == 12
        return files
    # A generated private test fixture with the exact five-root structure
    # and counts. It is not the real candidate or native acceptance proof.
    root = V.SCOPES[kind][0]
    dirs = [root]
    files = {}
    modules = ["HPRInputReadiness", "HPRAnimatorContract", "HPRRenderReadiness",
               "HPRProjectPreflight", "HPRInputActionContracts"]
    for n in modules:
        module = root + "/" + n
        dirs.extend((module, module + "/Editor"))
        files[module + "/Editor/Code.cs"] = b"// synthetic\n"
        files[module + "/README.md"] = b"synthetic readme\n"
    for n in ("HPRRenderReadiness", "HPRProjectPreflight", "HPRInputActionContracts"):
        for doc in ("LICENSE.md", "ThirdPartyNotices.md"):
            files[root + "/" + n + "/" + doc] = b"private synthetic\n"
    files[root + "/START_HERE.md"] = b"synthetic guide\n"
    assert len(files) == 17 and len(dirs) == 11
    for target in list(files) + dirs:
        raw = b"fileFormatVersion: 2\nguid: " + hashlib.sha256(target.encode()).hexdigest()[:32].encode() + b"\n"
        files[target + ".meta"] = raw
    return files


def make_zip(path, files, extra=None):
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        for name, raw in sorted(files.items()):
            z.writestr(name, raw)
        if extra:
            z.writestr(*extra)


def manifest_record(kind, private, files, archive):
    rows = [{"path": n, "bytes": len(b), "sha256": V.sha(b)}
            for n, b in sorted(files.items())]
    common = {"commercial_distribution": False, "public_listing": False,
              "source_archive": str(archive), "source_sha256": V.sha(archive.read_bytes())}
    if kind in ("optional-preflight", "optional-preflight-v6"):
        common.update(revision={"optional-preflight":"v6-base-plus-v4-optional",
                                "optional-preflight-v6":"v6-base-plus-v6-optional"}[kind],
                      status="PRIVATE_SOURCE_ONLY_NOT_NATIVE_ACCEPTANCE_NOT_PUBLISHED",
                      native_revision_acceptance=False, asset_guids=28, files=rows)
    elif kind in ("input-contracts-v5","input-contracts-v6"):
        common.update(revision={"input-contracts-v5":"v5-direct-prefab-fields","input-contracts-v6":"v6-readable-opt-in"}[kind],
                      status="PRIVATE_SOURCE_ONLY_NOT_NATIVE_ACCEPTANCE_NOT_PUBLISHED",
                      native_revision_acceptance=False, asset_guids=6, files=rows)
    else:
        common.update(product="HPR Production Flow Lab", version={"production-flow":"0.1.0","production-flow-v011":"0.1.1","production-flow-v012":"0.1.2","production-flow-v013":"0.1.3"}[kind],
                      source_status="PRIVATE_SOURCE_TESTED_NOT_NATIVE_ACCEPTED_NOT_PUBLISHED",
                      native_editor_acceptance=False, source_files=rows)
    return common


def write_native(path, assets, mutate=None, extra=None):
    with tarfile.open(path, "w:gz") as t:
        root = tarfile.TarInfo("./")
        root.type = tarfile.DIRTYPE
        t.addfile(root)
        for name, (guid, meta, payload) in assets.items():
            folder = tarfile.TarInfo(guid)
            folder.type = tarfile.DIRTYPE
            t.addfile(folder)
            entries = {"pathname": name.encode(), "asset.meta": meta}
            if payload is not None:
                entries["asset"] = payload
            for key, raw in entries.items():
                target = guid + "/" + key
                if mutate:
                    raw = mutate(target, raw)
                    if raw is None:
                        continue
                m = tarfile.TarInfo(target)
                m.size = len(raw)
                t.addfile(m, io.BytesIO(raw))
        if extra:
            m, raw = extra
            t.addfile(m, io.BytesIO(raw) if raw is not None else None)


@pytest.fixture(params=list(V.SCOPES))
def candidate(tmp_path, request):
    kind = request.param
    private, work = tmp_path / "private", tmp_path / "work"
    private.mkdir()
    work.mkdir()
    buyer = work / "buyer"
    buyer.mkdir()
    (buyer / "Assets").mkdir()
    files = source_files(kind)
    archive = private / "source.zip"
    make_zip(archive, files)
    manifest = private / "manifest.json"
    manifest.write_text(json.dumps(manifest_record(kind, private, files, archive)))
    pin = V.sha(manifest.read_bytes())
    V.materialize(kind, manifest, pin, buyer, private=private, work=work)
    root, _, assets, _ = V.source(kind, manifest, pin, private)
    native = private / "synthetic.unitypackage"
    write_native(native, assets)
    return kind, private, work, buyer, manifest, pin, native, files, assets, root


def verify(c):
    k, p, w, b, m, pin, n, *_ = c
    return V.verify(k, m, pin, n, b, private=p, work=w)


def test_exact_source_tar_and_import_identity(candidate):
    k, p, w, b, m, pin, n, files, assets, root = candidate
    r = verify(candidate)
    assert r["files"] == len(files) and r["asset_guids"] == len(assets)
    assert r["native_behavior_certified"] is False
    assert r["commercial_distribution"] is False
    assert r["native_archive_sha256"] == V.sha(n.read_bytes())


def test_refuse_tampered_pinned_manifest(candidate):
    k, p, w, b, m, pin, n, *_ = candidate
    m.write_bytes(m.read_bytes() + b"\n")
    with pytest.raises(ValueError, match="Manifest pin"):
        verify(candidate)


def test_source_zip_tampered(candidate):
    k, p, w, b, m, pin, n, *_ = candidate
    z = p / "source.zip"
    z.write_bytes(z.read_bytes() + b"tampered")
    with pytest.raises(ValueError, match="ZIP differs"):
        verify(candidate)


def test_no_overwrite_author(candidate):
    k, p, w, b, m, pin, n, files, *_ = candidate
    original = next(iter(files))
    with pytest.raises(ValueError, match="must be empty"):
        V.materialize(k, m, pin, b, private=p, work=w)
    assert (b / original).read_bytes() == files[original]


def test_import_payload_mutation(candidate):
    k, p, w, b, m, pin, n, files, *_ = candidate
    name = next(x for x in files if x.endswith(".cs"))
    (b / name).write_bytes(b"modified")
    with pytest.raises(ValueError, match="Imported bytes differ"):
        verify(candidate)


def test_import_meta_mutation(candidate):
    k, p, w, b, m, pin, n, files, *_ = candidate
    name = next(x for x in files if x.endswith(".meta"))
    (b / name).write_bytes(files[name] + b"\n")
    with pytest.raises(ValueError, match="Imported bytes differ"):
        verify(candidate)


def test_import_extra_directory(candidate):
    *_, root = candidate
    buyer = candidate[3]
    (buyer / root / "extra").mkdir()
    with pytest.raises(ValueError, match="Unexpected buyer asset tree"):
        verify(candidate)


def test_symlink_import(candidate):
    k, p, w, b, m, pin, n, files, *_ = candidate
    name = next(x for x in files if x.endswith(".cs"))
    original = b / name
    saved = w / "saved"
    saved.write_bytes(original.read_bytes())
    original.unlink()
    original.symlink_to(saved)
    with pytest.raises(ValueError, match="Linked imported asset"):
        verify(candidate)


def test_native_payload_mismatch(candidate):
    *_, n, files, assets, root = candidate
    write_native(n, assets, lambda name, raw: b"tampered" if name.endswith("/asset") else raw)
    with pytest.raises(ValueError, match="Native asset bytes differ"):
        verify(candidate)


def test_native_missing_meta(candidate):
    *_, n, files, assets, root = candidate
    write_native(n, assets, lambda name, raw: None if name.endswith("/asset.meta") else raw)
    with pytest.raises(ValueError, match="Incomplete native archive"):
        verify(candidate)


def test_native_duplicate_member(candidate):
    *_, n, files, assets, root = candidate
    name, (guid, meta, _) = next(iter(assets.items()))
    m = tarfile.TarInfo(guid + "/asset.meta")
    m.size = len(meta)
    write_native(n, assets, extra=(m, meta))
    with pytest.raises(ValueError, match="duplicate native"):
        verify(candidate)


def test_native_reject_traversal(candidate):
    *_, n, files, assets, root = candidate
    m = tarfile.TarInfo("../outside")
    m.size = 1
    write_native(n, assets, extra=(m, b"x"))
    with pytest.raises(ValueError, match="Unsafe native"):
        verify(candidate)


def test_native_reject_symlink(candidate):
    *_, n, files, assets, root = candidate
    m = tarfile.TarInfo("0"*32 + "/asset")
    m.type = tarfile.SYMTYPE
    m.linkname = "/etc/passwd"
    write_native(n, assets, extra=(m, None))
    with pytest.raises(ValueError, match="Unsafe native"):
        verify(candidate)


def test_refuse_duplicate_standalone_module(candidate):
    if candidate[0] not in ("optional-preflight", "optional-preflight-v6"):
        pytest.skip("Optional combined variant only")
    (candidate[3] / "Assets/HPRInputActionContracts").mkdir()
    with pytest.raises(ValueError, match="Duplicate standalone"):
        verify(candidate)


def test_optional_revision_kind_cannot_be_substituted(candidate):
    if candidate[0] not in ("optional-preflight", "optional-preflight-v6"):
        pytest.skip("Optional combined variant only")
    k, p, w, b, m, pin, n, *_ = candidate
    other = "optional-preflight-v6" if k == "optional-preflight" else "optional-preflight"
    with pytest.raises(ValueError, match="Unexpected optional revision"):
        V.source(other, m, pin, p)


def test_refuse_v5_beside_combined_suite(candidate):
    if candidate[0] not in ("input-contracts-v5","input-contracts-v6"):
        pytest.skip("Standalone input candidate only")
    (candidate[3] / "Assets/HPRProjectPreflightSuite").mkdir()
    with pytest.raises(ValueError, match="Duplicate combined suite"):
        verify(candidate)


def test_refuse_unpinned_v5_revision(candidate):
    if candidate[0] not in ("input-contracts-v5","input-contracts-v6"):
        pytest.skip("Standalone input candidate only")
    k, p, w, b, m, pin, n, *_ = candidate
    other = "input-contracts-v6" if k == "input-contracts-v5" else "input-contracts-v5"
    with pytest.raises(ValueError, match="Unexpected input-contracts revision"):
        V.source(other, m, pin, p)
    data = json.loads(m.read_text())
    data["revision"] = "v4-callback-names"
    m.write_text(json.dumps(data))
    with pytest.raises(ValueError, match="Unexpected input-contracts revision"):
        V.source(k, m, V.sha(m.read_bytes()), p)


def test_flow_revision_kind_cannot_be_substituted(candidate):
    flow_kinds = ("production-flow", "production-flow-v011", "production-flow-v012", "production-flow-v013")
    if candidate[0] not in flow_kinds:
        pytest.skip("Production Flow revisions only")
    k, p, w, b, m, pin, n, *_ = candidate
    for other in flow_kinds:
        if other != k:
            with pytest.raises(ValueError, match="Unexpected production-flow revision"):
                V.source(other, m, pin, p)


def test_reject_duplicate_guid(candidate):
    k, p, w, b, m, pin, n, files, assets, root = candidate
    keys = [x for x in files if x.endswith(".meta")]
    files[keys[1]] = files[keys[0]]
    with pytest.raises(ValueError, match="repeated asset GUID"):
        V.native_assets(files, root, V.SCOPES[k][2])


def test_reject_linked_source_archive_parent(candidate):
    k, p, w, b, m, pin, n, *_ = candidate
    actual = p / "source.zip"
    directory = p / "sub"
    directory.mkdir()
    actual.rename(directory / "source.zip")
    linked = p / "link"
    linked.symlink_to(directory, target_is_directory=True)
    data = json.loads(m.read_text())
    data["source_archive"] = str(linked / "source.zip")
    m.write_text(json.dumps(data))
    with pytest.raises(ValueError, match="Linked or missing ancestor"):
        V.source(k, m, V.sha(m.read_bytes()), p)


def test_reject_zip_unmanifested_extra(candidate):
    k, p, w, b, m, pin, n, files, assets, root = candidate
    z = p / "source.zip"
    make_zip(z, files, (root + "/surprise.txt", b"unreviewed"))
    data = json.loads(m.read_text())
    data["source_sha256"] = V.sha(z.read_bytes())
    m.write_text(json.dumps(data))
    with pytest.raises(ValueError, match="ZIP member count"):
        V.source(k, m, V.sha(m.read_bytes()), p)


def test_reject_zip_symlink(candidate):
    k, p, w, b, m, pin, n, files, assets, root = candidate
    z = p / "source.zip"
    name = next(x for x in files if x.endswith(".cs"))
    with zipfile.ZipFile(z, "w") as a:
        for path, raw in files.items():
            if path == name:
                info = zipfile.ZipInfo(path)
                info.create_system = 3
                info.external_attr = (stat.S_IFLNK | 0o777) << 16
                a.writestr(info, raw)
            else:
                a.writestr(path, raw)
    data = json.loads(m.read_text())
    data["source_sha256"] = V.sha(z.read_bytes())
    m.write_text(json.dumps(data))
    with pytest.raises(ValueError, match="Unsafe or unexpected ZIP"):
        V.source(k, m, V.sha(m.read_bytes()), p)


def test_reject_wrong_license_state(candidate):
    k, p, w, b, m, pin, n, *_ = candidate
    data = json.loads(m.read_text())
    data["commercial_distribution"] = True
    m.write_text(json.dumps(data))
    with pytest.raises(ValueError, match="Private source only"):
        V.source(k, m, V.sha(m.read_bytes()), p)


@pytest.fixture
def package_project(tmp_path):
    work = tmp_path / "work"
    work.mkdir()
    project = work / "buyer"
    (project / "Packages").mkdir(parents=True)
    editor = tmp_path / "installed"
    editor.mkdir()
    tar = editor / "com.unity.inputsystem-1.20.1.tgz"
    tar.write_bytes(b"synthetic local tarball identity only")
    return work, project, editor, tar


def test_absent_package_missing_lock_is_explicit(package_project):
    work, project, editor, tar = package_project
    (project / "Packages/manifest.json").write_text('{"dependencies":{}}')
    r = V.package_evidence(project, "absent", work=work, editor_root=editor)
    assert r["lock_observed"] is False
    assert r["lock_sha256"] is None
    assert r["resolved_dependencies"] is None
    assert r["native_type_availability_certified"] is False


def test_absent_package_empty_lock(package_project):
    work, project, editor, tar = package_project
    (project / "Packages/manifest.json").write_text('{"dependencies":{}}')
    (project / "Packages/packages-lock.json").write_text('{"dependencies":{}}')
    r = V.package_evidence(project, "absent", work=work, editor_root=editor)
    assert r["lock_observed"] is True
    assert r["resolved_dependencies"] == {}


def test_absent_package_rejects_installed_input(package_project):
    work, project, editor, tar = package_project
    (project / "Packages/manifest.json").write_text('{"dependencies":{}}')
    (project / "Packages/packages-lock.json").write_text(json.dumps({"dependencies": {
        "com.unity.inputsystem": {"source": "builtin"}}}))
    with pytest.raises(ValueError, match="must actually be absent"):
        V.package_evidence(project, "absent", work=work, editor_root=editor)


def present_config(project, tar, *, version=None, source="local-tarball", extra=None):
    uri = "file:" + str(tar)
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies": {
        "com.unity.inputsystem": uri, "com.unity.modules.uielements": "1.0.0"}}))
    deps = {"com.unity.inputsystem": {"source": source, "version": version or uri, "depth": 0},
            "com.unity.modules.uielements": {"source": "builtin", "version": "1.0.0", "depth": 0}}
    if extra:
        deps.update(extra)
    (project / "Packages/packages-lock.json").write_text(json.dumps({"dependencies": deps}))


def test_present_package_pins_local_tarball(package_project):
    work, project, editor, tar = package_project
    present_config(project, tar)
    r = V.package_evidence(project, "present", tar, work=work, editor_root=editor)
    assert r["lock_observed"] is True
    assert r["local_tarball_sha256"] == V.sha(tar.read_bytes())
    assert r["native_type_availability_certified"] is False


def test_present_package_rejects_other_local_tarball(package_project):
    work, project, editor, tar = package_project
    present_config(project, tar, version="file:/some/other.tgz")
    with pytest.raises(ValueError, match="not the selected local tarball"):
        V.package_evidence(project, "present", tar, work=work, editor_root=editor)


def test_present_package_requires_resolved_lock(package_project):
    work, project, editor, tar = package_project
    present_config(project, tar)
    (project / "Packages/packages-lock.json").unlink()
    with pytest.raises(ValueError, match="requires exact local tarball and resolved lock"):
        V.package_evidence(project, "present", tar, work=work, editor_root=editor)


def test_present_package_rejects_registry_dependency(package_project):
    work, project, editor, tar = package_project
    present_config(project, tar, extra={"extra": {"source": "registry"}})
    with pytest.raises(ValueError, match="network or unknown"):
        V.package_evidence(project, "present", tar, work=work, editor_root=editor)
