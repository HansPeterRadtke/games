import importlib.util
import subprocess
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
    wrapper = dest/'Source/GameCoreBridge/Private/GameCoreCore.cpp'
    assert '#include "game_core.cpp"' in wrapper.read_text()
    # Compile the exact staged translation unit and verify core world symbols.
    subprocess.run(['c++','-std=c++14','-I',str(fallback),'-c',str(wrapper),
                    '-o',str(Path(temp)/'gamecore.o')],check=True)
    symbols = subprocess.check_output(['nm','-C',str(Path(temp)/'gamecore.o')],text=True)
    assert 'gamecore::World::step()' in symbols
    assert 'gamecore::populate_workshop_slice(gamecore::World&)' in symbols
    try:module.stage(dest)
    except ValueError:pass
    else:raise AssertionError('staging must not overwrite an existing plugin')
print('UNREAL_PLUGIN_STAGING_PASS')
