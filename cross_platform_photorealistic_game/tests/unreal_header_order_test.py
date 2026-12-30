from pathlib import Path
root=Path(__file__).resolve().parents[1]
h=(root/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h').read_text().splitlines()
idx=h.index('#include "GameCoreWorldComponent.generated.h"')
trailing=[x for x in h[idx+1:] if x.strip() and not x.strip().startswith('//')]
assert not trailing, trailing
assert idx>0
print('UNREAL_GENERATED_HEADER_LAST_INCLUDE_PASS')
