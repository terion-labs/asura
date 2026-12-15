#!/usr/bin/env python3
"""Unit tests for scripts/check-translations.py."""

from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

MODULE_PATH = Path(__file__).resolve().parent / "check-translations.py"
SPEC = importlib.util.spec_from_file_location("check_translations", MODULE_PATH)
assert SPEC and SPEC.loader
check_translations = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(check_translations)


def write_resx(path: Path, entries: list[tuple[str, str]]) -> None:
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<root>"]
    for key, value in entries:
        lines.append(f'  <data name="{key}" xml:space="preserve"><value>{value}</value></data>')
    lines.append("</root>")
    path.write_text("\n".join(lines), encoding="utf-8")


class TranslationCheckTests(unittest.TestCase):
    def setUp(self) -> None:
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.vocab = Path(self.directory.name)
        write_resx(self.vocab / "Common.resx", [("Save", "Save"), ("Cancel", "Cancel")])
        write_resx(self.vocab / "Common.de.resx", [("Save", "Sichern"), ("Cancel", "Abbrechen")])
        self.accept()

    def accept(self) -> None:
        english = check_translations.read_english(self.vocab)
        check_translations.write_lock(
            self.vocab / check_translations.LOCK_NAME,
            check_translations.current_lock(english),
        )

    def check(self, languages: list[str] | None = None) -> list[str]:
        return check_translations.check(self.vocab, languages or ["de"])

    def test_complete_packs_made_from_the_current_english_pass(self) -> None:
        self.assertEqual(self.check(), [])

    def test_reports_a_message_a_language_does_not_translate(self) -> None:
        write_resx(self.vocab / "Common.de.resx", [("Save", "Sichern"), ("Cancel", " ")])
        self.assertEqual(self.check(), ["Common.de.resx: Cancel: no translation"])

    def test_reports_a_language_without_a_file_for_an_area(self) -> None:
        errors = self.check(["de", "fr"])
        self.assertEqual(len(errors), 1)
        self.assertIn("Common.fr.resx: the file is missing", errors[0])

    def test_reports_english_text_that_changed_until_it_is_accepted(self) -> None:
        write_resx(self.vocab / "Common.resx", [("Save", "Save changes"), ("Cancel", "Cancel")])
        errors = self.check()
        self.assertEqual(len(errors), 1)
        self.assertIn("Common.Save: the English text changed", errors[0])

        self.accept()
        self.assertEqual(self.check(), [])

    def test_reports_new_and_removed_messages(self) -> None:
        write_resx(self.vocab / "Common.resx", [("Save", "Save"), ("Close", "Close")])
        write_resx(self.vocab / "Common.de.resx", [("Save", "Sichern"), ("Close", "Schließen")])
        errors = sorted(self.check())
        self.assertEqual(len(errors), 2)
        self.assertIn("Common.Cancel: the message no longer exists", errors[0])
        self.assertIn("Common.Close: a new message", errors[1])


class ShippedLanguageTests(unittest.TestCase):
    def setUp(self) -> None:
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.vocab = Path(self.directory.name) / "vocabulary"
        self.vocab.mkdir()
        write_resx(self.vocab / "Common.resx", [("Save", "Save"), ("Hint", "Changes are kept when you close.")])
        # Danish and Norwegian share a message, as near languages do; the probe is one they do not.
        write_resx(self.vocab / "Common.da.resx", [("Hint", "Ændringer gemmes, når du lukker."), ("Save", "Gem")])
        write_resx(self.vocab / "Common.nb.resx", [("Hint", "Endringer beholdes når du lukker."), ("Save", "Gem")])
        self.languages = ["da", "nb"]

    def publish(self, language: str, text: str) -> Path:
        build = Path(self.directory.name) / "publish"
        (build / language).mkdir(parents=True, exist_ok=True)
        (build / language / check_translations.RESOURCES_NAME).write_bytes(b"\x00resources\x00" + text.encode("utf-8"))
        return build

    def test_a_probe_is_a_message_only_that_language_has(self) -> None:
        self.assertEqual(
            check_translations.probes(self.vocab, self.languages),
            {"da": "Ændringer gemmes, når du lukker.", "nb": "Endringer beholdes når du lukker."},
        )

    def test_a_publish_directory_must_carry_every_language(self) -> None:
        build = self.publish("da", "Ændringer gemmes, når du lukker.")
        self.assertEqual(check_translations.missing_from_build(build, self.vocab, self.languages), ["nb"])
        self.publish("nb", "Endringer beholdes når du lukker.")
        self.assertEqual(check_translations.missing_from_build(build, self.vocab, self.languages), [])

    def test_resources_without_the_language_text_do_not_count(self) -> None:
        build = self.publish("da", "Ændringer gemmes, når du lukker.")
        self.publish("nb", "Changes are kept when you close.")
        self.assertEqual(check_translations.missing_from_build(build, self.vocab, self.languages), ["nb"])

    def test_one_executable_must_carry_every_language(self) -> None:
        executable = Path(self.directory.name) / "Asura"
        executable.write_bytes("code Ændringer gemmes, når du lukker. code".encode("utf-8"))
        self.assertEqual(check_translations.missing_from_build(executable, self.vocab, self.languages), ["nb"])


if __name__ == "__main__":
    unittest.main()
