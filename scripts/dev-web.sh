#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

usage() {
    printf '%s\n' '用法  ./scripts/dev-web.sh [--no-build]' \
        '默认重新构建官网和游戏。使用 --no-build 直接预览 build/web。'
}

if (( $# > 1 )); then usage >&2; exit 2; fi
case "${1:-}" in
    -h|--help) usage; exit 0 ;;
    --no-build)
        if [[ ! -f build/web/index.html || ! -f build/web/play/index.html ]]; then
            echo '缺少网页版文件，请先运行 ./scripts/dev-web.sh。' >&2
            exit 1
        fi ;;
    '') ./scripts/deploy-web.sh --build-only ;;
    *) usage >&2; exit 2 ;;
esac

port="${WEB_PORT:-8080}"
printf '官网  http://127.0.0.1:%s/\n游戏  http://127.0.0.1:%s/play/\n' "$port" "$port"
exec python3 -m http.server "$port" --bind 127.0.0.1 --directory build/web
