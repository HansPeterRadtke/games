#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
build="${TMPDIR:-/tmp}/cross-platform-photoreal-core-$(id -u)"
cmake -S "$root" -B "$build" -DCMAKE_BUILD_TYPE=Release
cmake --build "$build" --parallel 2
ctest --test-dir "$build" --output-on-failure
"$build/simulation_benchmark"
"$build/world_slice_runner" "$build/world_slice.save"
python3 "$root/assets/tools/validate_manifests.py" "$root/assets/schema/primitive-workshop.manifest.json"
python3 "$root/tests/asset_manifest_tests.py"
