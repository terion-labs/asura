#!/usr/bin/env python3
"""Report where a language's text does not fit, from Design QA layout audits.

Reads <directory>/<language>/layout.json for English and for every other
language in the directory. A place without room that English also has is by
design; one that only the language has is a finding, unless
tools/Asura.DesignQa/locale-layout-allowlist.txt accepts it.

Captures drawn at an enlarged text size are left out. They hold English to
its layout at 200% and 250%; a language's longer words at those sizes run out
of room in ways only a layout that reflows for text size can fix, and every
view in them is also compared at the ordinary size.
"""

from __future__ import annotations

import json
import re
import sys
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ALLOWLIST_PATH = ROOT / "tools" / "Asura.DesignQa" / "locale-layout-allowlist.txt"
ENGLISH = "en"
LAYOUT_FILE = "layout.json"

LARGE_TEXT = re.compile(r"-scale-\d+")
"""In a capture's name, an enlarged text size: settings-appearance-scale-250."""

Place = tuple[str, str, str]
"""A capture, a kind of finding, and the element's path from the capture's root."""


@dataclass
class Finding:
    """One element without room, with every language and capture it shows in."""

    languages: set[str] = field(default_factory=set)
    captures: set[str] = field(default_factory=set)
    texts: set[str] = field(default_factory=set)
    by: float = 0.0
    clips: set[str] = field(default_factory=set)


def read_layout(path: Path) -> dict[Place, dict[str, object]]:
    return {
        (entry["capture"], entry["kind"], entry["path"]): entry
        for entry in json.loads(path.read_text(encoding="utf-8"))
    }


def read_allowlist(path: Path) -> set[tuple[str, str, str]]:
    """Accepted findings: `view kind text-or-path-end`, tab-separated, `#` for a reason."""
    accepted: set[tuple[str, str, str]] = set()
    if not path.exists():
        return accepted
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.strip() and not line.startswith("#"):
            view, kind, subject = line.split("\t")
            accepted.add((view, kind, subject))
    return accepted


def path_end(path: str) -> str:
    """The last three steps of a path, which name the element within its view."""
    return "/".join(path.split("/")[-3:])


def new_places(
    english: dict[Place, dict[str, object]],
    language: dict[Place, dict[str, object]],
) -> list[dict[str, object]]:
    return [
        entry
        for place, entry in language.items()
        if place not in english and not LARGE_TEXT.search(place[0])
    ]


def compare(directory: Path, accepted: set[tuple[str, str, str]]) -> dict[tuple[str, str, str], Finding]:
    """Findings by (view, kind, path end)."""
    english = read_layout(directory / ENGLISH / LAYOUT_FILE)
    findings: dict[tuple[str, str, str], Finding] = defaultdict(Finding)
    for layout in sorted(directory.glob(f"*/{LAYOUT_FILE}")):
        language = layout.parent.name
        if language == ENGLISH:
            continue
        for entry in new_places(english, read_layout(layout)):
            subject = path_end(str(entry["path"]))
            key = (str(entry["view"]), str(entry["kind"]), subject)
            if key in accepted:
                continue
            finding = findings[key]
            finding.languages.add(language)
            finding.captures.add(str(entry["capture"]))
            finding.by = max(finding.by, float(entry.get("by") or 0))
            if entry.get("clip"):
                finding.clips.add(str(entry["clip"]))
            if entry.get("text"):
                finding.texts.add(f"{language}: {entry['text']}")
    return findings


def describe(findings: dict[tuple[str, str, str], Finding]) -> list[str]:
    lines: list[str] = []
    for (view, kind, subject), finding in sorted(findings.items()):
        lines.append(f"{view}\t{kind}\t{subject}")
        lines.append(f"    languages: {', '.join(sorted(finding.languages))}")
        lines.append(f"    captures:  {', '.join(sorted(finding.captures))}")
        if finding.by:
            lines.append(f"    by:        up to {finding.by:g} px")
        if finding.clips:
            lines.append(f"    cut by:    {', '.join(sorted(finding.clips))}")
        for text in sorted(finding.texts)[:4]:
            lines.append(f"    {text}")
    return lines


def main(arguments: list[str]) -> int:
    if len(arguments) != 1:
        print(f"Usage: {Path(__file__).name} <capture-directory>", file=sys.stderr)
        return 2
    directory = Path(arguments[0])
    findings = compare(directory, read_allowlist(ALLOWLIST_PATH))
    languages = sorted(path.parent.name for path in directory.glob(f"*/{LAYOUT_FILE}") if path.parent.name != ENGLISH)
    if findings:
        print("\n".join(describe(findings)), file=sys.stderr)
        print(
            f"{len(findings)} place(s) where text fits in English but not in another language. "
            f"Give the text room, or accept the place in {ALLOWLIST_PATH.relative_to(ROOT)} with a reason.",
            file=sys.stderr,
        )
        return 1
    print(f"Locale layout passed: {len(languages)} languages fit wherever English does.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
