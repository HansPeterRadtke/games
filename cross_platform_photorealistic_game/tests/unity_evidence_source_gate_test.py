from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'scripts/collect_unity_world_slice_evidence.ps1').read_text()
assert 'if ($gitSha -ne $gitRemote)' in s
assert 'Evidence source mismatch:' in s
assert "Cannot verify remote main revision" in s
assert "WORLD_SLICE_PLAYER_FAIL" in s
assert 'smoke log contains failure marker' in s
assert s.index('if ($gitSha -ne $gitRemote)') < s.index('$manifest = [ordered]@{')
print('UNITY_EVIDENCE_SOURCE_GATE_PASS')
