from pathlib import Path
root = Path(__file__).resolve().parents[1]
header = root / 'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h'

def check_header(text):
    includes = [line.strip() for line in text.splitlines() if line.lstrip().startswith('#include ')]
    assert includes, 'Unreal component has no includes'
    assert includes[-1] == '#include "GameCoreWorldComponent.generated.h"', includes
    assert includes.count('#include "GameCoreWorldComponent.generated.h"') == 1

check_header(header.read_text())
try:
    check_header(header.read_text() + '\n#include "Misc/Paths.h"\n')
except AssertionError:
    pass
else:
    raise AssertionError('An include after the generated header was not rejected')
print('UNREAL_GENERATED_HEADER_LAST_INCLUDE_PASS')
