#!/usr/bin/env python3
"""Unit tests for scripts/check-design-qa-locales.py."""

from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path

MODULE_PATH = Path(__file__).resolve().parent / "check-design-qa-locales.py"
SPEC = importlib.util.spec_from_file_location("check_design_qa_locales", MODULE_PATH)
assert SPEC and SPEC.loader
locales = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = locales
SPEC.loader.exec_module(locales)

TITLE = "Window/SettingsView[0]/Grid[0]/TextBlock[0]"
FILE_NAME = "Window/FilesView[0]/Grid[0]/TextBlock[3]"


def place(capture: str, kind: str, view: str, path: str, text: str | None = None) -> dict[str, str | None]:
    return {"capture": capture, "kind": kind, "view": view, "path": path, "text": text}


class LocaleLayoutTests(unittest.TestCase):
    def setUp(self) -> None:
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)

    def write(self, language: str, places: list[dict[str, str | None]]) -> None:
        folder = self.root / language
        folder.mkdir()
        (folder / locales.LAYOUT_FILE).write_text(json.dumps(places), encoding="utf-8")

    def test_a_place_english_also_has_is_not_a_finding(self) -> None:
        trimmed_name = place("files", "trimmed", "FilesView", FILE_NAME, "a-very-long-file-name.txt")
        self.write("en", [trimmed_name])
        self.write("de", [trimmed_name])
        self.assertEqual(locales.compare(self.root, set()), {})

    def test_a_place_only_the_language_has_is_reported_once_for_all_its_captures(self) -> None:
        self.write("en", [])
        self.write(
            "de",
            [
                place("settings-appearance", "trimmed", "SettingsView", TITLE, "Erscheinungsbild"),
                place("settings-about", "trimmed", "SettingsView", TITLE, "Erscheinungsbild"),
            ],
        )
        self.write("fi", [place("settings-about", "trimmed", "SettingsView", TITLE, "Ulkoasu ja teema")])

        findings = locales.compare(self.root, set())

        key = ("SettingsView", "trimmed", "SettingsView[0]/Grid[0]/TextBlock[0]")
        self.assertEqual(list(findings), [key])
        self.assertEqual(findings[key].languages, {"de", "fi"})
        self.assertEqual(findings[key].captures, {"settings-appearance", "settings-about"})
        self.assertIn("de: Erscheinungsbild", findings[key].texts)

    def test_a_capture_at_an_enlarged_text_size_is_compared_like_the_rest(self) -> None:
        self.write("en", [place("settings-terminal-scale-200", "trimmed", "SettingsView", TITLE, "Appearance")])
        self.write(
            "de",
            [
                place("settings-appearance-scale-250", "broken", "SettingsView", TITLE, "Erscheinungsbild"),
                place("settings-terminal-scale-200", "trimmed", "SettingsView", TITLE, "Erscheinungsbild"),
            ],
        )

        findings = locales.compare(self.root, set())

        key = ("SettingsView", "broken", "SettingsView[0]/Grid[0]/TextBlock[0]")
        self.assertEqual(list(findings), [key])
        self.assertEqual(findings[key].captures, {"settings-appearance-scale-250"})

    def test_an_accepted_place_is_not_reported(self) -> None:
        self.write("en", [])
        self.write("de", [place("settings-about", "trimmed", "SettingsView", TITLE, "Erscheinungsbild")])
        accepted = {("SettingsView", "trimmed", "SettingsView[0]/Grid[0]/TextBlock[0]")}
        self.assertEqual(locales.compare(self.root, accepted), {})

    def test_the_allowlist_skips_reasons_and_blank_lines(self) -> None:
        allowlist = self.root / "allowlist.txt"
        allowlist.write_text(
            "# A path is shown from its end.\n\nFilesView\ttrimmed\tGrid[0]/TextBlock[3]\n",
            encoding="utf-8",
        )
        self.assertEqual(
            locales.read_allowlist(allowlist),
            {("FilesView", "trimmed", "Grid[0]/TextBlock[3]")},
        )


if __name__ == "__main__":
    unittest.main()
