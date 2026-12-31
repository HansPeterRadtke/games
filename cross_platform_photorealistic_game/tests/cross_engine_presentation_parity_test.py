from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
unity = (ROOT / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
unreal = (ROOT / 'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
core_h = (ROOT / 'core/game_core.hpp').read_text()
core_cpp = (ROOT / 'core/game_core.cpp').read_text()
c_api = (ROOT / 'adapters/unity/native/game_core_c.cpp').read_text()
c_api_h = (ROOT / 'core/game_core_c.h').read_text()

assert 'struct PresentationBox' in core_h
assert 'const std::vector<PresentationBox>& workshop_presentation_boxes()' in core_h
assert 'workshop_presentation_boxes()' in core_cpp
assert 'out.reserve(45)' in core_cpp
assert 'gamecore_presentation_box_count' in c_api_h and 'gamecore_presentation_box(' in c_api_h
assert 'gamecore_presentation_box_count' in c_api and 'gamecore_presentation_box(' in c_api

# Unity consumes the exact C ABI table; Unreal consumes that same C++ table.
assert 'gamecore_presentation_box_count()' in unity
assert 'gamecore_presentation_box(i, name, name.Capacity, values, values.Length)' in unity
assert 'PresentationColor(name.ToString())' in unity
assert 'for (const auto& Box : gamecore::workshop_presentation_boxes())' in unreal
assert 'Box.center.x' in unreal and 'Box.center.y' in unreal and 'Box.center.z' in unreal
assert 'Box.size.x' in unreal and 'Box.size.y' in unreal and 'Box.size.z' in unreal

# Engine adapters may not maintain independent copies of workshop geometry.
for name in ('WorkbenchTop', 'SafetyStripe', 'SideRailNorthTop', 'ShelfBackBrace'):
    assert f'Decoration("{name}"' not in unity, name
    assert f'SpawnPresentationBox(TEXT("{name}")' not in unreal, name
assert 'gamecore_presentation_box_count()' in unity
assert 'workshop_presentation_boxes()' in unreal
print('CROSS_ENGINE_SHARED_PRESENTATION_TABLE_PASS')
