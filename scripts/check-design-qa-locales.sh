#!/usr/bin/env bash
# Draws every Design QA capture in English and in each shipped language, then
# reports where a language's text does not fit although the English does.
#
#   ./scripts/check-design-qa-locales.sh                     every shipped language
#   ./scripts/check-design-qa-locales.sh de uk fi ja th vi   recommended layout checks
#
# ASURA_DESIGN_QA_CAPTURE_DIR keeps the captures; ASURA_DESIGN_QA_JOBS sets how
# many languages are drawn at once; ASURA_DESIGN_QA_ROUTES draws only the routes
# it names, separated by spaces. Build the solution in Release first.
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repository_dir="$(cd "${script_dir}/.." && pwd)"
if [[ -n "${ASURA_DESIGN_QA_CAPTURE_DIR:-}" ]]; then
    capture_dir="${ASURA_DESIGN_QA_CAPTURE_DIR}"
    mkdir -p "${capture_dir}"
    preserve_captures=1
else
    capture_dir="$(mktemp -d "${TMPDIR:-/tmp}/asura-design-qa-locales.XXXXXX")"
    preserve_captures=0
fi

cleanup() {
    status=$?
    if [[ "${status}" == "0" && "${preserve_captures}" == "0" ]]; then
        rm -rf "${capture_dir}"
    elif [[ "${status}" != "0" ]]; then
        echo "Locale captures preserved at ${capture_dir}" >&2
    fi
}
trap cleanup EXIT

dotnet="${ASURA_DOTNET:-${repository_dir}/.dotnet/dotnet}"
jobs="${ASURA_DESIGN_QA_JOBS:-4}"

cd "${repository_dir}"
if [[ "$#" -gt 0 ]]; then
    languages=("$@")
else
    languages=()
    while IFS= read -r language; do
        languages+=("${language}")
    done < <(python3 "${script_dir}/check-translations.py" --languages)
fi

# Text is measured in the face it is drawn in. On macOS that is SF Pro, which
# the headless platform cannot ask the system for; see WebsiteUiFontCollection.
font_option=()
if [[ "$(uname -s)" == Darwin ]]; then
    font_option=(--product-font)
fi

routes="${ASURA_DESIGN_QA_ROUTES:-}"
export capture_dir dotnet routes
draw() {
    local language="$1"
    shift
    # shellcheck disable=SC2086 # Route names are split on purpose.
    if ! "${dotnet}" "${repository_dir}/tools/Asura.DesignQa/bin/Release/net10.0/Asura.DesignQa.dll" \
        --culture "${language}" "$@" "${capture_dir}/${language}" ${routes} \
        >"${capture_dir}/${language}.log" 2>&1; then
        tail -n 20 "${capture_dir}/${language}.log" >&2
        echo "Design QA failed for ${language}; see ${capture_dir}/${language}.log" >&2
        return 1
    fi
    echo "Drew ${language}"
}
export -f draw
export repository_dir

printf '%s\n' en "${languages[@]}" |
    xargs -P "${jobs}" -I{} bash -c 'draw "$@"' _ {} "${font_option[@]}"

python3 "${script_dir}/check-design-qa-locales.py" "${capture_dir}"
