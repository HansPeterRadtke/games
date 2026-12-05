#!/usr/bin/env bash
set -euo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo_root=$(git -C "$script_dir" rev-parse --show-toplevel)
config_path="$script_dir/release_packages.json"
packages_root="$repo_root/unity/packages"
template_runner="$script_dir/HprPackageExportRunner.cs"
screenshot_runner="$script_dir/HprPackageScreenshotRunner.cs"
# Candidate preparation is private and create-only.
unity_bin="${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.4.0f1/Editor/Unity}"
: "${WORK_ROOT:?Set WORK_ROOT to a fresh absolute private candidate directory}"
[[ "$(id -un)" == hans ]] || { echo "Run as the licensed project owner" >&2; exit 2; }
work_root="$WORK_ROOT"
projects_root="$work_root/projects"
artifacts_root="$work_root/artifacts"
dist_artifacts_root="$work_root/dist"
log_dir="$work_root/logs"
report_path="$work_root/package-sale-prep.md"
[[ -z "${DIST_ARTIFACTS_ROOT:-}${LOG_DIR:-}${REPORT_PATH:-}" ]] || {
  echo "Outputs must remain within the new WORK_ROOT" >&2; exit 2;
}
python3 -B - "$work_root" "$repo_root" <<'ROOTCHECK'
import os, stat, sys
from pathlib import Path
p, repo = map(Path, sys.argv[1:])
if not p.is_absolute() or str(p) != os.path.abspath(p) or p == repo or p.is_relative_to(repo) or repo.is_relative_to(p):
    raise SystemExit("WORK_ROOT must be an absolute private directory outside the repository")
if os.path.lexists(p):
    raise SystemExit("Existing WORK_ROOT refused; nothing replaced")
for parent in p.parents:
    if not stat.S_ISDIR(parent.lstat().st_mode):
        raise SystemExit("WORK_ROOT requires ordinary existing parent directories")
ROOTCHECK

if [[ ! -x "$unity_bin" ]]; then
  echo "Unity editor not found: $unity_bin" >&2
  exit 1
fi

run_as_hans() {
  local -a runtime_env=(
    HOME=/home/hans USER=hans LOGNAME=hans
    DISPLAY="${DISPLAY:-:1}"
    XAUTHORITY="${XAUTHORITY:-/home/hans/.Xauthority}"
    XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/1000}"
    DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus}"
  )
  if [[ "$(id -un)" == "hans" ]]; then
    env "${runtime_env[@]}" "$@"
  else
    runuser -u hans -- env "${runtime_env[@]}" "$@"
  fi
}

