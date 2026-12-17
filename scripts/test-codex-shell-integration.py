#!/usr/bin/env python3
"""Verify Asura's Codex arguments without launching a real provider."""

import subprocess
import tempfile
import unittest
from pathlib import Path


WRAPPER = Path(__file__).resolve().parents[1] / "src/Asura.Desktop/ShellIntegration/codex.sh"
MCP = 'mcp_servers.asura_terminal={command="/Applications/Asura Dev.app/asura"}'


class CodexLaunchTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory(prefix="Asura test ")
        self.addCleanup(directory.cleanup)
        stub = Path(directory.name) / "codex"
        stub.write_text('#!/bin/sh\nfor arg do printf "%s\\0" "$arg"; done\nexit 17\n')
        stub.chmod(0o700)
        self.env = {
            "PATH": directory.name,
            "ASURA_CODEX_MCP": MCP,
            "ASURA_PIPE": "pipe",
            "ASURA_SESSION_KEY": "key",
        }

    def launch(self, *args):
        result = subprocess.run(
            ["/bin/sh", WRAPPER, *args], env=self.env, capture_output=True, check=False
        )
        self.assertEqual(result.returncode, 17, result.stderr)
        return result.stdout.decode().split("\0")[:-1]

    def test_interactive_sessions_keep_literal_arguments(self):
        for args in [
            [],
            ["resume", "--last"],
            ["fork", "--last"],
            ["-m", "exec", "-c", 'model_reasoning_effort="high"', "a 'quote'\n$(echo x)"],
            ["--", "--remote"],
            ["hello world", ""],
        ]:
            with self.subTest(args=args):
                self.assertEqual(self.launch(*args), ["-c", MCP, "--no-daemon", *args])

    def test_no_duplicate_flags(self):
        args = ["--no-daemon", "resume"]
        self.assertEqual(self.launch(*args), ["-c", MCP, *args])
        args = ["-c", MCP, "--no-daemon"]
        self.assertEqual(self.launch(*args), args)

    def test_passthrough(self):
        for args in [
            ["--help"], ["--version"], ["login"], ["mcp", "list"],
            ["-p", "work", "exec", "test"], ["-c", "x=1", "review"],
            ["--remote", "ws://localhost"], ["resume", "--remote=ws://localhost"],
            ["--cloud"], ["--config", "mcp_servers.asura_terminal.enabled=false"],
            ["--config=" + MCP], ["-c" + MCP],
        ]:
            with self.subTest(args=args):
                self.assertEqual(self.launch(*args), args)

    def test_incomplete_channel(self):
        for key in ("ASURA_CODEX_MCP", "ASURA_PIPE", "ASURA_SESSION_KEY"):
            with self.subTest(key=key):
                value = self.env.pop(key)
                self.assertEqual(self.launch("hello"), ["hello"])
                self.env[key] = value


if __name__ == "__main__":
    unittest.main()
