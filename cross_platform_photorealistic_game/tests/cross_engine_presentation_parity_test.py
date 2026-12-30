from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
u=(ROOT/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
e=(ROOT/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
num=r'-?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?'
def nums(s):
    return [float(x) for x in re.findall(num,s)]
for name, pos, size in [
    ('WorkbenchTop',(3.5,.96,0),(1.38,.11,1.2)),
    ('SafetyStripe',(4.53,.10,0),(.07,.18,3.8)),
]:
    uline=next(x for x in u.splitlines() if f'Decoration("{name}"' in x)
    uidx=u.splitlines().index(uline)
    ujoined=' '.join(u.splitlines()[uidx:uidx+2])
    eline=next(x for x in e.splitlines() if f'TEXT("{name}")' in x)
    un=nums(ujoined)[:6]
    en=nums(eline)[:6]
    assert tuple(un[:3])==pos and tuple(un[3:6])==size, (name,'unity',un)
    assert tuple(en[:3])==pos and tuple(en[3:6])==size, (name,'unreal',en)
for needle in ('for (int i = 0; i < 13; i++)','for (int i = 0; i < 4; i++)','for (int level = 0; level < 3; level++)'):
    assert needle in u, needle
for needle in ('for (int i=0;i<13;i++)','for (int i=0;i<4;i++)','for (int level=0;level<3;level++)'):
    assert needle in e, needle
print('CROSS_ENGINE_PRESENTATION_PARITY_PASS')
