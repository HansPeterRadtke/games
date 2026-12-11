"""Reproduce the exact privately tested single-root buyer source.

The standalone module source trees remain authoritative. Never copy a
second module into an existing Unity project or overwrite an output.
"""
from pathlib import Path, PurePosixPath
import argparse
import hashlib
import json
import re

MODULES = {"animator_contract_audit": "HPRAnimatorContract",
           "animation_event_receiver_audit": "HPRAnimationEventAudit",
           "animation_release_gate": "HPRAnimationReleaseGate"}
ROOT = "Assets/HPRAnimationReleaseGate"
HERE = Path(__file__).resolve().parent

def digest(data):
    return hashlib.sha256(data).hexdigest()

def collect(source_root):
    root = Path(source_root).resolve()
    found = {}
    for module, name in MODULES.items():
        assets = root / module / "Assets"
        folder = assets / name
        if not folder.is_dir() or folder.is_symlink() or assets.is_symlink():
            raise ValueError("Invalid source module")
        candidates = [folder.with_suffix(".meta"), *folder.rglob("*")]
        for p in candidates:
            if p.is_symlink() or not (p.is_file() or p.is_dir()):
                raise ValueError("Nonordinary source member")
            if p.is_file():
                found[p.relative_to(root).as_posix()] = p.read_bytes()
    return found

def assemble(source_root, output, layout=None):
    spec = json.loads((HERE / "layout.json").read_text()) if layout is None else layout
    if spec["root"] != ROOT or spec["source_files"] != 51 or spec["guid_groups"] != 29:
        raise ValueError("Unexpected release layout")
    rows = spec["files"]
    raw = collect(source_root)
    if len(rows) != 51 or len(raw) != 51 or set(raw) != {r["source"] for r in rows}:
        raise ValueError("Unexpected source membership")
    payloads = {}
    guids = set()
    for row in rows:
        src, dest = row["source"], row["path"]
        pieces = PurePosixPath(src).parts
        if len(pieces) < 3 or pieces[0] not in MODULES or pieces[1] != "Assets":
            raise ValueError("Unexpected module path")
        relative = PurePosixPath(*pieces[1:]).as_posix()
        expected = relative if pieces[0] == "animation_release_gate" else ROOT + "/" + relative[len("Assets/"):]
        if (dest != expected or PurePosixPath(dest).as_posix() != dest or ".." in PurePosixPath(dest).parts
                or not (dest == ROOT + ".meta" or dest.startswith(ROOT + "/"))
                or dest.casefold() in {p.casefold() for p in payloads}):
            raise ValueError("Invalid or duplicate destination")
        data = raw[src]
        if digest(data) != row["source_sha256"]:
            raise ValueError("Source revision differs: " + src)
        if dest == ROOT + "/HPRAnimatorContract/README.md":
            before = b"Import the HPR Animator Contract Audit `.unitypackage` into a Unity project. The tool adds only this `Assets/HPRAnimatorContract` folder."
            after = b"This included module is part of the complete Animation Release Gate bundle under `Assets/HPRAnimationReleaseGate/HPRAnimatorContract`. Import the complete bundle; do not install a second standalone copy."
            if data.count(before) != 1:
                raise ValueError("Standalone guide changed")
            data = data.replace(before, after)
        if len(data) != row["bytes"] or digest(data) != row["sha256"]:
            raise ValueError("Packed content differs: " + dest)
        if dest.endswith(".meta"):
            ids = re.findall(rb"(?m)^guid: ([0-9a-f]{32})$", data)
            if len(ids) != 1 or ids[0] in guids:
                raise ValueError("Invalid or duplicate GUID")
            guids.add(ids[0])
        payloads[dest] = data
    if len(guids) != 29:
        raise ValueError("Unexpected asset identity count")
    for path in payloads:
        if path.endswith(".meta"):
            target = path[:-5]
            if (target in payloads) == any(n.startswith(target + "/") for n in payloads):
                raise ValueError("Missing or ambiguous asset for " + path)
        elif path + ".meta" not in payloads:
            raise ValueError("Missing metadata")
        for parent in PurePosixPath(path).parents:
            if parent.as_posix() in ("Assets", "."):
                continue
            if parent.as_posix() + ".meta" not in payloads:
                raise ValueError("Missing directory metadata")
    out = Path(output)
    if out.exists() or out.is_symlink():
        raise FileExistsError("Output must be new")
    out.mkdir(parents=False)
    for name, data in payloads.items():
        dest = out / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(data)
    return {name: digest(data) for name, data in payloads.items()}

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--source-root", type=Path, default=HERE.parents[2])
    p.add_argument("--output", type=Path, required=True)
    a = p.parse_args()
    print(json.dumps(assemble(a.source_root, a.output), indent=2, sort_keys=True))
