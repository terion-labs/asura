"""Run each test process and require fresh evidence that it executed tests."""

import argparse
import os
from pathlib import Path
import platform
import subprocess
import sys
import xml.etree.ElementTree as ET


def processes(project):
    # GlyphRun keeps the render interface of the first session in a process.
    # Skia-backed headless tests need a process of their own.
    if not project.is_file():
        raise FileNotFoundError(project)
    for directory, children, files in os.walk(project.parent, onerror=raise_error):
        children[:] = [name for name in children if name not in ("obj", "bin")]
        for name in files:
            if name.endswith(".cs") and b"SkiaHeadless.Trait" in (Path(directory) / name).read_bytes():
                return [("", "Rendering!=Skia"), (".Skia", "Rendering=Skia")]
    return [("", None)]


def raise_error(error):
    raise error


def check_results(path, *, allow_platform_skip=False, required=()):
    root = ET.parse(path).getroot()
    results = root.findall("./{*}Results/{*}UnitTestResult")
    if any(row.get("outcome") not in {"Passed", "NotExecuted"} for row in results):
        raise ValueError(f"Failed or incomplete results in {path}")
    passed = {row.get("testName") for row in results if row.get("outcome") == "Passed"}
    if not passed:
        if allow_platform_skip and results and all(row.get("outcome") == "NotExecuted" for row in results):
            print(f"{path.name} reported {len(results)} platform skips", flush=True)
        else:
            raise ValueError(f"No tests passed in {path}")
    for test in required:
        if test not in passed:
            raise ValueError(f"Required test did not pass in {path}: {test}")


def run(project, args):
    directory = args.results / project.stem
    directory.mkdir(parents=True, exist_ok=True)
    required = []
    if args.desktop_abi:
        prefix = "Asura.DesktopAutomation.Tests.AgentDesktopLibraryNativeTests."
        required = [prefix + name for name in (
            "The_release_library_loads_and_passes_the_abi_and_struct_size_handshake",
            "The_shipped_library_has_no_panic_injection_export",
        )]
        runs = [(".Abi", "|".join("FullyQualifiedName=" + name for name in required))]
    else:
        runs = processes(project)

    # The entire ADR 0061 evidence project is conditional on Apple Silicon.
    platform_skip = (project.stem == "Asura.DesktopAutomationAcceptance.Tests"
                     and (sys.platform != "darwin" or platform.machine() != "arm64"))
    for suffix, test_filter in runs:
        report = directory / (project.stem + suffix + ".trx")
        report.unlink(missing_ok=True)
        cmd = [args.dotnet, "test", str(project), "--configuration", "Release",
               "--results-directory", str(directory), "--logger", "trx;LogFileName=" + report.name]
        if args.no_restore:
            cmd.append("--no-restore")
        if args.no_build:
            cmd.append("--no-build")
        if test_filter:
            cmd.extend(["--filter", test_filter])
        if (os.getenv("ASURA_COLLECT_COVERAGE") == "1"
                and 'PackageReference Include="coverlet.collector"' in project.read_text(encoding="utf-8")):
            cmd.extend(["--collect", "XPlat Code Coverage"])
        subprocess.run(cmd, check=True)
        check_results(report, allow_platform_skip=platform_skip, required=required)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", required=True)
    parser.add_argument("--results", type=Path, required=True)
    parser.add_argument("--no-build", action="store_true")
    parser.add_argument("--no-restore", action="store_true")
    parser.add_argument("--desktop-abi", action="store_true")
    parser.add_argument("projects", type=Path, nargs="+")
    args = parser.parse_args()
    for project in args.projects:
        run(project, args)


if __name__ == "__main__":
    main()
