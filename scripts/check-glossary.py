#!/usr/bin/env python3
"""Validate src/Asura.Core/Vocabulary/glossary.csv and check translations against glossary rules."""

from __future__ import annotations

import csv
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
VOCAB_DIR = ROOT / "src" / "Asura.Core" / "Vocabulary"
GLOSSARY_PATH = VOCAB_DIR / "glossary.csv"
CHECKS_PATH = Path(__file__).resolve().parent / "glossary-checks.json"
LOCALE_RESOLUTION_PATH = ROOT / "src" / "Asura.Application" / "Localization" / "LocaleResolution.cs"

PLACEHOLDER_RE = re.compile(r"\{[^{}]+\}")
ICU_HEADER_RE = re.compile(r"\{([a-zA-Z0-9_]+)\s*,\s*(?:plural|select)\s*,")


def strip_placeholders(text: str) -> str:
    """Remove ICU placeholder tokens/wrappers while keeping literal text inside branches."""
    result: list[str] = []
    i = 0
    n = len(text)
    branch_depth = 0
    while i < n:
        ch = text[i]
        if ch == "{":
            # Look ahead to see if it's {name} or {name, number} vs {name, plural/select, ...}
            close = text.find("}", i + 1)
            open_next = text.find("{", i + 1)
            if close != -1 and (open_next == -1 or close < open_next):
                inner = text[i + 1 : close]
                if "," not in inner or inner.split(",", 1)[1].strip() == "number":
                    result.append(" ")
                    i = close + 1
                    continue
            # Check for {name, plural/select, ...}
            m = ICU_HEADER_RE.match(text, i)
            if m:
                i = m.end()
                branch_depth += 1
                result.append(" ")
                continue
        if ch == "}" and branch_depth > 0:
            branch_depth -= 1
            result.append(" ")
            i += 1
            continue
        # Inside plural/select header between branches, strip `key {`
        if branch_depth > 0:
            m_branch = re.match(r"\s*(?:=-?\d+|[A-Za-z0-9_-]+)\s*\{", text[i:])
            if m_branch and (i == 0 or text[i - 1] in "{}, "):
                i += m_branch.end()
                branch_depth += 1
                result.append(" ")
                continue
        result.append(ch)
        i += 1
    return "".join(result)


def read_shipped_languages(locale_resolution_path: Path = LOCALE_RESOLUTION_PATH) -> list[str]:
    source = locale_resolution_path.read_text(encoding="utf-8")
    match = re.search(
        r"ProductionLanguages\s*=\s*\[(?P<body>.*?)\];",
        source,
        re.DOTALL,
    )
    if not match:
        raise ValueError(f"Could not find ProductionLanguages in {locale_resolution_path}")
    items = re.findall(r'"([^"]+)"', match.group("body"))
    return sorted(lang for lang in items if lang != "en")


def load_glossary(glossary_path: Path = GLOSSARY_PATH) -> tuple[list[str], list[dict[str, str]]]:
    with glossary_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames is None or reader.fieldnames[:2] != ["term", "note"]:
            raise ValueError("glossary.csv must start with columns: term,note,...")
        langs = reader.fieldnames[2:]
        rows = list(reader)
    return langs, rows


def validate_glossary(
    glossary_path: Path = GLOSSARY_PATH,
    shipped_languages: list[str] | None = None,
) -> list[str]:
    errors: list[str] = []
    langs, rows = load_glossary(glossary_path)
    if shipped_languages is not None and sorted(langs) != sorted(shipped_languages):
        missing = sorted(set(shipped_languages) - set(langs))
        extra = sorted(set(langs) - set(shipped_languages))
        if missing:
            errors.append(f"glossary.csv missing language columns: {', '.join(missing)}")
        if extra:
            errors.append(f"glossary.csv has unknown language columns: {', '.join(extra)}")

    seen_terms: set[str] = set()
    for index, row in enumerate(rows, start=2):
        term = (row.get("term") or "").strip()
        note = (row.get("note") or "").strip()
        if not term:
            errors.append(f"glossary.csv:{index}: empty term")
            continue
        if term.lower() in seen_terms:
            errors.append(f"glossary.csv:{index}: duplicate term '{term}'")
        seen_terms.add(term.lower())
        if not note:
            errors.append(f"glossary.csv:{index}: '{term}' has an empty note")
        for lang in langs:
            val = (row.get(lang) or "").strip()
            if not val:
                errors.append(f"glossary.csv:{index}: '{term}' is missing '{lang}'")
            elif note == "do not translate" and val != term:
                errors.append(
                    f"glossary.csv:{index}: '{term}' is marked 'do not translate' "
                    f"but '{lang}' has '{val}'"
                )
    return errors


