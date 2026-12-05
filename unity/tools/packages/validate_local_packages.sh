#!/usr/bin/env bash
set -euo pipefail
script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
# The caller owns the licensed, resource-admitted Editor job. Do not silently
# switch user, reuse projects, delete package trees or invoke a reflection runner.
exec python3 -B "$script_dir/validate_local_packages.py" "$@"
