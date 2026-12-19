#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repository_dir="$(cd "${script_dir}/.." && pwd)"
mode="${1:---full}"

case "${mode}" in
    --quick|--full)
        ;;
    *)
        echo "Usage: $0 [--quick|--full]" >&2
        exit 2
        ;;
esac

source "${script_dir}/configure-macos-toolchain.sh"

if [[ -n "${ASURA_DOTNET:-}" ]]; then
    dotnet="${ASURA_DOTNET}"
elif [[ -x "${repository_dir}/.dotnet/dotnet" ]]; then
    dotnet="${repository_dir}/.dotnet/dotnet"
elif command -v dotnet >/dev/null 2>&1; then
    dotnet="$(command -v dotnet)"
else
    echo "The pinned .NET SDK is unavailable. Run ./scripts/bootstrap.sh first." >&2
    exit 1
fi

expected_sdk="$(
    sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' \
        "${repository_dir}/global.json" |
        head -n 1
)"
actual_sdk="$("${dotnet}" --version)"
if [[ -z "${expected_sdk}" || "${actual_sdk}" != "${expected_sdk}" ]]; then
    echo "Expected .NET SDK ${expected_sdk:-<unreadable>}, found ${actual_sdk}." >&2
    exit 1
fi

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
export ASURA_DOTNET="${dotnet}"
export NUGET_PACKAGES="${repository_dir}/.nuget/packages"

cd "${repository_dir}"

python3 -B -m unittest discover -s scripts/maintenance -p 'test_*.py'
python3 "${script_dir}/check-product-name.py"
python3 "${script_dir}/check-ui-copy.py"
python3 "${script_dir}/test-check-ui-copy.py"
python3 "${script_dir}/check-ui-literals.py"
python3 "${script_dir}/test-check-ui-literals.py"
python3 "${script_dir}/check-glossary.py"
python3 "${script_dir}/test-check-glossary.py"
python3 "${script_dir}/check-translations.py"
python3 "${script_dir}/test-check-translations.py"
python3 "${script_dir}/test-check-design-qa-locales.py"
python3 "${script_dir}/test-cef-keychain-scope.py"
python3 "${script_dir}/test-codex-shell-integration.py"
python3 "${script_dir}/test-gvisor-forwarding.py"
python3 "${script_dir}/test-workspace-runtime-toolchain.py"
python3 "${script_dir}/test-avalonia-source-archive.py"
"${script_dir}/check-network-native.sh" "${mode}"
if [[ "${mode}" == --full && "$(uname -s)" == Darwin ]]; then
    "${script_dir}/prepare-avalonia-native-macos.sh"
    if [[ "$(uname -m)" == arm64 ]]; then
        # The browser probe is outside Asura.slnx. Only the Native AOT
        # configuration includes the compiler in its osx-arm64 lock.
        "${dotnet}" build scripts/acceptance/browser-agent -c Release -r osx-arm64 \
            -p:AsuraBrowserAcceptanceNativeAot=true -p:RestoreLockedMode=true \
            --artifacts-path "${repository_dir}/.test-results/browser-agent-aot"
    fi
fi
"${dotnet}" tool restore
"${dotnet}" restore Asura.slnx --locked-mode
"${script_dir}/audit-dependencies.sh"
"${dotnet}" format Asura.slnx \
    --verify-no-changes \
    --no-restore \
    --exclude vendor/exclr8cef \
    --exclude vendor/sqlclient/tests/upstream \
    --severity warn
"${dotnet}" build Asura.slnx \
    --configuration Release \
    --no-restore \
    --nologo
"${script_dir}/test-section.sh" validate

run_test_project() {
    local project="$1"
    local project_name
    local results_directory
    local results_root
    local run
    local -a test_command

    project_name="$(basename "${project}" .csproj)"
    results_root="${ASURA_TEST_RESULTS_ROOT:-${repository_dir}/.test-results}"
    results_directory="${results_root}/${project_name}"

    while IFS='|' read -r run filter; do
        test_command=("${dotnet}" test "${project}" \
            --configuration Release \
            --no-build \
            --no-restore \
            --results-directory "${results_directory}" \
            --logger "trx;LogFileName=${project_name}${run}.trx")
        if [[ -n "${filter}" ]]; then
            test_command+=(--filter "${filter}")
        fi

        if [[ "${ASURA_COLLECT_COVERAGE:-0}" == "1" ]] &&
           grep -q '<PackageReference Include="coverlet.collector"' "${project}"; then
            test_command+=(--collect "XPlat Code Coverage")
        fi

        "${test_command[@]}"
    done < <("${script_dir}/test-processes.sh" "${project}")
}

if [[ "${mode}" == "--quick" ]]; then
    run_test_project \
        "${repository_dir}/tests/Asura.Architecture.Tests/Asura.Architecture.Tests.csproj"
else
    while IFS= read -r project; do
        run_test_project "${project}"
    done < <(find "${repository_dir}/tests" -mindepth 2 -maxdepth 2 -name '*.csproj' -print | sort)
fi
