# Dependency maintenance

[Weekly maintenance](../.github/workflows/weekly-maintenance.yml) scans the central NuGet
versions and the website's direct dependencies every Monday at 05:17 UTC.
The Actions summary lists proposals and deferred versions even when there is no PR.
Run it manually on `main` for a dry run. Clear **dry_run** to publish.
For a local, read-only scan run `python3 scripts/maintenance/plan.py`.

## What gets a PR

- One draft at a time covers the test and analyzer packages listed in
  [plan.py](../scripts/maintenance/plan.py) and the website. Stable patches must be
  at least seven days old. The first Monday of the month also admits minor updates
  for major versions above zero. Manual runs use the same first-week rule.
  The refresh sends exact targets to pnpm while retaining caret ranges in the
  manifest. Before exporting a patch it checks that each selected direct version
  matches the plan and all other direct versions stayed put. If pnpm's seven-day
  age check prevents resolution, the website waits until the next run.
- Other central NuGet updates stay in the report. Review framework families,
  native assets, database drivers, shipped components and version-specific
  exceptions separately. Update notices, provenance, hashes and release records
  with owner approval when required. The bot cannot edit those records.
- [Dependabot](../.github/dependabot.yml) handles security fixes separately.
  Regular GitHub Actions, vendored CEF and gateway Go updates get one monthly
  group each, capped at one open version PR per ecosystem. Check the upstream
  snapshot, build scripts and gateway license evidence when those change.

## Review and recovery

1. Inspect the proposed versions, transitive changes and licenses. A separate
   read-only job refreshes locks with the pinned SDK, using Apple Silicon for
   the desktop and browser AOT graphs and Linux x64 for the SQL probe. A clean
   publisher validates the staged files without checking out or running the changes.
   Only this job has contents and pull request write permissions.
2. Select **Approve workflows to run** when GitHub prompts on a draft
   [created with the built-in token](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/trigger-a-workflow).
   The repository setting allows Actions to create and approve PRs. This workflow
   only creates drafts. It needs no signing credentials or AI API key.
3. Check the Linux test sections, both package smoke runs and the aggregate
   `Repository gate (Linux)`. The aggregate requires selected macOS, database
   and website checks to succeed. Central dependency changes run the full macOS
   gate, backend builds, six-language layout comparison, browser and storage
   AOT probes, and the Linux SQL worker and provider matrix. Website changes
   get a frozen install, localized build and prerender checks without deployment.
4. Update the branch if main advances. Resolve failures on the draft or close
   it to let the next run start fresh. An open same-repository PR to main with
   a `codex/weekly-dependencies-` branch blocks another batch. The workflow
   never force-pushes or closes existing work. Mark ready and merge manually
   only after review and passing checks.

A failed registry request, invalid patch, stale main or failed restore stops
publication. Review the Actions log and rerun from the latest main. A verified
candidate is available as the `weekly-patch` artifact for seven days.
For manual lock regeneration run `./scripts/maintenance/refresh-locks.sh` on
macOS arm64 and the Linux restore step from the maintenance workflow on Linux x64.
Use `./scripts/check.sh --full` before handing off changes. These checks reduce
regression risk. They cannot prove compatibility with every environment.
