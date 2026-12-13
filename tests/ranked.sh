#!/usr/bin/env bash
# Run real Godot clients against a disposable instance, including a restart.
set -euo pipefail
cd "$(dirname "$0")/.."
work="$(mktemp -d)"
port=$((31000 + RANDOM % 15000))
server=""
stop_server() {
    if [[ -n "$server" ]]; then
        kill "$server" 2>/dev/null || true
        wait "$server" || true
        server=""
    fi
}
cleanup() {
    stop_server
    if [[ -f "$work/server.log" ]]; then
        grep -A 20 '^fail:' "$work/server.log" || true
    fi
    rm -rf "$work"
}
trap cleanup EXIT
start_server() {
    dotnet server/bin/Debug/net10.0/Prismfront.Server.dll --urls="http://127.0.0.1:$port" \
        --db="$work/ladder.db" >>"$work/server.log" 2>&1 &
    server=$!
    for attempt in {1..100}; do
        if ! kill -0 "$server" 2>/dev/null; then break; fi
        if curl -fs "http://127.0.0.1:$port/health" >/dev/null; then return; fi
        sleep 0.1
    done
    cat "$work/server.log" >&2
    exit 1
}
dotnet build server --nologo
start_server
godot --headless -- test-ranked --port="$port" --profiles="$work/keys"
stop_server
start_server
godot --headless -- test-ranked --port="$port" --profiles="$work/keys" --restart
if [[ "${1:-}" == "--ui" ]]; then
    shift
    godot --audio-driver Dummy --resolution 1280x720 --fixed-fps 30 -- ui-test --ranked-port="$port" "$@"
fi
! grep -q '^fail:' "$work/server.log"
