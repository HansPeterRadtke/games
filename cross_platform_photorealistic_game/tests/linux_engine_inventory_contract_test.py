from pathlib import Path
import sys
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'scripts'))
from inspect_linux_engine_prerequisites import inventory
x = inventory(['/nonexistent/unity-editor-for-contract-test'])
assert x['schema'] == 'linux-game-engine-prerequisites-v1'
assert x['editors'][0]['exists'] is False
assert 'c++' in x['tools'] and 'UnrealEditor' in x['tools']
assert 'display_present' in x['graphics_session']
assert 'no broker grant' in x['warning']
print('LINUX_ENGINE_INVENTORY_CONTRACT_PASS local code test only')
