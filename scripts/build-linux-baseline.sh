#!/usr/bin/env bash
set -euo pipefail
repository="$(cd -- "$(dirname -- "$0")/.." && pwd -P)"
case "$1" in
    linux-x64) platform=linux/amd64 ;;
    linux-arm64) platform=linux/arm64 ;;
    *) echo "Unsupported Linux RID: $1" >&2; exit 64 ;;
esac
docker build --platform "${platform}" --build-arg "RID=$1" --target "$2" \
    --file "${repository}/scripts/linux-payloads.Dockerfile" \
    --output "type=local,dest=$3" "${repository}"
