from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
cpp = (ROOT / 'tests/core_c_api_contract_tests.cpp').read_text()
core = (ROOT / 'core/game_core.cpp').read_text()

# Runtime C ABI tests exercise count, uniqueness, exact dimensions, and failure bounds.
for required in (
    'presentation_count==45',
    'unique shared presentation name',
    'shared workbench top geometry',
    'shared safety stripe geometry',
    'negative presentation index rejected',
    'out-of-range presentation index rejected',
    'undersized presentation name rejected',
    'undersized presentation geometry rejected',
):
    assert required in cpp, required
for prefix in ('FloorSlab_', 'NorthFrame_', 'SouthFrame_', 'WorkshopShelf_', 'WorkbenchLeg_', 'ShelfUpright_'):
    assert prefix in core, prefix
for required in ('WorkbenchApronNorth', 'WorkbenchApronSouth', 'WorkbenchApronWest', 'WorkbenchApronEast',
                 'SideRailNorthTop', 'SideRailSouthTop', 'SideRailNorthMid', 'SideRailSouthMid',
                 'EndRailWestTop', 'EndRailEastTop', 'ShelfBackBrace'):
    assert required in core, required
print('WORKSHOP_SHARED_PRESENTATION_TABLE_CONTRACT_PASS')
