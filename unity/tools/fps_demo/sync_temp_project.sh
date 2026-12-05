#!/usr/bin/env bash
# Create-only offline isolation, not a resync of an existing project.
set -euo pipefail
script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo_root=$(git -C "$script_dir" rev-parse --show-toplevel)
MAIN_PROJECT="${MAIN_PROJECT:-$repo_root/unity/projects/fps_demo}"
PACKAGE_ROOT="${PACKAGE_ROOT:-$repo_root/unity/packages}"
if [[ "${RESET_TEMP_ROOT:-0}" != 0 || "${SEED_LIBRARY:-0}" != 0 || -n "${TEMP_ROOT:-}" ]]; then
  echo "Legacy reset, cache seeding and reused TEMP_ROOT are not supported. Choose a new TEMP_PROJECT." >&2
  exit 2
fi
: "${TEMP_PROJECT:?Choose a new absolute TEMP_PROJECT with an existing parent directory}"
[[ "$TEMP_PROJECT" = /* ]] || { echo "TEMP_PROJECT must be absolute" >&2; exit 2; }
# The caller must establish exclusive access and admit substantial copying.
# No source links are created, even for first-party packages.
exec python3 -B "$script_dir/prepare_isolated_project.py" create \
  --project "$MAIN_PROJECT" --source-root "$PACKAGE_ROOT" --destination "$TEMP_PROJECT" \
  --local-packs "${TEMP_ASSET_DIRS:-}" --max-bytes "${HPR_ISOLATION_MAX_BYTES:-134217728}"