def read_resx_entries(path: Path) -> dict[str, str]:
    root = ET.parse(path).getroot()
    return {
        data.attrib["name"]: (data.findtext("value") or "")
        for data in root.findall("data")
        if "name" in data.attrib
    }


def check_vocabulary(
    vocab_dir: Path = VOCAB_DIR,
    glossary_path: Path = GLOSSARY_PATH,
    checks_path: Path = CHECKS_PATH,
    shipped_languages: list[str] | None = None,
) -> list[str]:
    errors = validate_glossary(glossary_path, shipped_languages)
    if errors:
        return errors

    langs, rows = load_glossary(glossary_path)
    checks = json.loads(checks_path.read_text(encoding="utf-8"))
    allowlist = set(checks.get("allowlist", []))
    dnt_cfg = checks.get("doNotTranslate", {})
    dnt_stems: dict[str, str] = dnt_cfg.get("stems", {})
    dnt_optional: set[str] = set(dnt_cfg.get("optionalPresence", []))
    dnt_allowlist: dict[str, set[str]] = {
        lang: set(items) for lang, items in dnt_cfg.get("allowlist", {}).items()
    }
    dnt_rejected: dict[str, list[re.Pattern[str]]] = {
        lang: [re.compile(pat, re.IGNORECASE) for pat in pats]
        for lang, pats in dnt_cfg.get("rejected", {}).items()
    }

    neutral_files = sorted(
        p for p in vocab_dir.glob("*.resx") if "." not in p.stem
    )
    en_by_area = {p.stem: read_resx_entries(p) for p in neutral_files}

    dnt_terms = [row["term"] for row in rows if row["note"].strip() == "do not translate"]
    known_terms = {row["term"] for row in rows}

    compiled_rules = []
    for rule in checks.get("rules", []):
        if rule["term"] not in known_terms:
            errors.append(f"{checks_path.name}: rule references unknown glossary term '{rule['term']}'")
            continue
        en_pat = re.compile(rule["en_pattern"], re.IGNORECASE)
        en_exc = re.compile(rule["en_exclude"], re.IGNORECASE) if rule.get("en_exclude") else None
        lang_pats = {
            lang: [re.compile(p, re.IGNORECASE) for p in pats]
            for lang, pats in rule.get("languages", {}).items()
        }
        compiled_rules.append((rule["term"], en_pat, en_exc, lang_pats))

    for area, en_map in en_by_area.items():
        for lang in langs:
            res_path = vocab_dir / f"{area}.{lang}.resx"
            if not res_path.exists():
                errors.append(f"Missing translation file: {res_path.name}")
                continue
            tr_map = read_resx_entries(res_path)

            for key, en_val in en_map.items():
                entry_id = f"{area}:{key}"
                if entry_id in allowlist or f"{entry_id}:{lang}" in allowlist:
                    continue
                tr_val = tr_map.get(key)
                if tr_val is None:
                    continue

                en_plain = strip_placeholders(en_val)
                tr_plain = strip_placeholders(tr_val)

                for term in dnt_terms:
                    if not re.search(rf"\b{re.escape(term)}\b", en_plain):
                        continue
                    stem = dnt_stems.get(term, term)
                    if (
                        term not in dnt_optional
                        and stem not in tr_plain
                        and entry_id not in dnt_allowlist.get(lang, set())
                    ):
                        errors.append(
                            f"{res_path.name}: {key}: missing do-not-translate term '{term}' "
                            f"(expected '{stem}')"
                        )
                    for rej_pat in dnt_rejected.get(lang, []):
                        match = rej_pat.search(tr_plain)
                        if match:
                            errors.append(
                                f"{res_path.name}: {key}: transliterated/translated term "
                                f"'{match.group(0)}' for '{term}'"
                            )

                for term, en_pat, en_exc, lang_pats in compiled_rules:
                    pats = lang_pats.get(lang)
                    if not pats or not en_pat.search(en_plain):
                        continue
                    if en_exc and en_exc.search(en_plain):
                        continue
                    for rej_pat in pats:
                        match = rej_pat.search(tr_plain)
                        if match:
                            errors.append(
                                f"{res_path.name}: {key}: rejected variant '{match.group(0)}' "
                                f"for glossary term '{term}'"
                            )

    return errors


def main() -> int:
    shipped = read_shipped_languages()
    errors = check_vocabulary(shipped_languages=shipped)
    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        print(f"Glossary check failed with {len(errors)} error(s).", file=sys.stderr)
        return 1
    langs, rows = load_glossary()
    print(f"Glossary passed: {len(rows)} terms across {len(langs)} languages.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
