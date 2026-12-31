from pathlib import Path
import re
ROOT = Path(__file__).resolve().parents[1]
unity = (ROOT / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
unreal = (ROOT / 'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()

# The same neutral-space structural elements must be present in both adapters.
parts = [
    ('SideRailNorthTop', (3.7, 2.65, 2.85), (5.4, .10, .10)),
    ('SideRailSouthTop', (3.7, 2.65, -2.85), (5.4, .10, .10)),
    ('SideRailNorthMid', (3.7, 1.35, 2.85), (5.4, .07, .07)),
    ('SideRailSouthMid', (3.7, 1.35, -2.85), (5.4, .07, .07)),
    ('EndRailWestTop', (1.0, 2.65, 0), (.10, .10, 5.7)),
    ('EndRailEastTop', (6.4, 2.65, 0), (.10, .10, 5.7)),
    ('ShelfBackBrace', (6.6, 1.20, -2.40), (2.4, .08, .08)),
    ('WorkbenchApronNorth', (3.5, .85, .48), (1.08, .12, .07)),
    ('WorkbenchApronSouth', (3.5, .85, -.48), (1.08, .12, .07)),
    ('WorkbenchApronWest', (2.92, .85, 0), (.07, .12, .88)),
    ('WorkbenchApronEast', (4.08, .85, 0), (.07, .12, .88)),
]

for name, position, size in parts:
    up = re.search(r'Decoration\("' + name + r'", new Vector3\(([^)]*)\),\s*new Vector3\(([^)]*)\)', unity)
    ep = re.search(r'SpawnPresentationBox\(TEXT\("' + name + r'"\), FVector\(([^)]*)\), FVector\(([^)]*)\)\)', unreal)
    assert up and ep, f'missing structural detail {name}'
    uv = tuple(float(x.strip().rstrip('f')) for x in up.group(1).split(','))
    us = tuple(float(x.strip().rstrip('f')) for x in up.group(2).split(','))
    ev = tuple(float(x.strip()) for x in ep.group(1).split(','))
    es = tuple(float(x.strip()) for x in ep.group(2).split(','))
    assert (uv, us) == (position, size), (name, 'Unity', uv, us)
    assert (ev, es) == (position, size), (name, 'Unreal', ev, es)

for marker in ('WorkbenchLeg_', 'ShelfUpright_'):
    assert marker in unity and marker in unreal, marker
for fragment in (
    'benchX = x == 0 ? 2.92f : 4.08f',
    'benchZ = z == 0 ? -.48f : .48f',
    'shelfX = x == 0 ? 5.45f : 7.75f',
    'shelfZ = z == 0 ? -2.40f : -1.80f',
):
    assert fragment in unity, ('Unity', fragment)
for fragment in (
    'benchX = x==0 ? 2.92 : 4.08',
    'benchZ = z==0 ? -.48 : .48',
    'shelfX = x==0 ? 5.45 : 7.75',
    'shelfZ = z==0 ? -2.40 : -1.80',
):
    assert fragment in unreal, ('Unreal', fragment)
assert 'Destroy(collider)' in unity
assert 'workbenchProxy.GetComponent<Renderer>().enabled = false' in unity
assert 'SpawnPresentationBox(TEXT(\"Workbench\")' not in unreal
assert 'mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision)' in unreal
assert 'actor->SetActorEnableCollision(false)' in unreal
print('WORKSHOP_STRUCTURAL_DETAIL_PARITY_PASS')
