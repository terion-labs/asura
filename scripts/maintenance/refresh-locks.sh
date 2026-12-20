#!/usr/bin/env bash
# Run on Apple Silicon. The Linux compiler lock is refreshed on Linux.
set -euo pipefail

restore() {
    ./.dotnet/dotnet restore "$@" --force-evaluate --verbosity quiet
}

restore Asura.slnx -p:AsuraWindowsBuild=true
restore Asura.slnx
for rid in linux-x64 linux-arm64 osx-x64 osx-arm64 win-x64; do
    restore src/Asura.Desktop -r "$rid"
    restore src/Asura.Backend -r "$rid"
done
restore src/Asura.Desktop -r osx-arm64 -p:AsuraMacReleaseNativeAot=true
for project in scripts/acceptance/*/*.csproj; do
    restore "$project"
done
restore scripts/acceptance/browser-storage -r osx-arm64
restore scripts/acceptance/browser-agent -r osx-arm64 -p:AsuraBrowserAcceptanceNativeAot=true
./.dotnet/dotnet restore Asura.slnx --locked-mode
