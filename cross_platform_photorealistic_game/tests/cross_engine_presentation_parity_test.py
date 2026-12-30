from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
u=(ROOT/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
e=(ROOT/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
for name, pos, size in [
    ('WorkbenchTop',(3.5,.96,0),(1.38,.11,1.2)),
    ('SafetyStripe',(4.53,.10,0),(.07,.18,3.8)),
]:
    uline=next(x for x in u.splitlines() if f'Decoration("{name}"' in x)
    uidx=u.splitlines().index(uline)
    ujoined=' '.join(u.splitlines()[uidx:uidx+2])
    eline=next(x for x in e.splitlines() if f'TEXT("{name}")' in x)
    normalized=ujoined.replace('f','')
    assert all(str(v) in normalized for v in pos+size), (name,'unity',ujoined)
    assert all(str(v) in eline for v in pos+size), (name,'unreal',eline)
for needle in ('for (int i = 0; i < 13; i++)','for (int i = 0; i < 4; i++)','for (int level = 0; level < 3; level++)'):
    assert needle in u, needle
for needle in ('for (int i=0;i<13;i++)','for (int i=0;i<4;i++)','for (int level=0;level<3;level++)'):
    assert needle in e, needle
print('CROSS_ENGINE_PRESENTATION_PARITY_PASS')
