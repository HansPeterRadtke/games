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
    assert (dest/'Source/GameCoreBridge/GameCoreBridge.Build.cs').exists()
    try:module.stage(dest)
    except ValueError:pass
    else:raise AssertionError('staging must not overwrite an existing plugin')
print('UNREAL_PLUGIN_STAGING_PASS')
