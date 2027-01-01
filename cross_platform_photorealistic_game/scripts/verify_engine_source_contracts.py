#!/usr/bin/env python3
"""Run every Unity/Unreal source contract as a subprocess; never claim engine acceptance."""
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
tests = sorted(set((ROOT / "tests").glob("unity*_test.py")) |
               set((ROOT / "tests").glob("unreal*_test.py")))
if not tests:
    raise SystemExit("No engine source contracts found")
failures = []
for path in tests:
    result = subprocess.run([sys.executable, str(path)], cwd=ROOT,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                            text=True, timeout=60, check=False)
    if result.returncode:
        failures.append(path.name)
        print(result.stdout[-3000:], file=sys.stderr)
        print(f"SOURCE_CONTRACT_FAIL {path.name}", file=sys.stderr)
    else:
        print(f"SOURCE_CONTRACT_PASS {path.name}")
print(f"ENGINE_SOURCE_CONTRACTS total={len(tests)} failed={len(failures)} native_engine_run=0")
if failures:
    raise SystemExit(1)