if [[ $# -eq 0 ]]; then
  echo "Select explicit sellable package names" >&2
  exit 2
fi
requested_packages=("$@")
package_text=$(python3 -B - "$config_path" "$repo_root" "${requested_packages[@]}" <<'PY'
import importlib.util, json, sys
from pathlib import Path
config, repo = map(Path, sys.argv[1:3])
requested = sys.argv[3:]
entries = {e["name"]: e for e in json.loads(config.read_text())["sellable_packages"]}
if len(set(requested)) != len(requested) or any(n not in entries for n in requested):
    raise SystemExit("Unknown or duplicate sellable package")
spec = importlib.util.spec_from_file_location("validation", repo / "unity/tools/packages/validate_local_packages.py")
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
for name in requested:
    plan = m.source_plan(repo / "unity/packages", [name], True)
    method = entries[name]["execute_method"]
    if not m.METHOD.fullmatch(method):
        raise SystemExit("Invalid configured validation method")
    print(f"{name}|{method}|{','.join(plan['resolved'])}")
PY
)
mapfile -t package_specs <<< "$package_text"
[[ -n "${package_specs[0]:-}" ]] || exit 2
mkdir -m 700 -- "$work_root"
mkdir -- "$projects_root" "$artifacts_root" "$dist_artifacts_root" "$log_dir"
summary_lines=()
timestamp="$(date +%Y%m%d_%H%M%S)"

for spec in "${package_specs[@]}"; do
  package_name="${spec%%|*}"
  rest="${spec#*|}"
  execute_method="${rest%%|*}"
  resolved_csv="${rest#*|}"
  IFS=',' read -r -a resolved_packages <<<"$resolved_csv"

  project_name="sale_${package_name//./_}"
  project_path="$projects_root/$project_name"
  artifact_dir="$artifacts_root/$package_name"
  dist_artifact_dir="$dist_artifacts_root/$package_name"
  unitypackage_path="$artifact_dir/${package_name}.unitypackage"
  zip_path="$artifact_dir/${package_name}_upm.zip"
  info_path="$artifact_dir/${package_name}_info.txt"
  dist_unitypackage_path="$dist_artifact_dir/${package_name}.unitypackage"
  dist_zip_path="$dist_artifact_dir/${package_name}_upm.zip"
  dist_info_path="$dist_artifact_dir/${package_name}_info.txt"
  screenshot_dir="$artifact_dir/screenshots"
  dist_screenshot_dir="$dist_artifact_dir/screenshots"

  # Fresh root only; no removal or ownership changes.
  mkdir -- "$artifact_dir" "$dist_artifact_dir" "$screenshot_dir"
  [[ ! -e "$project_path" && ! -L "$project_path" ]] || exit 2

  validate_log="$log_dir/${timestamp}_${package_name//./_}_validate.log"
  if run_as_hans env \
      TEMP_ROOT="$projects_root" \
      PROJECT_NAME="$project_name" \
      LOG_DIR="$log_dir" \
      EXECUTE_METHOD="$execute_method" \
      RUN_TESTS=1 \
      bash "$repo_root/unity/tools/packages/validate_local_packages.sh" "$package_name" >"$validate_log" 2>&1; then
    :
  else
    echo "Validation failed for $package_name. See $validate_log" >&2
    tail -n 50 "$validate_log" >&2 || true
    exit 1
  fi

  run_as_hans python3 - <<'PY' "$project_path" "$packages_root" "$template_runner" "$screenshot_runner" "${resolved_packages[@]}"
from pathlib import Path
import shutil
import sys

project_path = Path(sys.argv[1])
packages_root = Path(sys.argv[2])
template_runner = Path(sys.argv[3])
screenshot_runner = Path(sys.argv[4])
resolved_packages = sys.argv[5:]

assets_dir = project_path / "Assets"
packages_dir = project_path / "Packages"
editor_dir = assets_dir / "Editor"
editor_dir.mkdir(parents=True, exist_ok=True)
shutil.copy2(template_runner, editor_dir / "HprPackageExportRunner.cs")
meta_template = template_runner.with_suffix(template_runner.suffix + ".meta")
if meta_template.exists():
    shutil.copy2(meta_template, editor_dir / "HprPackageExportRunner.cs.meta")
shutil.copy2(screenshot_runner, editor_dir / "HprPackageScreenshotRunner.cs")
screenshot_meta = screenshot_runner.with_suffix(screenshot_runner.suffix + ".meta")
if screenshot_meta.exists():
    shutil.copy2(screenshot_meta, editor_dir / "HprPackageScreenshotRunner.cs.meta")

# Move independently staged package trees into this private export project.
import os, stat
for root in (assets_dir, packages_dir, editor_dir):
    if not stat.S_ISDIR(root.lstat().st_mode):
        raise SystemExit("Nonordinary export directory")
if {p.name for p in packages_dir.glob("com.hpr.*")} != set(resolved_packages):
    raise SystemExit("Unexpected staged package inventory")
for package_name in resolved_packages:
    source = packages_dir / package_name
    target = assets_dir / package_name
    if not stat.S_ISDIR(source.lstat().st_mode) or os.path.lexists(target) or os.path.lexists(target.with_suffix(target.suffix + ".meta")):
        raise SystemExit("Existing export destination or nonordinary source")
for package_name in resolved_packages:
    (packages_dir / package_name).rename(assets_dir / package_name)
PY

  refresh_log="$log_dir/${timestamp}_${package_name//./_}_refresh.log"
  if run_as_hans "$unity_bin" -batchmode -nographics -quit -projectPath "$project_path" -logFile "$refresh_log" > /dev/null 2>&1; then
    :
  else
    echo "Refresh failed for $package_name. See $refresh_log" >&2
    tail -n 50 "$refresh_log" >&2 || true
    exit 1
  fi

  export_asset_paths=()
  for resolved_package in "${resolved_packages[@]}"; do
    export_asset_paths+=("Assets/${resolved_package}")
  done
  export_joined="$(IFS=';'; printf '%s' "${export_asset_paths[*]}")"
  export_log="$log_dir/${timestamp}_${package_name//./_}_export.log"

  if run_as_hans env \
      HPR_EXPORT_OUTPUT="$unitypackage_path" \
      HPR_EXPORT_ASSET_PATHS="$export_joined" \
      "$unity_bin" -batchmode -nographics -quit -projectPath "$project_path" -executeMethod HprPackageExportRunner.ExportFromEnvironment -logFile "$export_log" > /dev/null 2>&1; then
    :
  else
    echo "Export failed for $package_name. See $export_log" >&2
    tail -n 50 "$export_log" >&2 || true
    exit 1
  fi

  if [[ ! -s "$unitypackage_path" ]]; then
    echo "Missing export artifact: $unitypackage_path" >&2
    exit 1
  fi

  screenshot_log="$log_dir/${timestamp}_${package_name//./_}_screenshot.log"

  if run_as_hans env \
      HPR_SCREENSHOT_PACKAGE="$package_name" \
      HPR_SCREENSHOT_OUTPUT_DIR="$screenshot_dir" \
      HPR_SCREENSHOT_WIDTH=1920 \
      HPR_SCREENSHOT_HEIGHT=1080 \
      "$unity_bin" -batchmode -quit -projectPath "$project_path" -executeMethod HPR.HprPackageScreenshotRunner.CapturePackageSetFromEnvironment -logFile "$screenshot_log" > /dev/null 2>&1; then
    :
  else
    echo "Screenshot capture failed for $package_name. See $screenshot_log" >&2
    tail -n 50 "$screenshot_log" >&2 || true
    exit 1
  fi

  for screenshot_name in 01_overview.png 02_workflow.png 03_details.png; do
    if [[ ! -s "$screenshot_dir/$screenshot_name" ]]; then
      echo "Missing screenshot artifact: $screenshot_dir/$screenshot_name" >&2
      exit 1
    fi
  done

  run_as_hans /data/bin/zip.sh "$packages_root/$package_name" "$zip_path" >/dev/null
  cp "$unitypackage_path" "$dist_unitypackage_path"
  cp "$zip_path" "$dist_zip_path"
  cp -R "$screenshot_dir" "$dist_artifact_dir/"

  {
    echo "package: $package_name"
    echo "project: $project_path"
    echo "unitypackage: $unitypackage_path"
    echo "unitypackage_size_bytes: $(stat -c %s "$unitypackage_path")"
    echo "upm_zip: $zip_path"
    echo "upm_zip_size_bytes: $(stat -c %s "$zip_path")"
    echo "resolved_packages: ${resolved_packages[*]}"
    echo "validator_method: $execute_method"
    echo "validate_log: $validate_log"
    echo "refresh_log: $refresh_log"
    echo "export_log: $export_log"
    echo "screenshots:"
    echo "  - $screenshot_dir/01_overview.png"
    echo "  - $screenshot_dir/02_workflow.png"
    echo "  - $screenshot_dir/03_details.png"
    echo "private_candidate_screenshots:"
    echo "  - $dist_screenshot_dir/01_overview.png"
    echo "  - $dist_screenshot_dir/02_workflow.png"
    echo "  - $dist_screenshot_dir/03_details.png"
    echo "screenshot_log: $screenshot_log"
  } >"$info_path"
  cp "$info_path" "$dist_info_path"

  summary_lines+=("- \`$package_name\`: project \`$project_path\`, unitypackage \`$dist_unitypackage_path\`, zip \`$dist_zip_path\`, dependencies \`${resolved_packages[*]}\`")
done

PROJECTS_ROOT="$projects_root" LOG_DIR="$log_dir/official-validator" bash "$script_dir/run_official_asset_store_validator.sh" "${requested_packages[@]}"
# Listing generation and seller acceptance are separate; no shared writes.

mapfile -t report_summary_lines < <(python3 - <<'PY' "$config_path" "$packages_root" "$projects_root" "$dist_artifacts_root"
import json
import sys
from pathlib import Path

config = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
packages_root = Path(sys.argv[2])
projects_root = Path(sys.argv[3])
dist_root = Path(sys.argv[4])

def resolve(name: str):
    resolved = []
    seen = set()
    def visit(package_name: str):
        if package_name in seen:
            return
        seen.add(package_name)
        manifest = json.loads((packages_root / package_name / "package.json").read_text(encoding="utf-8"))
        for dep_name in manifest.get("dependencies", {}):
            if dep_name.startswith("com.hpr."):
                visit(dep_name)
        resolved.append(package_name)
    visit(name)
    return resolved

for entry in config["sellable_packages"]:
    name = entry["name"]
    artifact_dir = dist_root / name
    unitypackage = artifact_dir / f"{name}.unitypackage"
    upm_zip = artifact_dir / f"{name}_upm.zip"
    info = artifact_dir / f"{name}_info.txt"
    screenshots = artifact_dir / "screenshots"
    if not (unitypackage.is_file() and upm_zip.is_file() and info.is_file() and screenshots.is_dir()):
        continue
    project = projects_root / f"sale_{name.replace('.', '_')}"
    deps = " ".join(resolve(name))
    print(f"- `{name}`: project `{project}`, unitypackage `{unitypackage}`, zip `{upm_zip}`, dependencies `{deps}`")
PY
)

cat >"$report_path" <<EOF
# Package Sale Preparation

Generated on $(date --iso-8601=seconds)

## Current prepared sellable packages
$(printf '%s\n' "${report_summary_lines[@]}")

## Artifact root
- \`$artifacts_root\`

## Private candidate artifact root
- \`$dist_artifacts_root\`
- each package directory now contains the exported \`.unitypackage\`, UPM zip, three unreviewed screenshot candidates and info file; no seller acceptance

## Project root
- \`$projects_root\`

## Official Asset Store Tools validation
- Command: \`unity/tools/release/run_official_asset_store_validator.sh\`
- Logs: \`$log_dir/official-validator\`

## Human-only steps left
- See \`doc/human-only-final-steps.md\`.

## Not prepared for sale
- Packages outside the frozen sellable set in \`unity/tools/release/release_packages.json\` remain excluded for engineering reasons and are not included in these artifacts.
EOF

echo "Prepared sale artifacts:"
printf ' - %s\n' "${requested_packages[@]}"
echo "Projects: $projects_root"
echo "Artifacts: $artifacts_root"
echo "Report: $report_path"
