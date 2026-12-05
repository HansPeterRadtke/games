#!/usr/bin/env bash
set -euo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo_root=$(git -C "$script_dir" rev-parse --show-toplevel)
config_path="$script_dir/release_packages.json"
validator="$repo_root/unity/tools/packages/validate_local_packages.sh"
plan_only=0
if [[ "${1:-}" == "--plan" ]]; then plan_only=1; shift; fi
if [[ $# -eq 0 ]]; then
  echo "Select explicit package names or --all-packages. Legacy full validation used the shared FPS project; game acceptance is separate." >&2
  exit 2
fi
# Command substitution propagates parse/selection failures, unlike mapfile
# reading a failed process substitution. Validate all names before any work.
entries_text=$(python3 - "$config_path" "$@" <<'PY'
import json, sys
from pathlib import Path
config = json.loads(Path(sys.argv[1]).read_text())
entries = {e["name"]: e["execute_method"] for e in config["sellable_packages"]}
requested = sys.argv[2:]
all_packages = requested == ["--all-packages"]
if all_packages:
    requested = list(entries)
if not requested or len(set(requested)) != len(requested) or any(p not in entries for p in requested):
    raise SystemExit("Unknown or duplicate sellable package selection")
for name in requested:
    print("package|" + name + "|" + entries[name])
if all_packages:
    for combo in config.get("package_combinations", []):
        if not combo or len(set(combo)) != len(combo) or any(p not in entries for p in combo):
            raise SystemExit("Invalid configured package combination")
        print("combo|" + "|".join(combo))
PY
)
mapfile -t entries <<< "$entries_text"
if [[ "${#entries[@]}" -eq 0 || -z "${entries[0]}" ]]; then exit 2; fi
# Public planning path: source closure and expected test coverage only.
if [[ "$plan_only" == 1 ]]; then
  for entry in "${entries[@]}"; do
    IFS='|' read -r -a fields <<< "$entry"
    if [[ "${fields[0]}" == "package" ]]; then
      RUN_TESTS=1 bash "$validator" --plan "${fields[1]}"
    else
      RUN_TESTS=1 bash "$validator" --plan "${fields[@]:1}"
    fi
  done
  exit 0
fi
if [[ $(id -u) -eq 0 ]]; then echo "Run as the licensed project owner, not root" >&2; exit 2; fi
# Call from an admitted and licensed Editor job. Every native invocation
# receives its own newly created project and evidence directory.
for entry in "${entries[@]}"; do
  IFS='|' read -r -a fields <<< "$entry"
  if [[ "${fields[0]}" == "package" ]]; then
    PROJECT_NAME= RUN_TESTS=1 EXECUTE_METHOD="${fields[2]}" bash "$validator" "${fields[1]}"
  else
    PROJECT_NAME= RUN_TESTS=1 EXECUTE_METHOD= bash "$validator" "${fields[@]:1}"
  fi
done
echo "Selected local package validation passed; buyer archive, rendering, official store validation and FPS build are separate gates."
