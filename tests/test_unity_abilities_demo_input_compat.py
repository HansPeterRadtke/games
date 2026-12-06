"""Optional keyboard bridge must not impose a new runtime package dependency."""
from pathlib import Path
import json
ROOT=Path(__file__).resolve().parents[1]
P=ROOT/"unity/packages/com.hpr.abilities"

def test_optional_bridge_scope_and_constraints():
    a=json.loads((P/"Demo/NewInput/HPR.Abilities.Demo.NewInput.asmdef").read_text())
    assert a["references"]==["HPR.Abilities.Demo","Unity.InputSystem"]
    assert set(a["defineConstraints"])=={"ENABLE_INPUT_SYSTEM","!ENABLE_LEGACY_INPUT_MANAGER","HPR_ABILITIES_HAS_INPUT_SYSTEM"}
    assert a["versionDefines"]==[{"name":"com.unity.inputsystem","expression":"1.0.0","define":"HPR_ABILITIES_HAS_INPUT_SYSTEM"}]
    assert "com.unity.inputsystem" not in json.loads((P/"package.json").read_text())["dependencies"]
    assert "Unity.InputSystem" not in json.loads((P/"Demo/HPR.Abilities.Demo.asmdef").read_text())["references"]

def test_backend_and_key_scope():
    s=(P/"Demo/AbilitiesDemoController.cs").read_text()
    assert s.count("Input.GetKeyDown(")==1
    assert "#if ENABLE_LEGACY_INPUT_MANAGER\n            return Input.GetKeyDown(key);" in s
    assert "newInputEdge != null && newInputEdge(key)" in s
    for key in ("Alpha1","Alpha2","R"):
        assert "WasPressed(KeyCode."+key+")" in s
    b=(P/"Demo/NewInput/AbilitiesDemoNewInput.cs").read_text()
    assert "RuntimeInitializeLoadType.SubsystemRegistration" in b
    assert "keyboard == null" in b
    for key in ("digit1Key","digit2Key","rKey"):
        assert key+".wasPressedThisFrame" in b

def test_integrated_release_excludes_demo_only_keyboard_guidance():
    import runpy
    builder=runpy.run_path(str(ROOT/"unity/tools/release/gameplay_suite/build_gameplay_suite.py"))
    original=(P/"README.md").read_text()
    assert "### Demo keyboard compatibility" in original
    integrated=builder["integrated_module_readme"]("com.hpr.abilities",original)
    assert "Demo keyboard compatibility" not in integrated
    assert "optional official Input System" not in integrated
    assert "TryActivate" in integrated
