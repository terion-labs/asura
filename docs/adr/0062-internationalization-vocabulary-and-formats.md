# ADR 0062: Internationalization through a fixed-per-process vocabulary and one helper per format

## Status

Accepted — 2026-12-09. Records the design (section 2) and the decisions
(section 9) of [`docs/i18n-plan.md`](../i18n-plan.md). The foundations
(vocabulary files, generator, detection and overrides) and the formats slice
are implemented; extraction of the remaining literals and the first
translation are not.

## Context

Every visible string in Asura is an English literal in XAML or C#, and the
code that formats values assumes English: counts with a noun had two forms,
enum labels were built by splitting identifiers, lists were joined with ", ",
sizes were written with an invariant decimal point, and visible lists sorted
ordinally. A translation cannot fix any of that from the outside.

## Decision

### Language and region are fixed for the life of the process

The language (UI culture) and the region (format culture) are resolved once
at the start of `Program.Main`, before Avalonia starts, and set as the
process defaults. A change in Settings applies at the next start, and the
setting offers Restart Now. This keeps XAML on `x:Static`, lets view models
build text once, and avoids a live-switching binding at thousands of sites.

### Vocabulary

- `.resx` files in `Asura.Core/Vocabulary`, one per area (`Common`, `Shell`,
  `Settings`, `Terminal`, `Files`, `Git`, `Database`, `Docker`, `Kubernetes`,
  `Redis`, `Browser`, `Agent`, `Connections`, `Monitor`, `Formats`). English
  is the source and the fallback. Every entry carries a translator comment.
- `tools/Asura.Vocabulary` writes one typed member per message
  (`GitText.StashKeepStagedOption`, `DatabaseText.ObjectCount(count)`); the generated files
  are checked in and an architecture test fails when they are stale. A
  missing key or argument is a compile error.
- Messages use named placeholders and a small ICU MessageFormat subset
  (`{x}`, `{x, number}`, `plural`, `select`) written in the project, with a
  CLDR plural table. Only the English rule is filled in.
- A noun is never an argument to a message. Each counted noun is its own
  plural message, so a language can inflect it.

### Formats: one helper each, in `Asura.Core.Vocabulary`

| Concern | Helper |
|---|---|
| Dates and times | `DateText` — the region's patterns, the local time zone, the 12/24-hour override |
| Relative time | `DateText.FormatRelative`, vocabulary messages with plural forms |
| Sizes and rates | `ByteSize` — region decimal separator, unit symbols in `Formats.resx`; `FormatInvariant` for text that is not for people |
| Durations | `DurationText` |
| Percent | `PercentText` |
| Lists in prose | `ListText.Join`, `ListText.JoinAnd` |
| Enum labels | a vocabulary entry per member; a test walks the listed types |
| Visible sort order | `DisplayOrder` — culture-aware, case-insensitive, numeric, with an ordinal tie-break. Keys and identifiers stay ordinal |

Text uses `CurrentUICulture`; numbers and dates use `CurrentCulture`.

### What stays English

Logs, diagnostics, audit records, stable codes, everything the model reads,
protocol messages, persisted identifiers, exported files and file names.
Where one string serves both the person and the model (`PanelTypeNames`),
the model keeps the English text and the UI reads the vocabulary.

### Decisions taken on 2026-12-09

1. English only in this milestone. The plural table beyond English, CEF
   locale files, CJK fonts and right-to-left come with the first
   translation.
2. Restart to apply.
3. The command line is translated later. What the model reads stays English.
4. Three overrides: Language, Region, and a 12- or 24-hour clock.
5. Two pull requests, not one per area.

## Consequences

- English text is unchanged except where a format now follows the region or
  a list now sorts numerically; each such change is listed with its slice.
- A new count, list, size, date or enum label has one place to go, and the
  copy checker plus the vocabulary contract tests keep it there.
- Who translates, and whether a platform such as Weblate or Crowdin sits on
  top of the files, is still open and not needed until the first translation.
