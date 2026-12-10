#!/usr/bin/env python3
"""Fail when text a person reads is written as a literal instead of a vocabulary message.

Every string a person reads comes from src/Asura.Core/Vocabulary/*.resx through
the generated "<Area>Text" members (docs/i18n-plan.md). This check reads the
same places as scripts/check-ui-copy.py, without following vocabulary
references, and reports each literal it still finds in:

* every AXAML file under src/;
* the desktop app's C# (src/Asura.App).

Not reported, because no translation would change them:

* strings without a letter (" · ", "+", "{0:N0}");
* strings made only of names that are the same in every language (NAMES);
* exception messages, which are written for developers. An exception whose
  message is shown to the person is marked as such, and there a literal is
  reported: FailureReason.Readable(new …("…")), new
  ReadableFailureException("…"), and InvalidField.Exception(field, "…").

Text in other projects that reaches a person (a readable failure from a file
provider, a progress line) also belongs in the vocabulary, but those projects
mostly hold text for developers and for the model, which stays English, so
they are reviewed by hand and by running Asura in the pseudo-language
(docs/i18n-plan.md) rather than listed here.

A literal that should stay goes in scripts/ui-literal-allowlist.txt:

    path glob | text | reason

"text" is the whole string as reported, or "*" for every literal in the files
the glob names. Every entry needs a reason. The script exits 1 when a literal
is left, or when an entry allows nothing any more.
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
import fnmatch
import importlib.util
from pathlib import Path
import re
import sys

sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("check_ui_copy", Path(__file__).with_name("check-ui-copy.py"))
copy = importlib.util.module_from_spec(_spec)
sys.modules[_spec.name] = copy
_spec.loader.exec_module(copy)

REPOSITORY = Path(__file__).resolve().parent.parent
DEFAULT_ALLOWLIST = REPOSITORY / "scripts" / "ui-literal-allowlist.txt"
CSHARP_PATHS = ("src/Asura.App/",)

# Product, protocol, and format names, written the same in every language.
NAMES = {
    "Asura", "Git", "GitHub", "GitLab", "Docker", "Kubernetes", "Helm", "Redis", "PostgreSQL", "MySQL", "SQLite",
    "SSH", "SFTP", "FTP", "FTPS", "WebDAV", "S3", "HTTP", "HTTPS", "TLS", "TCP", "UDP", "DNS", "MCP", "API",
    "JSON", "YAML", "CSV", "SQL", "XML", "HTML", "PNG", "JPEG", "SVG", "PDF", "UTF-8", "HEAD", "NULL", "UID",
    "macOS", "Windows", "Linux", "OpenAI", "Anthropic", "ChatGPT", "Claude", "Tailscale", "WireGuard",
    "OpenVPN", "AnyConnect", "SOCKS5", "WSL", "SMB", "URL", "Prometheus", "VictoriaMetrics",
}
WORD = re.compile(r"[^\W\d_](?:[\w.+#-]*[\w+#])?")
READABLE_FAILURE = re.compile(r"\bReadable\s*\(|\bnew\s+ReadableFailureException\s*\(|\bInvalidField\s*\.\s*Exception\s*\(")


@dataclass(frozen=True)
class Literal:
    path: str
    line: int
    text: str
    context: str

    def render(self) -> str:
        shown = " ".join(self.text.replace(copy.HOLE, "{}").split())
        return f"{self.path}:{self.line}: literal UI text ({self.context}): {shown[:117] + '...' if len(shown) > 120 else shown!r}"


@dataclass
class AllowEntry:
    path: str
    text: str
    reason: str
    line: int
    used: bool = False

    def allows(self, literal: Literal) -> bool:
        return fnmatch.fnmatchcase(literal.path, self.path) and self.text in {"*", " ".join(literal.text.replace(copy.HOLE, "{}").split())}


def translatable(text: str) -> bool:
    words = WORD.findall(text.replace(copy.HOLE, " "))
    return any(word not in NAMES for word in words)


def is_exception(context: str) -> bool:
    return context.endswith("Exception() argument") or context.startswith("C# ThrowIf")


def readable_failure_literals(path: str, source: str) -> list[Literal]:
    literals, blanked = copy.scan_csharp(source)
    found = []
    for match in READABLE_FAILURE.finditer(blanked):
        start, end = match.end() - 1, copy._closer(blanked, match.end() - 1)
        for literal in literals:
            if start < literal.start < end and literal.parent is None:
                found.append(Literal(path, source.count("\n", 0, literal.start) + 1, literal.value, "a failure shown to the person"))
    return found


def literals(root: Path, files: list[str]) -> list[Literal]:
    title_properties: set[str] = set()
    for relative in files:
        if relative.endswith(".axaml"):
            title_properties |= copy.axaml_title_bindings((root / relative).read_bytes())
    found: list[Literal] = []
    for relative in files:
        data = (root / relative).read_bytes()
        if relative.endswith(".axaml"):
            strings = copy.axaml_strings(relative, data)
        elif relative.startswith(CSHARP_PATHS):
            source = data.decode("utf-8-sig")
            strings = [item for item in copy.csharp_strings(relative, source, title_properties) if not is_exception(item.context)]
            found.extend(readable_failure_literals(relative, source))
        else:
            continue
        found.extend(Literal(item.path, item.line, item.text, item.context) for item in strings)
    unique = {(item.path, item.line, item.text): item for item in found if translatable(item.text)}
    return sorted(unique.values(), key=lambda item: (item.path, item.line, item.text))


def read_allowlist(path: Path) -> list[AllowEntry]:
    entries = []
    if not path.exists():
        return entries
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        parts = [part.strip() for part in line.split(" | ")]
        if len(parts) != 3 or not all(parts):
            raise SystemExit(f"{path}:{number}: expected 'path glob | text | reason' with a reason")
        entries.append(AllowEntry(*parts, line=number))
    return entries


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--allowlist", type=Path, default=DEFAULT_ALLOWLIST)
    parser.add_argument("--root", type=Path, default=REPOSITORY, help=argparse.SUPPRESS)
    arguments = parser.parse_args(argv)

    files = copy.source_files(arguments.root, ["src"], [])
    allowlist = read_allowlist(arguments.allowlist)
    left = []
    for literal in literals(arguments.root, files):
        entry = next((entry for entry in allowlist if entry.allows(literal)), None)
        if entry is None:
            left.append(literal)
        else:
            entry.used = True
    for literal in left:
        print(literal.render())
    stale = [entry for entry in allowlist if not entry.used]
    for entry in stale:
        print(f"{arguments.allowlist.name}:{entry.line}: allows nothing any more; remove it: {entry.path} | {entry.text}")
    if left or stale:
        print(
            f"UI literals: {len(left)} left, {len(stale)} stale allowlist entries. "
            "Move the text to src/Asura.Core/Vocabulary (see its README).",
            file=sys.stderr)
        return 1
    print(f"UI literals passed: {len(files)} files checked.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
