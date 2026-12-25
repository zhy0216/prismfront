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
# Train all three components, then import the candidates for an independent
# check. Neither run has enough validation games to replace its starting bot.
dotnet run --project bot/training -c Release --no-build -- \
    --generations 1 --population 2 --pairs 1 --draft-games 4 --validation 4 --out "$work/train"
dotnet run --project bot/training -c Release --no-build -- \
    --phase verify --from original --validation 4 --out "$work/verify" \
    --policy "$work/train/policy-candidate.json" --decks "$work/train/decks-candidate.json" \
    --draft "$work/train/draft-candidate.json"
for run in "$work/train" "$work/verify"; do
    cmp "$run/initial.json" "$run/profile.json"
    test -s "$run/report.json"
    test -s "$run/summary.md"
done
# A challenge must preserve both complete versions and record both seats
# in each mode. Two pairs per mode are never enough for a passing result.
dotnet run --project bot/training -c Release --no-build -- \
    --phase challenge --from "$work/verify/initial.json" --challenger current \
    --seed 147391 --validation 2 --target 90 --out "$work/challenge"
cmp "$work/verify/initial.json" "$work/challenge/baseline.json"
cmp "$work/train/initial.json" "$work/challenge/challenger.json"
grep -q '"reached": false' "$work/challenge/report.json"
grep -q '"games": 8,' "$work/challenge/report.json"
for format in constructed draft; do
    test "$(grep -Ec "^$format,.*,(win|loss|draw),(win|loss|draw)$" "$work/challenge/pairs.csv")" -eq 2
done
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
