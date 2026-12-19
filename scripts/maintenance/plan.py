"""Plan the weekly batch from public registries, without executing package code."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

# Positive list. New runtime packages, licensing exceptions and coordinated
# framework updates must never become eligible simply by changing their names.
TOOLS = {
    "coverlet.collector", "Meziantou.Analyzer", "Microsoft.CodeAnalysis.BannedApiAnalyzers",
    "Microsoft.NET.Test.Sdk", "Microsoft.VisualStudio.Threading.Analyzers", "Testcontainers",
    "xunit", "xunit.analyzers", "xunit.runner.utility", "xunit.runner.visualstudio",
}
CENTRAL = Path("Directory.Packages.props")
SITE = Path("website/package.json")


def version(value):
    if re.fullmatch(r"\d+\.\d+\.\d+(?:\.\d+)?", value):
        return tuple(map(int, value.split("."))) + (0,) * (3 - value.count("."))
    return None


def fetch(url):
    return json.loads(subprocess.check_output([
        "curl", "-fsS", "--compressed", "--retry", "3", "--max-time", "45", url,
    ]))


def choose(current, versions, published, now, automatic):
    base = version(current)
    if not base:
        raise ValueError(f"Unsupported pin {current}")
    newer = sorted((v for v in versions if version(v) and version(v) > base), key=version, reverse=True)
    if not newer:
        return None, None
    if not automatic:
        return None, f"{newer[0]} requires coordinated or license review"
    for candidate in newer:
        target = version(candidate)
        if target[0] != base[0] or (target[1] != base[1] and (not base[0] or now.day > 7)):
            continue
        stamp = published(candidate)
        if stamp and datetime.fromisoformat(stamp.replace("Z", "+00:00")) <= now - timedelta(days=7):
            return candidate, None if candidate == newer[0] else f"{newer[0]} outside this batch"
    return None, f"{newer[0]} outside the age or version policy"


def scan(package, now):
    ecosystem, name, current = package
    if ecosystem == "NuGet":
        key = name.lower()
        versions = fetch(f"https://api.nuget.org/v3-flatcontainer/{key}/index.json")["versions"]

        def published(v):
            entry = fetch(f"https://api.nuget.org/v3/registration5-gz-semver2/{key}/{v}.json")
            return entry["published"] if entry["listed"] else None
    else:
        times = fetch("https://registry.npmjs.org/" + name.replace("/", "%2f"))["time"]
        versions = times.keys()
        published = times.get
    target, held = choose(current, versions, published, now, ecosystem == "npm" or name in TOOLS)
    return ecosystem, name, current, target, held


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    now = datetime.now(timezone.utc)
    central = CENTRAL.read_text()
    site = json.loads(SITE.read_text())
    packages = [("NuGet", p.attrib["Include"], p.attrib["Version"])
                for p in ET.fromstring(central).iter("PackageVersion")]
    for section in ("dependencies", "devDependencies"):
        for name, pin in site[section].items():
            if not pin.startswith("^"):
                raise ValueError(f"Review the website range for {name}")
            packages.append(("npm", name, pin[1:]))
    changes, deferred = [], []
    with ThreadPoolExecutor(max_workers=6) as pool:
        for kind, name, old, target, reason in pool.map(lambda p: scan(p, now), packages):
            if reason:
                deferred.append(f"- {kind} `{name}` ({old}) — {reason}")
            if not target:
                continue
            changes.append(f"- {kind} `{name}` {old} → {target}")
            if kind == "NuGet":
                pin = f'PackageVersion Include="{name}" Version="{old}"'
                if central.count(pin) != 1:
                    raise ValueError(f"Expected one central pin for {name}")
                central = central.replace(pin, f'PackageVersion Include="{name}" Version="{target}"')
            else:
                section = "dependencies" if name in site["dependencies"] else "devDependencies"
                site[section][name] = "^" + target
    print(f"## Weekly dependency review · {now.date()} UTC\n")
    print(f"Checked {len(packages)} direct dependencies. Review the diff, licenses and required checks before merging manually.\n")
    print("### Proposed\n", *(changes or ["No eligible updates."]), sep="\n")
    print("\n### Deferred\n", *(deferred or ["None."]), sep="\n")
    if args.apply and changes:
        CENTRAL.write_text(central)
        SITE.write_text(json.dumps(site, indent=2, ensure_ascii=False) + "\n")


if __name__ == "__main__":
    main()
