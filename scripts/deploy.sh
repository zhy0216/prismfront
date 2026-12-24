#!/usr/bin/env bash
set -euo pipefail

usage() {
    printf '%s\n' '用法  ./scripts/deploy.sh' '构建并校验网页版，然后依次发布排位服和网页版。'
}

if (( $# )); then
    case "$1" in
        -h|--help) usage; exit 0 ;;
        *) usage >&2; exit 2 ;;
    esac
fi

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
./scripts/deploy-web.sh --build-only
./scripts/deploy-ranked.sh
exec ./scripts/deploy-web.sh --deploy-only
