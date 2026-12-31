import importlib.util
import tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('stage_unreal',root/'scripts/stage_unreal_plugin.py')
module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
with tempfile.TemporaryDirectory() as temp:
    dest=Path(temp)/'GameCoreBridge'
    module.stage(dest)
    for name in module.SOURCES:
        assert (dest/'ThirdParty/GameCore'/name).read_bytes()==(root/'core'/name).read_bytes()
    rules = (dest/'Source/GameCoreBridge/GameCoreBridge.Build.cs')
    assert rules.exists()
    # Resolve the staged Build.cs fallback exactly as UnrealBuildTool would.
    fallback = (rules.parent/'../../ThirdParty/GameCore').resolve()
    assert fallback == (dest/'ThirdParty/GameCore').resolve(), fallback
    assert '"../../ThirdParty/GameCore"' in rules.read_text()
    for name in module.SOURCES:
        assert (fallback/name).is_file()
    try:module.stage(dest)
    except ValueError:pass
    else:raise AssertionError('staging must not overwrite an existing plugin')
print('UNREAL_PLUGIN_STAGING_PASS')
