from pathlib import Path
import re, json
p=Path(__file__).resolve().parents[1] / 'tests/c_api_world_slice_runner.cpp'
s=p.read_text()
assert 'C_API_WORLD_SLICE_RECEIPT' in s
for key in ['start_x','reached_x','changed_x','restored_x','restored_y','restored_z','grounded','interactable_42','save_bytes']:
    assert f'"\\"{key}\\"' in s or f'\"{key}\"' in s
assert 'world-slice-receipt-v1' in s
print('C_API_WORLD_SLICE_RECEIPT_CONTRACT_PASS')
