#!/usr/bin/env bash
# Exercise the packaged ELF and its private dependencies on a fresh session bus.
set -euo pipefail
tool="$(realpath "$1")"
scratch="$(mktemp -d)"
trap 'rm -rf -- "${scratch}"' EXIT
export HOME="${scratch}" XDG_DATA_HOME="${scratch}/data" XDG_RUNTIME_DIR="${scratch}/run"
mkdir -m 0700 -p "${XDG_RUNTIME_DIR}" "${XDG_DATA_HOME}"
timeout 30 dbus-run-session -- bash -eu -o pipefail -c '
    printf %s disposable | gnome-keyring-daemon --unlock --components=secrets >/dev/null
    printf %s probe | "$1" store --label=AsuraAppImageTest asura-smoke probe
    [[ "$("$1" lookup asura-smoke probe)" == probe ]]
    "$1" clear asura-smoke probe
' _ "${tool}"
