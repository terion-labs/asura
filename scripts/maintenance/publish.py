"""Validate a proposed Git index in an untouched checkout. Never execute the patch."""
import json
import re
import subprocess

from plan import CENTRAL, SITE, TOOLS, version


def git(*args):
    return subprocess.check_output(["git", *args]).decode()


def check_change(path, before, after):
    if path == str(CENTRAL):
        pins = re.compile(r'PackageVersion Include="([^"]+)" Version="([^"]+)"')
        old = dict(pins.findall(before))
        new = dict(pins.findall(after))
        if pins.sub("", before) != pins.sub("", after) or old.keys() != new.keys() or len(new) != len(pins.findall(after)):
            raise ValueError("Unexpected central package edit")
        allowed = TOOLS
    elif path == str(SITE):
        a, b = json.loads(before), json.loads(after)
        old, new = {}, {}
        for section in ("dependencies", "devDependencies"):
            x, y = a.pop(section), b.pop(section)
            if x.keys() != y.keys() or not all(v.startswith("^") for v in y.values()):
                raise ValueError("Unexpected website dependency edit")
            old.update({k: v[1:] for k, v in x.items()})
            new.update({k: v[1:] for k, v in y.items()})
        if a != b:
            raise ValueError("Unexpected website metadata edit")
        allowed = old.keys()
    elif path == "website/pnpm-lock.yaml" or re.fullmatch(
        r"(src|tests|tools|scripts/acceptance)/[^/]+/packages(\.[\w-]+)*\.lock\.json", path
    ):
        return []
    else:
        raise ValueError(f"Unexpected file {path}")
    changes = []
    for name in old:
        if old[name] == new[name]:
            continue
        start, end = version(old[name]), version(new[name])
        if name not in allowed or not start or not end or start >= end or start[0] != end[0]:
            raise ValueError(f"Unexpected upgrade for {name}")
        changes.append(f"- `{name}` {old[name]} → {new[name]}")
    return changes


def main():
    changes = []
    # Reject additions, renames, deletions, executable and symlink changes.
    diff = git("diff", "--cached", "--raw", "--no-renames", "-z").split("\0")
    for meta, path in zip(diff[::2], diff[1::2]):
        if not meta.startswith(":100644 100644 ") or not meta.endswith(" M"):
            raise ValueError(f"Unexpected Git edit {path}")
        changes.extend(check_change(path, git("show", "HEAD:" + path), git("show", ":" + path)))
    if not changes:
        raise ValueError("No direct updates")
    print("## Weekly maintenance\n", *changes, sep="\n")


if __name__ == "__main__":
    main()
