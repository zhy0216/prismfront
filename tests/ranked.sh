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
    dotnet "$1" --urls="http://127.0.0.1:$port" --db="$work/ladder.db" "${@:2}" >>"$work/server.log" 2>&1 &
    server=$!
    for attempt in {1..100}; do
        if ! kill -0 "$server" 2>/dev/null; then break; fi
        if curl -fs "http://127.0.0.1:$port/health" >/dev/null; then return; fi
        sleep 0.1
    done
    cat "$work/server.log" >&2
    exit 1
}
dotnet run --project bot/tests/BotTests.csproj -c Release
dotnet run --project bot/training/Prismfront.Training.csproj -c Release -- --check
# A tiny holdout can exercise both paths but must never promote a profile.
dotnet run --project bot/training -c Release --no-build -- \
    --phase verify --from original --policy current --decks current --validation 4 --out "$work/verify"
cmp "$work/verify/initial.json" "$work/verify/profile.json"
test -s "$work/verify/report.json"
test -s "$work/verify/summary.md"
dotnet run --project server/tests/AccountTests.csproj
ranked=server/bin/Debug/net10.0/Prismfront.Server.dll
start_server "$ranked"
godot --headless -- test-ranked --port="$port" --profiles="$work/keys"
stop_server
start_server "$ranked" --PRISMFRONT_BOT_WAIT_SECONDS=2
godot --headless -- test-ranked --port="$port" --profiles="$work/keys" --restart
stop_server
start_server server/tests/bin/Debug/net10.0/AccountTests.dll --mailbox="$work/otp"
godot --headless -- test-ranked --port="$port" --profiles="$work/deck-keys" --mailbox="$work/otp"
if [[ "${1:-}" == "--ui" ]]; then
    shift
    godot --audio-driver Dummy --resolution 1280x720 --fixed-fps 30 -- ui-test --ranked-port="$port" --mailbox="$work/otp" "$@"
fi
! grep -E '(^fail:|Using fallback for ranked bot)' "$work/server.log"
