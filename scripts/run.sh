#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
cd "$project_dir"

source scripts/prepare-godot.sh
"$godot_bin" --headless --path "$project_dir" --import
exec "$godot_bin" --path "$project_dir" "$@"
