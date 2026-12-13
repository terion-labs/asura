#!/usr/bin/env python3
"""Unit tests for scripts/check-glossary.py."""

from __future__ import annotations

import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

MODULE_PATH = Path(__file__).resolve().parent / "check-glossary.py"
SPEC = importlib.util.spec_from_file_location("check_glossary", MODULE_PATH)
assert SPEC and SPEC.loader
check_glossary = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(check_glossary)


def write_resx(path: Path, entries: list[tuple[str, str]]) -> None:
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<root>"]
    for key, value in entries:
        lines.append(f'  <data name="{key}" xml:space="preserve"><value>{value}</value></data>')
    lines.append("</root>")
    path.write_text("\n".join(lines), encoding="utf-8")


class GlossaryCheckTests(unittest.TestCase):
    def test_detects_inflected_rejected_variants_and_accepts_settled_stems(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            vocab = root / "vocab"
            vocab.mkdir()
            glossary = vocab / "glossary.csv"
            glossary.write_text(
                "term,note,ru,uk\n"
                'workspace,"A window\'s set of tabs and panels",рабочее пространство,робочий простір\n'
                "Git,do not translate,Git,Git\n",
                encoding="utf-8",
            )
            checks = root / "checks.json"
            checks.write_text(
                json.dumps(
                    {
                        "doNotTranslate": {"stems": {"Git": "Git"}, "allowlist": {}, "rejected": {}},
                        "rules": [
                            {
                                "term": "workspace",
                                "en_pattern": r"\bworkspaces?\b",
                                "languages": {
                                    "ru": [r"рабоч\w*\s+област\w*"],
                                    "uk": [r"робоч\w*\s+област\w*"],
                                },
                            }
                        ],
                    }
                ),
                encoding="utf-8",
            )

            write_resx(
                vocab / "Common.resx",
                [
                    ("OkCase", "Open this workspace and Git repo."),
                    ("BadCase", "Settings for workspaces."),
                    ("MissingDnt", "Check Git status."),
                ],
            )
            write_resx(
                vocab / "Common.ru.resx",
                [
                    ("OkCase", "Откройте это рабочее пространство и репозиторий Git."),
                    ("BadCase", "Настройки для рабочих областей."),
                    ("MissingDnt", "Проверьте состояние Гит."),
                ],
            )
            write_resx(
                vocab / "Common.uk.resx",
                [
                    ("OkCase", "Відкрийте цей робочий простір і репозиторій Git."),
                    ("BadCase", "Налаштування робочої області."),
                    ("MissingDnt", "Перевірте стан Git."),
                ],
            )

            errors = check_glossary.check_vocabulary(
                vocab_dir=vocab,
                glossary_path=glossary,
                checks_path=checks,
                shipped_languages=["ru", "uk"],
            )

            self.assertEqual(len(errors), 3)
            self.assertTrue(any("Common.ru.resx: BadCase" in e and "рабочих областей" in e for e in errors))
            self.assertTrue(any("Common.uk.resx: BadCase" in e and "робочої області" in e for e in errors))
            self.assertTrue(any("Common.ru.resx: MissingDnt" in e and "'Git'" in e for e in errors))

    def test_validates_missing_language_columns_and_do_not_translate(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            glossary = Path(tmp) / "glossary.csv"
            glossary.write_text(
                "term,note,ru\n"
                "Git,do not translate,Гит\n",
                encoding="utf-8",
            )
            errors = check_glossary.validate_glossary(glossary, shipped_languages=["ru", "uk"])
            self.assertEqual(len(errors), 2)
            self.assertTrue(any("missing language columns: uk" in e for e in errors))
            self.assertTrue(any("do not translate" in e for e in errors))

    def test_enforces_majority_term_usage_against_pack(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            vocab = root / "vocab"
            vocab.mkdir()
            glossary = vocab / "glossary.csv"
            glossary.write_text(
                "term,note,de\n"
                "shortcut,A keyboard combination bound to an action,Tastenkürzel\n",
                encoding="utf-8",
            )
            checks = root / "checks.json"
            checks.write_text(
                json.dumps(
                    {
                        "doNotTranslate": {"stems": {}, "allowlist": {}, "rejected": {}},
                        "rules": [],
                        "majorityCheck": {
                            "minMessages": 5,
                            "minRatio": 0.55,
                            "termPatterns": {},
                            "stemOverrides": {},
                        },
                    }
                ),
                encoding="utf-8",
            )

            write_resx(
                vocab / "Common.resx",
                [(f"K{i}", f"Edit shortcut {i}") for i in range(6)],
            )
            write_resx(
                vocab / "Common.de.resx",
                [(f"K{i}", f"Kurzbefehl {i} bearbeiten") for i in range(5)]
                + [("K5", "Tastenkürzel 5 bearbeiten")],
            )

            errors = check_glossary.check_vocabulary(
                vocab_dir=vocab,
                glossary_path=glossary,
                checks_path=checks,
                shipped_languages=["de"],
            )
            self.assertEqual(len(errors), 1)
            self.assertIn("glossary.csv: 'shortcut' (de='Tastenkürzel')", errors[0])
            self.assertIn("1/6", errors[0])

            # Updating glossary.csv to the pack's majority makes the check pass.
            glossary.write_text(
                "term,note,de\n"
                "shortcut,A keyboard combination bound to an action,Kurzbefehl\n",
                encoding="utf-8",
            )
            errors_after = check_glossary.check_vocabulary(
                vocab_dir=vocab,
                glossary_path=glossary,
                checks_path=checks,
                shipped_languages=["de"],
            )
            self.assertEqual(errors_after, [])

    def test_rejects_ascii_apostrophe_inside_ukrainian_words(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            vocab = root / "vocab"
            vocab.mkdir()
            glossary = vocab / "glossary.csv"
            glossary.write_text(
                "term,note,uk\n"
                "Git,do not translate,Git\n",
                encoding="utf-8",
            )
            checks = root / "checks.json"
            checks.write_text(
                json.dumps({"doNotTranslate": {"stems": {}, "allowlist": {}, "rejected": {}}, "rules": []}),
                encoding="utf-8",
            )
            write_resx(vocab / "Common.resx", [("Required", "Required"), ("Ok", "Required")])
            write_resx(
                vocab / "Common.uk.resx",
                [("Required", "Поле обов'язкове."), ("Ok", "Поле обов’язкове.")],
            )
            errors = check_glossary.check_vocabulary(
                vocab_dir=vocab,
                glossary_path=glossary,
                checks_path=checks,
                shipped_languages=["uk"],
            )
            self.assertEqual(len(errors), 1)
            self.assertIn("ASCII apostrophe inside Ukrainian word", errors[0])


if __name__ == "__main__":
    unittest.main()
