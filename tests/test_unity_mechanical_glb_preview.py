"""Private source contracts; actual Unity results remain separate evidence."""
from pathlib import Path
import hashlib
import json
import subprocess
import sys
import pytest

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "unity/tools/release/mechanical_glb_preview"
SRC = BASE / "Runtime/HprMechanicalClipPreview.cs"

def test_preview_is_one_clip_fresh_instance_and_no_editor_write():
    s = SRC.read_text()
    start = s.split("public bool SelectClip(int index)", 1)[1].split("public bool Seek", 1)[0]
    assert start.index("index < 0") < start.index("DisposeInstance();") < start.index("Instantiate(modelPrefab")
    assert "AnimationClipPlayable.Create" in start
    assert "DirectorUpdateMode.Manual" in start
    assert "animator.applyRootMotion = false" in start
    assert "graph.Destroy()" in s and "instance.SetActive(false)" in s
    assert "Duration - 0.0001f" in s and "float.IsNaN(seconds)" in s
    assert "UnityEditor" not in s and "AssetDatabase" not in s
    assert "AnimationLayerMixerPlayable" not in s
    assert "SetPlaying(false); Seek(next)" in s
    assert "editorPreview.SetActive(true)" in s

def test_native_witness_and_private_scope():
    s=(BASE/"qa/MechanicalImportQa.cs").read_text()
    for x in ("GetCurveBindings", "SampleAnimation", "AnimationClipPlayable.Create", "graph.Evaluate(0)", "Reopen()", "PrefabUtility.GetCorrespondingObjectFromSource"):
        assert x in s
    qa=(BASE/"qa/HprMechanicalPreviewPlayQa.cs").read_text()
    for x in ("actual mouse selected vertical lift", "actual mouse Play advances timeline", "exact source and saved scene after return", "invalid selection/time preserves existing instance"):
        assert x in qa
    doc=(BASE/"README.md").read_text()
    assert "not a new" in doc and "Do not infer Unity 2022" in doc
    assert "not a physics controller" in doc
    assert not list(BASE.rglob("*.glb"))
    assert not list(BASE.rglob("*.tgz"))

def runtime_fixture(tmp_path, mutated=False, bad_pin=False):
    zero={"x":0.0,"y":0.0,"z":0.0}
    one={"x":1.0,"y":1.0,"z":1.0}
    q={**zero,"w":1.0}
    nodes=[{"name":"wrapper","path":"","position":zero,"scale":one,"rotation":q}]
    nodes += [{"name":f"node{i}","path":f"node{i}","position":zero,"scale":one,"rotation":q} for i in range(559)]
    names=[f"clip{i}" for i in range(5)]
    native={"unity":"fixture","rest":nodes,"clips":[{"name":n,"samples":[{"time":1.0,"nodes":nodes},{"time":2.0,"nodes":nodes}]} for n in names]}
    n=tmp_path/"native.json";n.write_text(json.dumps(native))
    e=tmp_path/"independent.json";e.write_text(json.dumps({"result":"PASS","native_sha256":"0"*64 if bad_pin else hashlib.sha256(n.read_bytes()).hexdigest()}))
    poses=[{"clip":x,"time":t,"nodes":nodes} for x in names for t in (1.0,2.0)]
    poses += [{"clip":names[0],"time":1.0,"nodes":nodes} for _ in range(4)]
    if mutated:
        changed=list(nodes);changed[1]={**changed[1],"position":{"x":.01,"y":0,"z":0}}
        poses[-1]={**poses[-1],"nodes":changed}
    r=tmp_path/"runtime.json";r.write_text(json.dumps({"unity":"fixture","clips":5,"pipeline":"fixture","poses":poses,"missingMaterials":0,"unsupportedShaders":0,"renderers":504,"materials":8,"shaders":["fixture"]}))
    out=tmp_path/"out.json"
    run=subprocess.run([sys.executable,str(BASE/"qa/verify_runtime.py"),str(n),str(e),str(r),str(out)],capture_output=True,text=True)
    return run,out

@pytest.mark.parametrize("mutated,bad_pin",[(False,False),(True,False),(False,True)])
def test_runtime_pose_oracle_refuses_changed_value_or_wrong_source(tmp_path,mutated,bad_pin):
    r,out=runtime_fixture(tmp_path,mutated,bad_pin)
    if bad_pin:
        assert r.returncode!=0 and not out.exists()
    else:
        d=json.loads(out.read_text())
        assert d["pose_count"]==14 and d["local_transform_comparisons"]==23478
        assert d["failure_count"]==(1 if mutated else 0)
        assert (r.returncode==0)==(not mutated)

@pytest.mark.parametrize("defect", [None, "flag", "pose", "domain", "pin"])
def test_fastplay_oracle_checks_all_cycles(tmp_path, defect):
    zero={"x":0.0,"y":0.0,"z":0.0}
    one={"x":1.0,"y":1.0,"z":1.0}
    q={**zero,"w":1.0}
    nodes=[{"name":"wrapper","path":"","position":zero,"scale":one,"rotation":q}]
    nodes += [{"name":f"node{i}","path":f"node{i}","position":zero,"scale":one,"rotation":q} for i in range(559)]
    names=[f"clip{i}" for i in range(5)]
    native={"unity":"fixture","rest":nodes,"clips":[{"name":n,"samples":[{"time":1.0,"nodes":nodes}]} for n in names]}
    n=tmp_path/"native.json";n.write_text(json.dumps(native))
    e=tmp_path/"independent.json";e.write_text(json.dumps({"result":"PASS","native_sha256":"0"*64 if defect=="pin" else hashlib.sha256(n.read_bytes()).hexdigest()}))
    cycles=[{"number":i,"enteredCount":i,"returnedCount":i,"flags":1 if i<=3 else 3,"staticDomainPreserved":True,
             "poses":[{"clip":x,"time":1.0,"nodes":nodes} for x in names+[names[0]]]} for i in range(1,7)]
    if defect=="flag":cycles[-1]["flags"]=1
    if defect=="domain":cycles[-1]["staticDomainPreserved"]=False
    if defect=="pose":
        changed=list(nodes);changed[1]={**changed[1],"position":{"x":.01,"y":0,"z":0}}
        cycles[-1]["poses"][-1]={**cycles[-1]["poses"][-1],"nodes":changed}
    r=tmp_path/"runtime.json";r.write_text(json.dumps({"unity":"fixture","clips":5,"pipeline":"urp","cycles":cycles,"missingMaterials":0,"unsupportedShaders":0,"renderers":504,"materials":8}))
    out=tmp_path/"out.json"
    run=subprocess.run([sys.executable,str(BASE/"qa/verify_fastplay.py"),str(n),str(e),str(r),str(out)],capture_output=True,text=True)
    assert (run.returncode==0)==(defect is None)
    if defect in (None,"pose"):
        d=json.loads(out.read_text());assert d["comparison_count"]==60372
        assert d["failure_count"]==(1 if defect=="pose" else 0)
    else:
        assert not out.exists()
