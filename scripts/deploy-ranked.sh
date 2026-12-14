#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname -- "${BASH_SOURCE[0]}")/.."

# Only send the published Linux binaries and runtime image definition to Railway.
mkdir -p build
work="$(mktemp -d "$PWD/build/ranked.XXXXXXXX")"
trap 'rm -rf -- "$work"' EXIT
dotnet publish server/Prismfront.Server.csproj -c Release -r linux-x64 \
    --self-contained false -p:DebugType=None -o "$work/app" --nologo
cp server/deploy/{Dockerfile,railway.toml} "$work/"
railway up "$work" --path-as-root --no-gitignore \
    --project fa34a4a4-6259-4fcb-bd7d-a7ffc37b380a --environment production --service ranked \
    --message "Prismfront ranked $(git rev-parse --short HEAD)" "$@"
