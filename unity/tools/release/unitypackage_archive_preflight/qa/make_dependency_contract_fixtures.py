#!/usr/bin/env python3
"""Private QA. Generate bounded synthetic variants, never modify the original Unity export."""
from pathlib import Path
import collections
import gzip
import hashlib
import io
import json
import re
import sys
import tarfile

PIN = "ac67a6b43665e2b51d602f8443af69b65cd09324a1901c14c428353ce67109b4"
OMIT = "baa2b6a9f87513f868de71aecc7137ac"
A = "1" * 32
B = "2" * 32
C = "3" * 32
HEADER = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n"
ORIGINAL = Path(sys.argv[1])
OUT = Path(sys.argv[2])
assert ORIGINAL.is_file() and not ORIGINAL.is_symlink() and ORIGINAL.stat().st_size < 2_000_000
before = ORIGINAL.read_bytes()
assert hashlib.sha256(before).hexdigest() == PIN
OUT.mkdir(exist_ok=False)

def group(guid, path, payload, folder=False):
    meta = ("fileFormatVersion: 2\nguid: "+guid+"\n" + ("folderAsset: yes\n" if folder else "NativeFormatImporter:\n  externalObjects: {}\n")).encode()
    return [(guid+"/pathname",path.encode()),(guid+"/asset.meta",meta)] + ([] if folder else [(guid+"/asset",payload)])

def create(name, entries):
    with (OUT/name).open("xb") as raw:
        with gzip.GzipFile(fileobj=raw,mode="wb",mtime=0) as zipped:
            with tarfile.open(fileobj=zipped,mode="w",format=tarfile.USTAR_FORMAT) as tar:
                for path, data in entries:
                    entry=tarfile.TarInfo(path)
                    entry.size=len(data)
                    tar.addfile(entry,io.BytesIO(data))

with tarfile.open(fileobj=io.BytesIO(before),mode="r:gz") as t:
    groups=collections.defaultdict(dict)
    entries=[]
    total=0
    for m in t:
        if m.isdir(): continue
        assert m.isfile() and m.size <= 2_000_000
        total += m.size
        assert total <= 8_000_000
        name=m.name.removeprefix("./")
        g,k=name.split("/")
        assert re.fullmatch("[0-9a-f]{32}",g) and k in ("asset","asset.meta","pathname","preview.png")
        b=t.extractfile(m).read()
        assert k not in groups[g]
        groups[g][k]=b
        entries.append((name,b))
    assert len(groups)==161 and groups[OMIT]["pathname"]==b"Assets/HPRGameplaySuite/Samples/ArenaGrid.mat"
    counts=collections.Counter()
    serialized=0
    for groupdata in groups.values():
        b=groupdata.get("asset",b"")
        if not b.startswith(b"%YAML"):continue
        serialized+=1
        counts.update(g.decode() for _,g in re.findall(rb'\{fileID: (-?\d+), guid: ([a-f0-9]{32}), type: \d+\}',b))
    assert serialized==22 and counts[OMIT]==14
    assert sum(counts.values())==153
    assert sum(v for k,v in counts.items() if k in groups)==85
    assert counts["0000000000000000e000000000000000"]==55 and counts["0000000000000000f000000000000000"]==13
    create("omitted-grid-synthetic.unitypackage",[(n,b) for n,b in entries if n.split("/")[0]!=OMIT])

create("ancestor-conflict.unitypackage",group(A,"Assets/Pack",b"x")+group(B,"Assets/Pack/Child.asset",b"x"))
create("implicit-case-conflict.unitypackage",group(A,"Assets/Pack/First.txt",b"x")+group(B,"Assets/pack/Second.txt",b"x"))
create("explicit-case-conflict.unitypackage",group(A,"Assets/Pack",None,True)+group(B,"Assets/pack/Second.txt",b"x"))
create("valid-implicit.unitypackage",group(A,"Assets/Pack/First.txt",b"x")+group(B,"Assets/Pack/Second.txt",b"x"))
create("single-file.unitypackage",group(A,"Assets/Pack",b"x"))
create("case-other.unitypackage",group(C,"Assets/pack/Another.txt",b"x"))
# Payload precedes pathname in this test, so scan must not depend on member order.
payload=(HEADER+"  m_Target: {fileID: -9223372036854775808, guid: "+B+", type: 3}\n").encode()
one=group(A,"Assets/Pack/Reference.asset",payload)
create("payload-first.unitypackage",[one[2],one[0],one[1]]+group(B,"Assets/Pack/Target.txt",b"target"))
create("oversized-text.unitypackage",group(A,"Assets/Huge.asset",(HEADER+"x"*262144).encode()))
create("binary-text-extension.unitypackage",group(A,"Assets/Binary.asset",b"\x00\x01\xff"))
create("unsupported-reference.unitypackage",group(A,"Assets/A.asset",(HEADER+"  m_Target: {fileID: 1,\n    guid: "+B+", type: 3}\n").encode()))
assert ORIGINAL.read_bytes()==before
with (OUT/"oracle.json").open("x") as f:
    json.dump({"source_sha256":PIN,"native_asset_groups":len(groups),"native_yaml_payloads":serialized,
               "canonical_map_occurrences":sum(counts.values()),"included_occurrences":85,
               "builtin_occurrences":68,"omitted_material_guid":OMIT,"omitted_guid_reference_count":14,
               "synthetic_variants":sorted(p.name for p in OUT.glob("*.unitypackage"))},f,indent=2)
