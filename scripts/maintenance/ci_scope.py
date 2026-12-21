"""Select PR jobs using the complete merge diff, including deleted and renamed files."""
import os
import subprocess


def scope(paths):
    gates = set()
    for path in paths:
        if path.startswith(("website/", ".github/workflows/website", ".github/workflows/linux-lane")):
            gates.add("website")
        if path.startswith(("src/", "tests/", "tools/", "scripts/", "native/", "licenses/", "vendor/",
                            "Directory.", "global.json", "NuGet.Config", ".config/", ".github/", "Asura.slnx")):
            gates.add("macos")
        if path.startswith(("Directory.", "global.json", "NuGet.Config", ".github/workflows/",
                            ".github/actions/", "scripts/maintenance/", "scripts/check.sh")):
            gates.update(("browser", "database"))
        if path.startswith(("src/Asura.Browser/", "src/Asura.Desktop/", "vendor/exclr8cef/",
                            "native/avalonia-native/", "scripts/acceptance/browser",
                            "scripts/check-browser", "scripts/build-cef", "scripts/run-macos")):
            gates.add("browser")
        if path.startswith(("src/Asura.App/", "src/Asura.Application/", "src/Asura.Databases/",
                            "src/Asura.Infrastructure/", "src/Asura.Redis/", "tests/Asura.Databases",
                            "tests/Asura.Redis", "tests/Asura.Infrastructure.Tests/Calcite",
                            "native/sql-language-worker/", "tools/Asura.SqlLanguageAotProbe/",
                            "scripts/build-sql-language", "scripts/test-database-viewer")):
            gates.add("database")
    return gates


if __name__ == "__main__":
    # PR checkout is GitHub's synthetic merge. Diff against its first parent.
    files = subprocess.check_output(["git", "diff", "--no-renames", "--name-only", "-z", "HEAD^1", "HEAD"])
    selected = scope(os.fsdecode(files).split("\0"))
    for job in ("macos", "browser", "database", "website"):
        print(f"{job}={str(job in selected).lower()}")
