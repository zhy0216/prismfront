#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)"
cd "$project_dir"

if ! command -v dotnet >/dev/null 2>&1; then
    printf '%s\n' '请安装 .NET 10 SDK，并确保 dotnet 命令可用。' >&2
    exit 1
fi

if [[ -n "${GODOT_BIN:-}" ]]; then
    candidates=("$GODOT_BIN")
else
    candidates=(godot4 godot-mono godot)
    for app_dir in /Applications "$HOME/Applications" "$HOME/Downloads"; do
        candidates+=(
            "$app_dir/Godot_mono.app/Contents/MacOS/Godot"
            "$app_dir/Godot.app/Contents/MacOS/Godot"
        )
    done
fi

godot_bin=''
for candidate in "${candidates[@]}"; do
    if ! version="$("$candidate" --version 2>/dev/null)"; then
        continue
    fi
    case "$version" in
        4.*mono*|4.*Mono*|4.*.NET*|4.*dotnet*)
            godot_bin="$candidate"
            break
            ;;
    esac
done

if [[ -z "$godot_bin" ]]; then
    printf '%s\n' '找不到支持 C# 的 Godot 4。请将 GODOT_BIN 设为 Godot 4.7.2 .NET 可执行文件的路径。' >&2
    exit 1
fi

dotnet build "$project_dir/Prismfront.csproj" --nologo
"$godot_bin" --headless --path "$project_dir" --import
exec "$godot_bin" --path "$project_dir" "$@"
