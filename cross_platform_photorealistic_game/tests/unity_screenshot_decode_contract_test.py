from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'scripts/verify_unity_player_windows.ps1').read_text()
assert 'System.Drawing.Bitmap' in s
assert 'if ($bitmap.Width -lt 320 -or $bitmap.Height -lt 240)' in s
assert 'HashSet[int]' in s
assert 'if ($colors.Count -lt 5)' in s
assert 'WORLD_SLICE_FRAME_CHECK' in s
assert '$bitmap.Dispose()' in s
assert s.index('WORLD_SLICE_FRAME_CHECK') < s.index('WORLD_SLICE_VERIFIED')
print('UNITY_SCREENSHOT_DECODE_CONTRACT_PASS')
