#!/usr/bin/env python3
"""Check that every language pack is complete and was made from the current English text.

src/Asura.Core/Vocabulary/translations.lock records, for every message, a hash
of the English text its translations were made from. The check fails when a
shipped language has no translation for a message, and when the English text
of a message no longer matches the lock: its translations may now say
something else. Update the translations, then run this script with --accept.

--languages prints the shipped languages. --shipped-in <path> checks that a
published build carries every one of them, for the packaging scripts.
"""

from __future__ import annotations

import hashlib
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
VOCAB_DIR = ROOT / "src" / "Asura.Core" / "Vocabulary"
LOCK_NAME = "translations.lock"
LOCALE_RESOLUTION_PATH = ROOT / "src" / "Asura.Application" / "Localization" / "LocaleResolution.cs"
ACCEPT_COMMAND = "python3 scripts/check-translations.py --accept"


def read_shipped_languages(path: Path = LOCALE_RESOLUTION_PATH) -> list[str]:
    """The translated languages a production build ships, from LocaleResolution.cs."""
    source = path.read_text(encoding="utf-8")
    match = re.search(r"ProductionLanguages\s*=\s*\[(?P<body>.*?)\];", source, re.DOTALL)
    if not match:
        raise ValueError(f"{path}: ProductionLanguages was not found")
    return re.findall(r'"([A-Za-z-]+)"', match.group("body"))


def read_entries(path: Path) -> dict[str, str]:
    root = ET.parse(path).getroot()
    return {data.attrib["name"]: data.findtext("value") or "" for data in root.findall("data")}


def english_hash(text: str) -> str:
    return hashlib.sha256(text.encode("utf-8")).hexdigest()[:12]


def read_english(vocab_dir: Path) -> dict[str, dict[str, str]]:
    """Area name to its English messages. An English file has no language in its name."""
    return {
        path.stem: read_entries(path)
        for path in sorted(vocab_dir.glob("*.resx"))
        if "." not in path.stem
    }


def current_lock(english: dict[str, dict[str, str]]) -> dict[str, str]:
    return {
        f"{area}.{key}": english_hash(text)
        for area, entries in english.items()
        for key, text in entries.items()
    }


def read_lock(path: Path) -> dict[str, str]:
    if not path.exists():
        return {}
    lock: dict[str, str] = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        if line and not line.startswith("#"):
            name, _, digest = line.partition(" ")
            lock[name] = digest
    return lock


def write_lock(path: Path, lock: dict[str, str]) -> None:
    lines = [
        "# The English text each message's translations were made from, as a hash.",
        f"# Written by: {ACCEPT_COMMAND}",
    ]
    lines.extend(f"{name} {digest}" for name, digest in sorted(lock.items()))
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def check(vocab_dir: Path, languages: list[str]) -> list[str]:
    english = read_english(vocab_dir)
    errors: list[str] = []

    for area, entries in english.items():
        for language in languages:
            pack = vocab_dir / f"{area}.{language}.resx"
            if not pack.exists():
                errors.append(f"{pack.name}: the file is missing; {language} has no translation of {area}.resx")
                continue
            translated = read_entries(pack)
            for key in entries:
                if not translated.get(key, "").strip():
                    errors.append(f"{pack.name}: {key}: no translation")

    expected = current_lock(english)
    recorded = read_lock(vocab_dir / LOCK_NAME)
    for name, digest in expected.items():
        if name not in recorded:
            errors.append(f"{LOCK_NAME}: {name}: a new message; translate it, then run {ACCEPT_COMMAND}")
        elif recorded[name] != digest:
            errors.append(
                f"{LOCK_NAME}: {name}: the English text changed; "
                f"update its translations, then run {ACCEPT_COMMAND}"
            )
    for name in recorded.keys() - expected.keys():
        errors.append(f"{LOCK_NAME}: {name}: the message no longer exists; run {ACCEPT_COMMAND}")
    return errors


PROBE_LENGTH = 24
RESOURCES_NAME = "Asura.Core.resources.dll"


def read_pack(vocab_dir: Path, language: str) -> list[str]:
    """Every message of one language, in a fixed order."""
    return [
        text
        for path in sorted(vocab_dir.glob(f"*.{language}.resx"))
        for _, text in sorted(read_entries(path).items())
    ]


def probes(vocab_dir: Path, languages: list[str]) -> dict[str, str]:
    """For each language, a message no other language and not English has, even as part of one.

    A build that carries the message carries that language's resources.
    """
    packs = {language: read_pack(vocab_dir, language) for language in languages}
    packs["en"] = [text for entries in read_english(vocab_dir).values() for text in entries.values()]
    chosen: dict[str, str] = {}
    for language in languages:
        others = "\n".join(text for other, pack in packs.items() if other != language for text in pack)
        chosen[language] = next(
            text
            for text in packs[language]
            if len(text) >= PROBE_LENGTH and "\n" not in text and "{" not in text and text not in others
        )
    return chosen


def missing_from_build(build: Path, vocab_dir: Path, languages: list[str]) -> list[str]:
    """The languages a published build does not carry.

    A directory is a publish with one resources folder per language; a file is
    the Native AOT executable, which has every language's resources inside it.
    Resources keep their strings as UTF-8, so a language's probe is in there.
    """
    missing = []
    executable = build.read_bytes() if build.is_file() else None
    for language, probe in probes(vocab_dir, languages).items():
        if executable is None:
            resources = build / language / RESOURCES_NAME
            carried = resources.is_file() and probe.encode("utf-8") in resources.read_bytes()
        else:
            carried = probe.encode("utf-8") in executable
        if not carried:
            missing.append(language)
    return missing


def main(arguments: list[str]) -> int:
    if arguments == ["--accept"]:
        lock = current_lock(read_english(VOCAB_DIR))
        write_lock(VOCAB_DIR / LOCK_NAME, lock)
        print(f"Recorded the English text of {len(lock)} messages in {LOCK_NAME}.")
        return 0
    if arguments == ["--languages"]:
        print("\n".join(read_shipped_languages()))
        return 0
    if len(arguments) == 2 and arguments[0] == "--shipped-in":
        languages = read_shipped_languages()
        missing = missing_from_build(Path(arguments[1]), VOCAB_DIR, languages)
        if missing:
            print(f"{arguments[1]} does not carry these languages: {', '.join(missing)}.", file=sys.stderr)
            return 1
        print(f"{arguments[1]} carries all {len(languages)} languages.")
        return 0
    if arguments:
        print(f"Usage: {Path(__file__).name} [--accept | --languages | --shipped-in <publish directory or executable>]", file=sys.stderr)
        return 2

    languages = read_shipped_languages()
    errors = check(VOCAB_DIR, languages)
    if errors:
        for error in sorted(errors):
            print(error, file=sys.stderr)
        print(f"Translation check failed with {len(errors)} error(s).", file=sys.stderr)
        return 1
    print(f"Translations passed: {len(languages)} languages are complete and match the English text.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
