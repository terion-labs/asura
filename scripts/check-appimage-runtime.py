"""Check the ELF version requirements in the extracted AppImage and its launcher."""

import os
import re
import subprocess
import sys
from pathlib import Path

floor = (2, 35)
image, root = map(Path, sys.argv[1:])
for path in (image, *root.rglob("*")):
    if path.is_symlink() or not path.is_file():
        continue
    with path.open("rb") as stream:
        if stream.read(4) != b"\x7fELF":
            continue
    versions = subprocess.check_output(
        ["readelf", "--wide", "--version-info", path], env={**os.environ, "LC_ALL": "C"}, text=True
    )
    for version in re.findall(r"Name: GLIBC_(\d+(?:\.\d+)+)", versions):
        if tuple(map(int, version.split("."))) > floor:
            sys.exit(f"{path.name} requires glibc {version}, above the supported {'.'.join(map(str, floor))} floor.")
