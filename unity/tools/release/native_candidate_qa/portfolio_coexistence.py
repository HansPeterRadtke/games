"""Private archive-cohort identity audit. No import, extraction or retail approval.

Use exact pinned private source and native archives, not mutable version labels.
The comparison covers archived GUID/path/content/importer identities, including
case-folded hierarchy. A disjoint result is not runtime compatibility.
"""
import argparse
import io
import itertools
import json
import stat
import zipfile
from pathlib import Path
import verify_candidate as V

MAX_PACKAGES = 20

def load_one(spec, private=V.PRIVATE):
    root, count, guids = (spec[k] for k in ("root", "file_count", "guid_count"))
    if (not isinstance(root, str) or not root.startswith("Assets/")
        or len(root.split("/")) != 2 or not root.split("/")[1]
        or root.split("/")[1] in (".", "..")):
        raise ValueError("Require one ordinary Assets root")
    V.safe_asset_path(root + ".meta", root)
    if type(count) is not int or not 1 <= count <= 15000:
        raise ValueError("Invalid source inventory bound")
    if type(guids) is not int or not 1 <= guids <= 7500:
        raise ValueError("Invalid GUID inventory bound")
    data = {}
    for key in ("native", "source"):
        pin = spec[key]
        raw = V.read(Path(pin["path"]), private, V.MAX_COMPRESSED)
        if V.sha(raw) != pin["sha256"] or len(raw) != pin["bytes"]:
            raise ValueError("Archive pin differs: " + spec["id"])
        data[key] = raw
    files, seen = {}, set()
    with zipfile.ZipFile(io.BytesIO(data["source"])) as z:
        if len(z.infolist()) != count:
            raise ValueError("Unexpected source member count")
        total = 0
        for item in z.infolist():
            name = V.safe_asset_path(item.filename, root)
            mode = (item.external_attr >> 16) & 0xFFFF
            if (name.casefold() in seen or item.is_dir() or item.flag_bits & 1
                or stat.S_IFMT(mode) not in (0, stat.S_IFREG)
                or not 0 < item.file_size <= V.LIMIT):
                raise ValueError("Unsafe source member")
            total += item.file_size
            if total > V.TOTAL:
                raise ValueError("Source expansion limit")
            with z.open(item) as f:
                raw = f.read(V.LIMIT + 1)
            if len(raw) != item.file_size:
                raise ValueError("Truncated source member")
            files[name] = raw
            seen.add(name.casefold())
    assets = V.native_assets(files, root, guids)
    V.check_native(data["native"], assets)
    return files, assets

def pair(a, b):
    """Compare two independently verified maps from native_assets()."""
    findings = []
    def add(kind, x, y):
        findings.append(dict(kind=kind, first=x, second=y))
    ga = {x[0]:p for p,x in a.items()}
    gb = {x[0]:p for p,x in b.items()}
    for g in sorted(ga.keys() & gb.keys()):
        x,y = ga[g],gb[g]
        if x != y:
            add("GUID_REUSED_AT_DIFFERENT_PATH", x, y)
        elif a[x] != b[y]:
            add("SHARED_GUID_PATH_DIFFERENT_BYTES", x, y)
        else:
            add("IDENTICAL_SHARED_ASSET", x, y)
    folded = {p.casefold():p for p in b}
    for x in sorted(a):
        y = folded.get(x.casefold())
        if y is not None and a[x][0] != b[y][0]:
            add("PATH_REUSED_WITH_DIFFERENT_GUID" if x == y else "CASE_ONLY_PATH_COLLISION", x,y)
    # Implicit ancestor case differences and file/folder occupancy.
    def hierarchy(assets):
        result = {}
        for name,value in assets.items():
            parts = name.split("/")
            for n in range(2,len(parts)+1):
                p="/".join(parts[:n])
                folder=n<len(parts) or value[2] is None
                if p.casefold() in result and result[p.casefold()] != (p,folder):
                    raise ValueError("Inconsistent archive hierarchy")
                result[p.casefold()] = (p,folder)
        return result
    ha,hb=hierarchy(a),hierarchy(b)
    for k in sorted(ha.keys() & hb.keys()):
        x,fa=ha[k];y,fb=hb[k]
        if fa != fb:
            add("FILE_FOLDER_COLLISION",x,y)
        elif fa and x != y:
            add("CASE_ONLY_FOLDER_COLLISION",x,y)
    conflicts=[x for x in findings if x["kind"]!="IDENTICAL_SHARED_ASSET"]
    return dict(status="CONFLICT" if conflicts else "SHARED_IDENTITY_REVIEW" if findings else "DISJOINT_ARCHIVE_IDENTITIES",
                conflicts=len(conflicts), identical_shared=len(findings)-len(conflicts), findings=findings)

