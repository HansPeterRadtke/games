#!/usr/bin/env bash
set -euo pipefail
script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo_root=$(git -C "$script_dir" rev-parse --show-toplevel)
UNITY_VERSION="${UNITY_VERSION:-6000.4.0f1}"
UNITY_ROOT="${UNITY_ROOT:-/data/apps/Unity/Hub/Editor}"
UNITY_BIN="${UNITY_BIN:-$UNITY_ROOT/$UNITY_VERSION/Editor/Unity}"
WORKSPACE_ROOT="${WORKSPACE_ROOT:-$repo_root/unity}"
PROJECT_DIR="${PROJECT_DIR:-$WORKSPACE_ROOT/projects/fps_demo}"
BUILD_DIR="$PROJECT_DIR/Build/Linux"

if [[ ! -x "$UNITY_BIN" ]]; then
  echo "Unity editor not installed yet: $UNITY_BIN" >&2
  exit 1
fi

if [[ ! -d "$PROJECT_DIR/Assets" ]]; then
  if [[ -e "$PROJECT_DIR" || -L "$PROJECT_DIR" ]]; then
    echo "Refusing to create Unity project over an existing path: $PROJECT_DIR" >&2
    exit 1
  fi
  mkdir -p "$(dirname "$PROJECT_DIR")"
  "$UNITY_BIN" -batchmode -nographics -quit -createProject "$PROJECT_DIR" -logFile -
fi

# The caller must have an active broker grant and a licensed editor.
# Refuse conflicts and never erase customer package paths or Unity locks.
python3 "$script_dir/prepare_local_packages.py" --project "$PROJECT_DIR" \
  --source-root "$WORKSPACE_ROOT/packages" --apply

"$UNITY_BIN" -batchmode -nographics -quit -projectPath "$PROJECT_DIR" -executeMethod HPR.SceneBootstrap.EnsureProjectSetup -logFile -
mkdir -p "$BUILD_DIR"
"$UNITY_BIN" -batchmode -nographics -quit -projectPath "$PROJECT_DIR" -executeMethod HPR.SceneBootstrap.BuildLinux -logFile -

echo "Project ready: $PROJECT_DIR"
echo "Build output: $BUILD_DIR/FPSDemo.x86_64"
