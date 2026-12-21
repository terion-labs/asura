"""Regression fixtures for the repository test gate."""

import argparse
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import run_test_projects as runner


class ProjectRunnerTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        self.project = root / "Sample.csproj"
        self.project.touch()
        self.report = root / "Sample" / "Sample.trx"
        self.report.parent.mkdir()

    def write_result(self, outcome):
        self.report.write_text(
            '<TestRun xmlns="urn:test"><Results>'
            f'<UnitTestResult testName="one" outcome="{outcome}"/>'
            '</Results></TestRun>', encoding="utf-8")

    def test_nested_skia_trait_creates_two_runs_but_build_output_does_not(self):
        for name in ["bin", "obj", "nested"]:
            folder = self.project.parent / name
            folder.mkdir()
            (folder / "Example.cs").write_text("[Trait(SkiaHeadless.Trait, SkiaHeadless.Skia)]", encoding="utf-8")
            self.assertEqual(len(runner.processes(self.project)), 2 if name == "nested" else 1)

    def test_missing_project_and_missing_evidence_are_failures(self):
        with self.assertRaises(FileNotFoundError):
            runner.processes(self.project.with_name("Missing.csproj"))
        self.write_result("Passed")
        args = argparse.Namespace(dotnet="dotnet", results=self.project.parent, no_restore=True,
                                  no_build=True, desktop_abi=False)
        with patch.object(runner.subprocess, "run"), self.assertRaises(FileNotFoundError):
            runner.run(self.project, args)

    def test_empty_filter_and_missing_required_case_fail_even_for_successful_processes(self):
        self.report.write_text("<TestRun><Results/></TestRun>", encoding="utf-8")
        with self.assertRaises(ValueError):
            runner.check_results(self.report, allow_platform_skip=True)
        self.write_result("Passed")
        runner.check_results(self.report, required=["one"])
        with self.assertRaises(ValueError):
            runner.check_results(self.report, required=["two"])

    def test_all_skips_need_an_explicit_platform_exception(self):
        self.write_result("NotExecuted")
        with self.assertRaises(ValueError):
            runner.check_results(self.report)
        runner.check_results(self.report, allow_platform_skip=True)
