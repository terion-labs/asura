#!/usr/bin/env bash
# Run inside the Debian build image. Keep the helper's libraries private to it.
set -euo pipefail
export LC_ALL=C
output="$1"
mkdir -p "${output}/lib" "${output}/licenses"
install -m 0755 /usr/bin/secret-tool "${output}/secret-tool"
packages=(libsecret-tools)
dependencies="$(ldd /usr/bin/secret-tool)"
if [[ "${dependencies}" == *'not found'* ]]; then
    echo "${dependencies}" >&2
    exit 1
fi
while read -r soname path; do
    owner="$(dpkg-query -S "*/${soname}")"
    package="${owner%%:*}"
    # Keep the loader and the glibc family together on the host.
    if [[ "${package}" == libc6 ]]; then continue; fi
    install -m 0644 "${path}" "${output}/lib/${soname}"
    packages+=("${package}")
done < <(awk '$2 == "=>" && $3 ~ /^\// {print $1, $3}' <<< "${dependencies}")
for package in "${packages[@]}"; do
    install -m 0644 "/usr/share/doc/${package}/copyright" "${output}/licenses/${package}"
done
cp -Lr /usr/share/common-licenses "${output}/licenses/"
patchelf --force-rpath --set-rpath '$ORIGIN/lib' "${output}/secret-tool"
