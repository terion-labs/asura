"""Refresh the website lock with the exact versions chosen by plan.py."""
import json
import subprocess

from plan import SITE, version

SECTIONS = ("dependencies", "devDependencies")


def locked_versions():
    # Let pnpm parse its own lock, including scoped names and peer suffixes.
    project, = json.loads(subprocess.check_output(
        ["pnpm", "list", "--lockfile-only", "--depth=0", "--json"], cwd=SITE.parent))
    return {(section, name): package["version"]
            for section in SECTIONS for name, package in project.get(section, {}).items()}


def refresh(previous, planned):
    expected = locked_versions()
    targets = []
    for section in SECTIONS:
        for name, spec in planned[section].items():
            if previous[section][name] == spec:
                continue
            target = spec.removeprefix("^")
            if not spec.startswith("^") or not version(target):
                raise ValueError(f"Unexpected website range for {name}: {spec}")
            targets.append(f"{name}@{target}")
            expected[section, name] = target

    if not targets:
        raise ValueError("No planned website updates")
    # Installing from the caret ranges could select a deferred minor release.
    subprocess.run(["pnpm", "add", "--lockfile-only", "--ignore-scripts",
                    "--config.minimum-release-age=10080", *targets], cwd=SITE.parent, check=True)
    if json.loads(SITE.read_text()) != planned:
        raise ValueError("pnpm changed the planned website manifest")
    actual = locked_versions()
    if actual != expected:
        raise ValueError(f"Website lock differs from the plan. Expected {expected}, got {actual}")


if __name__ == "__main__":
    original = json.loads(subprocess.check_output(["git", "show", f"HEAD:{SITE}"]))
    refresh(original, json.loads(SITE.read_text()))
