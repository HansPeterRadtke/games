#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
build="${TMPDIR:-/tmp}/cross-platform-photoreal-core-$(id -u)"
command -v rsvg-convert >/dev/null 2>&1 || { echo "rsvg-convert from librsvg2-bin is required to rasterize the committed previews" >&2; exit 2; }
cmake -S "$root" -B "$build" -DCMAKE_BUILD_TYPE=Release
cmake --build "$build" --target portable_game_cli --parallel 2
python3 "$root/tests/generate_portable_game_frames.py" --cli "$build/portable_game_cli" --output-dir "$root/docs/previews"
rsvg-convert "$root/docs/previews/workshop-before-isometric.svg" -o "$root/docs/previews/workshop-before-isometric.png"
rsvg-convert "$root/docs/previews/workshop-collected-isometric.svg" -o "$root/docs/previews/workshop-collected-isometric.png"
echo "PORTABLE_PREVIEWS_GENERATED svg=4 png=2"