def audit(specs, private=V.PRIVATE):
    if not isinstance(specs,list) or not 2 <= len(specs) <= MAX_PACKAGES:
        raise ValueError("Bounded explicit package list required")
    loaded={}
    for s in specs:
        key=s["id"]
        if not isinstance(key,str) or not key or key in loaded:
            raise ValueError("Duplicate or invalid package ID")
        _, assets=load_one(s,private)
        loaded[key]=assets
    pairs=[]
    for a,b in itertools.combinations(loaded,2):
        pairs.append(dict(first=a,second=b,**pair(loaded[a],loaded[b])))
    return dict(scope="Pinned native/source archive identity only; no runtime, dependency, license or provider certification.",
                packages=[dict(id=s["id"],root=s["root"],native=s["native"],source=s["source"],
                               identities=len(loaded[s["id"]])) for s in specs],pairs=pairs)

def select_specs(specs, members):
    if not isinstance(specs, list) or not 2 <= len(specs) <= MAX_PACKAGES:
        raise ValueError("Bounded explicit package list required")
    by_id = {}
    for spec in specs:
        key = spec["id"]
        if not isinstance(key, str) or not key or key in by_id:
            raise ValueError("Duplicate or invalid package ID")
        by_id[key] = spec
    if not 2 <= len(members) <= MAX_PACKAGES or len(set(members)) != len(members):
        raise ValueError("Explicit unique cohort of two or more packages required")
    if any(key not in by_id for key in members):
        raise ValueError("Unknown package in cohort")
    return [by_id[key] for key in members]


def cohort_gate(specs, members, private=V.PRIVATE):
    report = audit(select_specs(specs, members), private)
    blocked = [p for p in report["pairs"]
               if p["status"] != "DISJOINT_ARCHIVE_IDENTITIES"]
    report["identity_gate"] = ("REFUSE_SHARED_OR_CONFLICTING_IDENTITIES" if blocked
                               else "DISJOINT_ARCHIVE_IDENTITIES")
    report["blocked_pairs"] = [dict(first=p["first"], second=p["second"],
                                   status=p["status"]) for p in blocked]
    report["commercial_authorization"] = False
    report["runtime_compatibility_certified"] = False
    return report


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest",type=Path)
    parser.add_argument("report",type=Path)
    parser.add_argument("--buyer",type=Path)
    parser.add_argument("--members",nargs="+")
    args=parser.parse_args()
    specs=V.unique_json(V.read(args.manifest,V.PRIVATE))["packages"]
    exit_code = 0
    if args.buyer is not None:
        if not args.members:
            raise ValueError("Explicit unique buyer cohort required")
        gate = cohort_gate(specs, args.members)
        if gate["blocked_pairs"]:
            report = gate
            exit_code = 2
        else:
            report={"scope":"Exact imported trees only","members":[]}
            for s in select_specs(specs, args.members):
                files,assets=load_one(s)
                V.check_buyer(args.buyer,s["root"],files,assets,work=V.PRIVATE)
                report["members"].append(dict(id=s["id"],files=len(files),identities=len(assets),native_sha256=s["native"]["sha256"]))
            report["result"]="PASS"
    elif args.members:
        report = cohort_gate(specs, args.members)
        if report["blocked_pairs"]:
            exit_code = 2
    else:
        report=audit(specs)
    # No overwrite; use only the authorized producer workspace.
    parent=V.ordinary(args.report.parent,V.PRIVATE,directory=True)
    with (parent/args.report.name).open("x",encoding="utf-8") as f:
        json.dump(report,f,indent=2);f.write("\n")
    return exit_code

if __name__=="__main__":
    raise SystemExit(main())
