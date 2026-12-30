from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
u=(ROOT/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
e=(ROOT/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
def vectors(text, token):
    start=text.index(token)
    tail=text[start:]
    return re.findall(r'new Vector3\(([^)]*)\)',tail)[:2]
def fv(part):
    return tuple(float(x.strip().rstrip('f')) for x in part.split(','))
for name, pos, size in [
    ('WorkbenchTop',(3.5,.96,0),(1.38,.11,1.2)),
    ('SafetyStripe',(4.53,.10,0),(.07,.18,3.8)),
]:
    uv=vectors(u,f'Decoration("{name}"')
    ev=re.findall(r'FVector\(([^)]*)\)', e[e.index(f'TEXT("{name}")'):])[:2]
    assert tuple(fv(x) for x in uv)==(pos,size), (name,'unity',uv)
    assert tuple(fv(x) for x in ev)==(pos,size), (name,'unreal',ev)
assert 'for (int i = 0; i < 13; i++)' in u and 'for (int i=0;i<13;i++)' in e
assert 'for (int i = 0; i < 4; i++)' in u and 'for (int i=0;i<4;i++)' in e
assert 'for (int level = 0; level < 3; level++)' in u and 'for (int level=0;level<3;level++)' in e
print('CROSS_ENGINE_PRESENTATION_PARITY_PASS')
