#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname -- "${BASH_SOURCE[0]}")/.."

usage() {
    printf '%s\n' '用法  scripts/dev-card.sh [--no-open] [--port 4178]' \
        '启动本机卡牌编辑器，默认打开浏览器，按 Ctrl+C 停止。'
}

port="${PORT:-4178}"
open_browser=1
while [[ $# -gt 0 ]]; do
    case "$1" in
        --no-open) open_browser=0 ;;
        --port) [[ $# -ge 2 ]] || { usage >&2; exit 2; }; port="$2"; shift ;;
        -h|--help) usage; exit 0 ;;
        *) usage >&2; exit 2 ;;
    esac
    shift
done
if [[ ! "$port" =~ ^[1-9][0-9]{0,4}$ ]] || (( port > 65535 )); then
    printf '%s\n' '端口应为 1 到 65535 之间的整数。' >&2
    exit 2
fi
if ! node -e 'process.exit(Number(process.versions.node.split(".")[0]) >= 22 ? 0 : 1)' 2>/dev/null; then
    printf '%s\n' '请安装 Node.js 22 或更高版本。' >&2
    exit 1
fi

source scripts/prepare-godot.sh
export GODOT_BIN="$godot_bin"
exec node scripts/card-editor/server.mjs "$port" "$open_browser"
