from pathlib import Path
root=Path(__file__).resolve().parents[1]
runner=(root/'scripts/verify_unity_player_windows.ps1').read_text()
collector=(root/'scripts/collect_unity_world_slice_evidence.ps1').read_text()
for term in ('unity-world-slice-runtime-v1','$process.Id','$process.ExitCode',
             '$bitmapWidth','$bitmapHeight','$sampledColors','world-slice-runtime-receipt.json',
             'screenshot_sha256','executable_sha256','log_sha256'):
    assert term in runner,term
for term in ('world-slice-runtime-receipt.json','Missing real player runtime receipt',
             '$runtime.exit_code -ne 0','$runtime.pid -le 0','$runtime.sampled_colors -lt 5',
             '$runtime.screenshot_sha256','$runtime.executable_sha256','$runtime.log_sha256',
             '$runtime.pass_marker -ne $pass.Line','runtime_receipt=[ordered]@'):
    assert term in collector,term
assert runner.index('WORLD_SLICE_FRAME_CHECK') < runner.index("$receipt = [ordered]@{")
assert 'Unity player logged a failure marker despite PASS marker' in runner
assert 'Unity player did not emit a screenshot-bearing PASS marker' in runner
assert 'Unity player PASS marker has no screenshot path' in runner
assert collector.index("throw 'Player runtime receipt hashes or PASS marker do not match current evidence'") < collector.index('$manifest = [ordered]@{')
print('UNITY_RUNTIME_RECEIPT_CONTRACT_PASS')
