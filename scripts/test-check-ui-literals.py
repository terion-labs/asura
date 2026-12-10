#!/usr/bin/env python3
"""Check the UI literal gate on small AXAML and C# samples."""

import contextlib
import importlib.util
import io
from pathlib import Path
import sys
import tempfile
import unittest

sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location("check_ui_literals", Path(__file__).with_name("check-ui-literals.py"))
gate = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = gate
spec.loader.exec_module(gate)

VIEW = (
    '<UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" '
    'xmlns:v="using:Asura.Core.Vocabulary">\n'
    '  <Button Content="{x:Static v:GitText.StashButton}" />\n'
    '  <Button Content="Stash Changes" />\n'
    '  <TextBlock Text="Git" />\n'
    '  <TextBlock Text=" · " />\n'
    '</UserControl>\n'
)
CODE = (
    "class Sample\n{\n"
    "    string Title => GitText.StashButton;\n"
    "    string Status => \"Couldn't stash the changes.\";\n"
    "    void Check(string name) => throw new ArgumentException(\"The name is required.\", nameof(name));\n"
    "    Exception Shown() => FailureReason.Readable(new InvalidOperationException(\"Enter a name.\"));\n"
    "    Exception Field() => InvalidField.Exception(nameof(Title), \"Choose a branch.\");\n"
    "}\n"
)


class LiteralGateTests(unittest.TestCase):
    def run_gate(self, root: Path, allowlist: str = "") -> tuple[int, str]:
        (root / "allow.txt").write_text(allowlist, encoding="utf-8")
        output = io.StringIO()
        with contextlib.redirect_stdout(output), contextlib.redirect_stderr(output):
            status = gate.main(["--root", str(root), "--allowlist", str(root / "allow.txt")])
        return status, output.getvalue()

    def sample(self, directory: str) -> Path:
        root = Path(directory)
        (root / "src" / "Asura.App").mkdir(parents=True)
        (root / "src" / "Asura.Files").mkdir(parents=True)
        (root / "src" / "Asura.App" / "View.axaml").write_text(VIEW, encoding="utf-8")
        (root / "src" / "Asura.App" / "Sample.cs").write_text(CODE, encoding="utf-8")
        (root / "src" / "Asura.Files" / "Provider.cs").write_text(CODE, encoding="utf-8")
        return root

    def test_literals_are_reported_and_references_names_and_developer_text_are_not(self):
        with tempfile.TemporaryDirectory() as directory:
            status, output = self.run_gate(self.sample(directory))
            self.assertEqual(1, status)
            reported = [line.split(": literal UI text ")[0] for line in output.splitlines() if ": literal UI text " in line]
            self.assertEqual(
                [
                    "src/Asura.App/Sample.cs:4",
                    "src/Asura.App/Sample.cs:6",
                    "src/Asura.App/Sample.cs:7",
                    "src/Asura.App/View.axaml:3",
                ],
                reported)
            self.assertIn("a failure shown to the person", output)

    def test_an_allowlist_entry_needs_a_reason_and_must_still_allow_something(self):
        with tempfile.TemporaryDirectory() as directory:
            root = self.sample(directory)
            allowed = (
                "src/Asura.App/View.axaml | Stash Changes | Sample.\n"
                "src/Asura.App/Sample.cs | * | Sample.\n")
            status, output = self.run_gate(root, allowed)
            self.assertEqual(0, status, output)
            status, output = self.run_gate(root, allowed + "src/Asura.App/Gone.cs | Old text | No longer there.\n")
            self.assertEqual(1, status)
            self.assertIn("allows nothing any more", output)
            with self.assertRaises(SystemExit):
                self.run_gate(root, "src/Asura.App/View.axaml | Stash Changes |\n")


if __name__ == "__main__":
    unittest.main()
