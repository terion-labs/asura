from datetime import datetime, timezone
import json
from pathlib import Path
import unittest
from unittest.mock import patch

from ci_scope import scope
from plan import choose, TOOLS
from publish import check_change
from refresh_website import refresh


class MaintenanceTests(unittest.TestCase):
    def test_stable_patch_with_older_fallback_and_four_part_versions(self):
        now = datetime(2026, 12, 14, tzinfo=timezone.utc)
        dates = {"1.2.4": "2026-12-07T00:00:00Z", "1.2.4.1": "2026-12-08T00:00:00Z", "1.2.5": None}
        versions = [*dates, "1.3.0", "1.2.6-beta", "2.0.0"]
        self.assertEqual("1.2.4", choose("1.2.3", versions, dates.__getitem__, now, True)[0])
        self.assertIsNone(choose("1.2.3", versions, dates.get, now, False)[0])

    def test_minor_only_in_first_week_and_never_for_zero_major(self):
        now = datetime(2026, 12, 7, tzinfo=timezone.utc)
        def upgrade(current, target, date):
            return choose(current, [target], lambda _: "2026-01-01T00:00:00Z", date, True)[0]

        self.assertEqual("1.3.0", upgrade("1.2.0", "1.3.0", now))
        self.assertIsNone(upgrade("1.2.0", "1.3.0", now.replace(day=8)))
        self.assertIsNone(upgrade("0.2.0", "0.3.0", now))
        self.assertIsNone(upgrade("1.2.0", "2.0.0", now))

    def test_website_refresh_keeps_selected_patches_and_other_direct_resolutions(self):
        previous = {"dependencies": {"foo": "^1.2.3", "bar": "^2.0.0"},
                    "devDependencies": {"@scope/dev": "^3.1.0"}}
        planned = {"dependencies": {"foo": "^1.2.4", "bar": "^2.0.0"},
                   "devDependencies": {"@scope/dev": "^3.1.1"}}

        def listing(foo, bar, dev):
            return json.dumps([{
                "dependencies": {"foo": {"version": foo}, "bar": {"version": bar}},
                "devDependencies": {"@scope/dev": {"version": dev}},
            }])

        before = listing("1.2.3", "2.0.2", "3.1.0")
        with patch("refresh_website.subprocess.run") as run, \
                patch("refresh_website.subprocess.check_output") as read, \
                patch.object(Path, "read_text", return_value=json.dumps(planned)):
            read.side_effect = [before, listing("1.2.4", "2.0.2", "3.1.1")]
            refresh(previous, planned)
            run.assert_called_once_with(
                ["pnpm", "add", "--lockfile-only", "--ignore-scripts",
                 "--config.minimum-release-age=10080", "foo@1.2.4", "@scope/dev@3.1.1"],
                cwd=Path("website"), check=True)
            for drift in (listing("1.3.0", "2.0.2", "3.1.1"),
                          listing("1.2.4", "2.1.0", "3.1.1"),
                          listing("1.2.4", "2.0.2", "3.2.0")):
                read.side_effect = [before, drift]
                with self.assertRaisesRegex(ValueError, "lock differs"):
                    refresh(previous, planned)

    def test_tools_are_outside_release_catalogs(self):
        for path in Path("licenses").glob("*managed-components.json"):
            shipped = {p.get("nuGetId") for p in json.loads(path.read_text())["dependencies"]}
            self.assertFalse(TOOLS & shipped, path)

    def test_publisher_allows_only_known_manifests_and_upgrades(self):
        for path in (".github/workflows/website.yml", "licenses/macos-release-legal.json",
                     "vendor/pkg/packages.lock.json", "scripts/check.sh"):
            with self.assertRaises(ValueError):
                check_change(path, "", "")
        pin = '<PackageVersion Include="xunit" Version="1.0.0" />'
        new = pin.replace("1.0.0", "1.0.1")
        self.assertTrue(check_change("Directory.Packages.props", pin, new))
        for changed in (new + "<Import />", new.replace("xunit", "Avalonia"), pin.replace("1.0.0", "2.0.0")):
            with self.assertRaises(ValueError):
                check_change("Directory.Packages.props", pin, changed)
        site = Path("website/package.json").read_text()
        with self.assertRaises(ValueError):
            check_change("website/package.json", site, site.replace("nuxt prepare", "other"))

    def test_pr_scope(self):
        self.assertEqual({"macos", "database", "browser"}, scope(["Directory.Packages.props"]))
        self.assertEqual({"website"}, scope(["website/pnpm-lock.yaml"]))
        self.assertEqual(set(), scope(["docs/translating.md"]))
        self.assertIn("database", scope(["src/Asura.Databases/packages.lock.json"]))
        self.assertIn("browser", scope(["scripts/acceptance/browser-agent/packages.osx-arm64.lock.json"]))
        self.assertEqual({"macos", "database", "browser", "website"}, scope([".github/workflows/linux-lane.yml"]))

    def test_weekly_trigger_and_isolated_draft_publisher(self):
        workflow = Path(".github/workflows/weekly-maintenance.yml").read_text()
        untrusted, publisher = workflow.split("\n  publish:\n")
        self.assertIn("cron: '17 5 * * 1'", untrusted)
        self.assertIn("python3 -B scripts/maintenance/refresh_website.py", untrusted)
        self.assertNotIn(": write", untrusted)
        self.assertIn("git apply --cached", publisher)
        self.assertIn("gh pr create --draft --base main", publisher)
        for forbidden in ("gh pr merge", "gh pr review", "pull_request_target", "secrets."):
            self.assertNotIn(forbidden, workflow)
        self.assertNotIn("--force", publisher)
