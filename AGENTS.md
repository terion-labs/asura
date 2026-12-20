# Agent Instructions

This project uses **bd** (beads) for issue tracking. Run `bd onboard` to get started.

## Quick Reference

```bash
bd ready              # Find available work
bd show <id>          # View issue details
bd update <id> --status in_progress  # Claim work
bd close <id>         # Complete work
bd sync               # Sync with git
```

## Mandatory repository quality gate

- Use the repository SDK (`./.dotnet/dotnet`), whose exact version is pinned in `global.json`.
- Put all first-party NuGet versions in `Directory.Packages.props`; never add a `Version` attribute to a first-party `PackageReference`.
- Do not edit `vendor/` to satisfy first-party analyzers. Vendor policy is deliberately isolated.
- Before handing off any code change, run `./scripts/check.sh --full`.
- During iteration, `./scripts/check.sh --quick` runs locked restore, dependency audit, deterministic formatting, the warning-free Release build, and architecture tests.
- Never bypass or weaken an analyzer, banned API, lock file, or test to make a gate pass. Fix the issue or add the narrowest documented boundary exception.
- Install the checked-in Git hooks with `./scripts/install-hooks.sh`; bootstrap does this automatically.

## Translations

The app ships in English and 26 other languages. All of its text is in `src/Asura.Core/Vocabulary`; read `docs/translating.md` before changing any of it.

- Never put text a person reads in a view or view model. Add a message to the area's English `.resx` and use the generated member.
- A new or reworded English message needs its translation updated in all 26 language files in the same change. Then run `./.dotnet/dotnet run --project tools/Asura.Vocabulary` and `python3 scripts/check-translations.py --accept`.
- Use the terms in `src/Asura.Core/Vocabulary/glossary.csv`. Do not accept a changed English message without revisiting its translations, and do not widen a rule in `scripts/glossary-checks.json` to make a translation pass.
- After changing a view's layout or a translation's length, run `./scripts/check-design-qa-locales.sh` for the languages affected (`de uk fi ja th vi` covers long words, tall marks and wide glyphs) and fix what it reports.

## Landing the Plane (Session Completion)

**When ending a work session**, you MUST complete ALL steps below. Work is NOT complete until `git push` succeeds.

**MANDATORY WORKFLOW:**

1. **File issues for remaining work** - Create issues for anything that needs follow-up
2. **Run quality gates** (if code changed) - Tests, linters, builds
3. **Update issue status** - Close finished work, update in-progress items
4. **PUSH TO REMOTE** - This is MANDATORY:
   ```bash
   git pull --rebase
   bd sync
   git push
   git status  # MUST show "up to date with origin"
   ```
5. **Clean up** - Clear stashes, prune remote branches
6. **Verify** - All changes committed AND pushed
7. **Hand off** - Provide context for next session

**CRITICAL RULES:**
- Work is NOT complete until `git push` succeeds
- NEVER stop before pushing - that leaves work stranded locally
- NEVER say "ready to push when you are" - YOU must push
- If push fails, resolve and retry until it succeeds
