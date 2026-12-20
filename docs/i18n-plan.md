# Internationalization plan

Status: accepted 2026-12-09, with the decisions in section 9, and carried out:
the text is in vocabularies, formats follow the region, and the app ships in
English and 26 other languages. The sections below are the plan as written,
with what each phase did. [translating.md](translating.md) is the guide for
changing text today.

The goal of this milestone is to make Asura translatable and locale-correct
without changing what an English user sees: every string a person reads comes
from a per-language vocabulary, dates and numbers follow the person's region,
the language and region are detected from the operating system, and Settings
can override both.

## 1. Where the text is today

Counted on `main` at `74fa229f`. The C# numbers come from a heuristic (a
literal with two or more words), so read them as sizes, not exact counts.

| Where | Count | Notes |
|---|---|---|
| XAML attribute literals | 3,210 in 108 files | 2,472 distinct strings, about 10,900 words |
| of which accessibility names and help | 995 | read aloud by VoiceOver, Narrator and Orca, so they are translated too |
| `Asura.App` C# prose literals | about 4,600 in 326 files | 587 are interpolated; 161 are exception messages |
| Other assemblies, C# prose literals | about 7,600 | see below; most of it is not UI text |
| Tests asserting English text | 976 asserts | 711 in `Asura.App.Tests` |
| Tests finding controls by accessible name | 152 | |

The largest XAML files are `SettingsView.axaml` (468), `GitRuntimePanelView.axaml`
(218), `WorkspaceEditorView.axaml` (212), `ConnectionEditorDialog.axaml` (169)
and `KubernetesRuntimePanelView.axaml` (167). The largest C# sources are
`MainWindowViewModel.cs` (338), `ApplicationMenuLayout.cs` (188),
`AgentChatViewModel.cs` (183) and `Views/Confirmations.cs` (150).

Text a person reads is also composed below the UI layer: `Asura.Core`
(`CountText`, `PanelTypeNames`, `PlatformTerms`), `Asura.Application`
(`ByteSize`, preview summaries, file kinds), `Asura.Files` ("{subject} didn't
accept the sign-in details."), `Asura.Git` ("Paste a patch first."),
`Asura.Infrastructure` (isolation progress text) and `Asura.Desktop` (the
startup-failure window, the `asura` command line). 210 places in `Asura.App`
show a `.Message` that a lower layer wrote.

A large share of the 7,600 lower-layer literals must stay English: 1,234 are
exception messages that name invariants for developers, about 1,000 in
`Asura.Agent.Runtime` are tool descriptions and results the model reads, and
`Asura.SessionHost`, `Asura.Mcp` and `Asura.Protocol` carry protocol and
audit text.

My estimate for the finished vocabulary is 7,000 to 9,000 messages and 40,000
to 50,000 words. That is also the size of one translation.

### What already helps

- **Formatting is already split.** 592 call sites use
  `CultureInfo.InvariantCulture` and 49 use `CurrentCulture`, 48 of them in
  `Asura.App` for text a person reads. `AnalysisMode=All` with warnings as
  errors keeps it that way.
- **Readable failures are already marked.** `FailureReason`,
  `ReadableFailureException` and `InvalidField` separate a message written
  for a person from one written for a developer. Only the first kind needs
  translating.
- **A string extractor exists.** `scripts/check-ui-copy.py` already finds
  user-visible strings in AXAML and C# with their context (button, menu item,
  title, prose). It can seed the vocabulary and later enforce that no literal
  is left behind.
- **Reading text once at startup is an existing pattern.** XAML reads
  `{x:Static core:PlatformTerms.SaveInSecretStore}` when a view is built, and
  `PlatformTerms` documents that the process chooses before any view exists.
- **Small preference files exist.** `JsonPreferenceFile<T>` keeps notification
  preferences in a file beside the profile. A language preference needs the
  same thing, because it must be readable before the profile opens.
- **Layout is mostly content-sized.** Only 6 buttons or text blocks have a
  fixed pixel width. No menu uses access keys.

### What is English-only by construction

The formats slice replaced the constructs below; the table records what it
found. See [ADR 0062](adr/0062-internationalization-vocabulary-and-formats.md).

| Construct | Where | Why it breaks |
|---|---|---|
| `CountText.Of(count, "row", "rows")` | 25 calls | For whole numbers, Ukrainian needs three forms, Arabic six and Japanese one |
| `count == 1 ? "…" : "…"` | 19 places | Same |
| `EnumDisplayConverter` | pop-up menus | Builds labels by splitting an enum identifier and applying English title case |
| Enum values interpolated into prose | about 33 in `Asura.App` | "`{ConnectionKind}` connections cannot route a browser." |
| Sentence fragments | for example "it"/"them" in `UnsupportedConnectionParameterException` | Word order and agreement differ per language |
| `string.Join(", ", …)` in prose | 28 in `Asura.App` | Separator and the final "and" are per language |
| "5 min ago", "2 hr ago", "3 d ago" | `RecentSessionHistoryItemViewModel` | Hand-built relative time |
| `ByteSize.Format` | every size in the app | Invariant decimal point, fixed unit symbols ("1.5 MB" is "1,5 Mo" in French) |
| Title-case rules | `check-ui-copy.py` | English convention; German, French and Ukrainian menus use sentence case |
| Lists sorted with `StringComparer.Ordinal*` | about 50 `OrderBy` calls in `Asura.App` | Puts "Ärger" after "Zebra" and "item10" before "item2" |

## 2. Design

### 2.1 The language is fixed for the life of the process

The language and region are resolved once in `Program.Main`, before Avalonia
starts, and written to `CultureInfo.DefaultThreadCurrentUICulture` (language)
and `DefaultThreadCurrentCulture` (formats). Changing either in Settings takes
effect after a restart, and the setting offers **Restart Now**.

This is the decision that keeps everything else small. With a fixed language,
XAML can read text with `x:Static`, view models can build a string once, the
native menu is built once, and lower layers can ask for text directly. Live
switching would instead need an observable binding at 3,200 XAML sites, a
re-raise in every view model that caches text, menu rebuilds, and a relay to
helper processes mid-run. macOS applies its own per-app language setting the
same way.

### 2.2 Vocabulary files

- The vocabulary and the formatting helpers live in `Asura.Core`, under
  `Vocabulary/`, which every layer that writes text for people already
  references. `PlatformTerms` is there; `CountText` was there and is now
  deleted. A separate
  project would add nothing but a reference in 30 projects and 180 lock
  files.
- One set of files per language, split by area so a file stays reviewable:
  `Shell`, `Settings`, `Terminal`, `Files`, `Git`, `Database`, `Docker`,
  `Kubernetes`, `Redis`, `Browser`, `Agent`, `Connections`, `Failures`,
  `Common`. English is the source and the fallback.
- Format: `.resx`, because every translation tool and platform reads it and it
  carries a comment per entry for the translator. The text is read at run
  time through `ResourceManager`. The foundations work confirms that this
  works in a NativeAOT build.
- A key names the screen and the role, for example `StashTitle` in the `Git`
  file. A string shared on purpose lives in `Common` ("Cancel" appears 39
  times). Two strings that merely look alike in English keep
  separate keys, because "Name" as a label and "Name" as a verb translate
  differently.
- Messages with values use named placeholders and the ICU MessageFormat
  subset translators already know:

  ```
  Files     ItemExists  = An item with that name already exists on {service}.
  Database  RowCount    = {count, plural, =0 {No rows} one {# row} other {# rows}}
  ```

### 2.3 Typed access, generated from the English files

A small tool in the repository, `tools/Asura.Vocabulary`, reads the English
files and writes one class per file and one member per message. The generated
classes are checked in next to the `.resx` files, and an architecture test
fails when they are out of date. A Roslyn source generator would avoid the
checked-in files, but it would add the compiler packages to a locked and
audited dependency set; the tool can become one later without touching a call
site.

```csharp
GitText.StashKeepStagedOption       // string
FilesText.MoveToTrashFailed(name)   // string, one named argument
DatabaseText.ObjectCount(count)     // picks the plural form for the language
```

XAML uses `{x:Static v:GitText.StashKeepStagedOption}`, which the XAML compiler checks. A misspelled key or a
missing argument is a compile error in both XAML and C#. There is no runtime
"key not found" path to handle or test.

The same architecture tests validate every vocabulary file: unknown key,
placeholder that the English message does not have, or a plural category the
language does not use fails the gate. A key missing from a translation is
allowed and falls back to English, so a partial translation can ship.

Plural categories come from a table of CLDR rules for the languages that ship.
The table and the small MessageFormat subset are written in the project
rather than taken from a package: I found no MessageFormat package whose
NativeAOT support I could confirm, and the subset is a few hundred lines.
Only the English rule is filled in for now.

### 2.4 What is translated and what stays English

Translated: everything a person sees or hears in the app. That covers XAML,
view-model text, menus, tooltips, accessibility names, notifications,
confirmation dialogs, readable failures, progress text, and the
startup-failure window.

Always English:

- logs, diagnostics bundles, audit records, stable codes
- exception messages that are not marked readable
- everything the model reads: tool descriptions, schemas, tool results, system
  prompts
- protocol and MCP messages, persisted identifiers, exported files
- licenses and third-party notices

Passed through unchanged: text Asura did not write, such as Git output,
database server errors, Kubernetes status messages and SSH banners.

Where one string currently serves both the person and the model
(`PanelTypeNames` is shared with the agent runtime), the model keeps the
English constant and the UI reads the vocabulary.

### 2.5 Detection and overrides

Startup order:

1. Read `locale-preferences.json` beside the profile. It holds three optional
   values: `language`, `region` and `clock` (12-hour or 24-hour).
2. For a value that is absent, ask the operating system. Language: the
   person's ordered list of preferred languages, and the first one Asura
   ships. Region: the system's format locale.
3. Set the two cultures, then hand both to every helper process Asura starts
   (session host, connection backend, database workers), so text composed
   there matches.

   As built: `DesktopLocaleStartup.Apply` is the first statement of
   `Program.Main`. The session host is in-process. A helper started from
   Asura's executable (connection backend, database operation and diagram
   workers, the credential session helper) receives `ASURA_LOCALE` on its own
   start information, applies it and removes it from its environment. The
   variable is never set in the desktop's own environment, because a shell
   inherits that environment and Porta.Pty cannot take a variable out of it.
   Every other process (a restarted desktop, the recovery window, the askpass
   and Git SSH helpers OpenSSH and Git start, a Windows CEF subprocess)
   resolves again from the same inputs: the preference file of the profile
   its command line selects, and the system.

Settings gets a **Language & Region** group on the Appearance page (there is
no General page today):

| Setting | Choices | Default |
|---|---|---|
| Language | System Default, then each shipped language in its own name ("Deutsch", "Українська") | System Default |
| Region | System Default, then a list of regions | System Default |
| Time Format | System Default, 12-Hour, 24-Hour | System Default |

Both show the effective value next to System Default ("System Default
(English)"), and a sample line under Region shows a date, a time, a number
and a size in the chosen format. Changing either shows Restart Now.

Per-platform work:

- **macOS.** Declare the shipped languages in `Info.plist`
  (`CFBundleLocalizations`) so System Settings › Language & Region ›
  Applications lists Asura. When the override is set in Asura, write the same
  choice to the app's `AppleLanguages` default, so the open and save panels
  and the AppKit menu items match after the restart. Phase 0 checks what .NET
  reports for a Finder-launched NativeAOT app and whether a native call is
  needed for the ordered language list.
- **Windows.** The UI language and the regional format are separate system
  settings, and .NET already maps them to the two cultures.
- **Linux.** .NET reads one locale from `LC_ALL`, `LC_MESSAGES` or `LANG`.
  Asura should also read `LANGUAGE` for the ordered list and `LC_TIME` /
  `LC_NUMERIC` for formats.

Measured on macOS 27.2 (Apple silicon, .NET 10.0.14), with the system
language English, the region Ukraine (`AppleLocale` is `en_US@rg=uazzzz`) and
`AppleLanguages` `en-US, uk-UA, ru-UA`: a process started with an empty
environment (`env -i`, as Finder starts an app) reports `en-UA` for both
`CurrentCulture` and `CurrentUICulture`, under the JIT and under NativeAOT
alike. .NET takes the language and the region from the current locale, and
the region override (`rg=`) is honoured, so formats are right without help.
It does not read `AppleLanguages`: the UI culture is the locale's language,
not the first preferred language, so Asura reads the ordered list itself.
`LANG` in the environment wins over the system setting (`LANG=de_DE.UTF-8`
gives `de-DE` for both), and `LC_ALL=C` is ignored. .NET also does not read
the separate 24-hour switch (`AppleICUForce24HourTime` and
`AppleICUForce12HourTime` in the global defaults); Asura reads those too.
Linux and Windows have not been measured: their probes are written against
pure, tested parsing and are unverified on a real system.

Done with the first translations:

- `CFBundleLocalizations` in `Info.plist` names every shipped language, so
  System Settings lists Asura under per-app languages and AppKit draws its own
  panels and menu items in the language in use.
- CEF starts in the app's language (`BrowserEngineLocale`), which sets the
  embedded browser's own menus and error pages and the languages it asks
  sites for. The locale files ship in full with the runtime.
- A language chosen in Settings reaches AppKit's own panels and menu items
  too. At startup `MacOsSystemLocale.PreferLanguage` puts it first in
  `AppleLanguages` in the defaults' argument domain, where a launch argument
  would: it outranks the saved values and is never written, so System
  Settings' per-app language and the next start's reading of the system are
  untouched. The main bundle's localization is decided once per process,
  which is one more reason a language change takes a restart.

### 2.6 Formats and other locale-sensitive behavior

All of these moved into `Asura.Core.Vocabulary` as one helper each, so a
panel never formats by hand (built in the formats slice; ADR 0062):

| Concern | Today | Plan |
|---|---|---|
| Dates and times | `GitDateText` (culture short date and time); the Files panel has its own | One `DateText` for every panel, in the region's format and the local time zone |
| Relative time | hand-built "5 min ago" | Vocabulary messages with plural forms |
| Numbers | `N0` with `CurrentCulture` | Unchanged; already correct |
| Counts with nouns | `CountText` | A plural message per noun; `CountText` is deleted |
| Sizes | `ByteSize`, invariant | Region decimal separator; unit symbols in the vocabulary |
| Durations, rates, percent | several private helpers | One helper each; units in the vocabulary |
| Lists in prose | `string.Join(", ")` | `ListText.Join` with the language's separators |
| Enum labels | `EnumDisplayConverter` | A vocabulary entry per member; a test fails when a bound enum has none |
| Sort order of visible names | ordinal | One `DisplayOrder` comparer: culture-aware, case-insensitive, numeric ("item2" before "item10"). Keys and identifiers stay ordinal |
| Filtering and search | ordinal, case-insensitive | Matching unchanged. Built: command palette rows, panel types, Settings pages and workspace icons also match their English titles and search words (`EnglishText.Of`) |
| 12- or 24-hour clock | from the culture | Built: Asura reads the macOS switch and offers a third override; the time patterns of the format culture are adjusted at startup |

Other items the survey turned up:

- **Embedded browser.** CEF has its own UI strings (context menus, error
  pages, form validation). The package ships only `locales/en-US.pak`. Each
  shipped language adds its `.pak`, and CEF is started with that locale. The
  `Accept-Language` header should follow the system's language list, not the
  UI override.
- **Terminal environment.** Checked: a shell inherits Asura's own
  environment (Porta.Pty adds the launch's variables over the process's and
  cannot remove one), and nothing set `LANG` or `LC_*`, so a shell under an
  Asura opened from the Finder ran in the C locale. When neither the launch
  nor Asura's environment has `LANG`, `LC_ALL` or `LC_CTYPE`, the terminal
  now sets `LANG` from the system region with `.UTF-8`, as Terminal.app does,
  and never from the UI override: the region's own locale when the system has
  it installed, otherwise the language's usual one (English in Ukraine gets
  `en_US.UTF-8`), otherwise `C.UTF-8`. macOS only; Linux sessions set `LANG`.
- **Fonts.** Inter covers Latin, Cyrillic and Greek. Other scripts fall back
  to whatever Avalonia finds; no fallback list is configured. CJK needs one.
- **Right-to-left.** Avalonia supports `FlowDirection`. I would leave RTL out
  of this milestone unless Arabic or Hebrew is among the first languages.
- **Keyboard.** The shortcut code refers to physical keys in 81 places, which
  suggests non-Latin layouts are handled; phase 0 confirms it on a Russian
  layout. Modifier and key names shown in the shortcut
  editor and menus ("Ctrl", "Strg") move into the vocabulary.
- **Packaging metadata.** `Info.plist` usage descriptions
  (`InfoPlist.strings`), the Linux `.desktop` entry (`Name[xx]`,
  `Comment[xx]`, `Keywords[xx]`) and the AppStream metainfo all take
  translations.
- **Website.** A separate Nuxt project with its own tooling. Not in this
  milestone.

## 3. Checks

- **Pin the test culture.** Every test assembly sets both cultures to en-US at
  startup. Today an assert on text with a formatted number or date passes
  only on a machine with an American-style region. This is worth doing
  first, on its own.
- **Build-time validation** of every vocabulary file (2.3).
- **No literal left behind.** An architecture test runs the copy checker's
  extractor over `src/` and fails on a user-visible literal outside the
  vocabulary. During the migration it compares against a baseline that may
  only shrink.
- **Copy lint moves to the vocabulary.** `check-ui-copy.py` reads the English
  files instead of guessing which C# literals are UI text. Most of its 1,139
  lines are that guessing and can go once the migration ends. Title-case and
  spelling rules apply to English only.
- **Pseudo-language.** The build derives a fake language from English:
  accented letters, 40 percent longer, wrapped in brackets
  ("[Šţåšĥ Çĥåñĝéš ~~~]"). A Design QA run in it shows any plain text
  (not extracted) and any clipped bracket (truncated) at a glance. It is
  available in debug builds only.
- **Format tests** for the helpers under en-US, de-DE, uk-UA, ja-JP and
  fr-FR.
- **Design QA** keeps its English baseline. The first real language adds a
  capture set for the main screens.

## 4. Phases

Phases 0 and 1 shipped together, then phase 2, then phase 3 in two parts
(the translations, then the checks and layout work around them). English users
see no change apart from the fixes noted.

**Phase 0. Foundations.** ADR. The vocabulary in `Asura.Core`, the generator tool, the
MessageFormat subset and plural table. Culture bootstrap in `Program.Main`,
the preference file, and passing the cultures to helper processes. Test
culture pinned. Pseudo-language. Spikes: `ResourceManager` under NativeAOT on
the three systems, and what each system reports at startup. The Language &
Region group appears with English only (plus the pseudo-language in debug
builds), which exercises the whole path.

**Phase 1. Formats.** Dates, relative time, counts, sizes, durations, lists,
enum labels and sort order go through the new helpers. `CountText` and
`EnumDisplayConverter`'s word-splitting are deleted. The Region override
works. Visible result: a person with a German region sees German dates and
numbers with English text. Includes the terminal `LANG` fix if phase 0 shows it is needed.

**Phase 2. Extraction.** Done. Every sentence, label, tooltip and accessible
name the app draws comes from a vocabulary message: about 8,900 messages in
16 areas, from the views down through the panel libraries, file providers,
Git, the agent runtime, the browser, networking and workspace isolation.
`scripts/check-ui-literals.py` fails on a literal in a view or in the app's
C#; the exceptions, each with its reason, are in
`scripts/ui-literal-allowlist.txt`. The copy check reads the vocabulary, so
the writing guide applies to every message. The command line stays English.

What phase 2 left for later, because each needs a design change and not a
move:

- Names created on first run ("Default terminal", "Single panel") and
  conversation titles ("Untitled conversation") are saved, so they keep the
  language they were created in. Built-in keymap, palette and browser
  profile names ("macOS Native", "Asura Dark", "Default browser") are stored
  and compared as written.
- Text that both the model and a person read stays English: tool titles,
  the interrupted-turn notice, hidden-content markers, terminal boundary
  labels such as "Local: {name}", and the agent target titles the app
  parses ("Current tab · 2").
- The status words Kubernetes and Helm report ("Running", "Available",
  "Deployed") are shown as those programs write them, and Kubernetes ages
  as kubectl writes them ("75d").
- An approval card labels an argument the app has no name for by tidying
  the tool's own key ("maximum_matches" becomes "Maximum matches").
- The failure details behind "Details" in the database connection test show
  the driver's own message.

The literal check reads views and the places in the app's C# where the copy
check already looks for text (assignments to labels, titles and messages,
readable failures). A literal returned from a `switch` or an enum drawn
through `ToString()` passes it, so the check is paired with a
pseudo-language capture: `tools/Asura.DesignQa -- --culture qps-Ploc <dir>`
draws every message with accents and brackets, and anything still in plain
English did not come from the vocabulary.

That capture also showed where longer text did not fit. Phase 3 replaced it,
for that purpose, with a check against the real languages:
`./scripts/check-design-qa-locales.sh` draws every capture in English and in
each shipped language and fails on a place where the English fits and the
language does not ([translating.md](translating.md)).

**Phase 3. Languages.** Done. 26 languages are translated, held to a glossary
(`scripts/check-glossary.py`) and to the English they were made from
(`scripts/check-translations.py`). The embedded browser starts in the app's
language; `Info.plist`, the desktop entry and the AppStream summary name every
language; the packaging scripts refuse a build that does not carry them all.
The layouts the languages showed to be too tight were given room, and text no
longer loses the marks that stand above its line. `docs/translating.md` is the
guide for anyone changing text.

**Later.** Right-to-left, CJK font fallback, the website, more languages.

## 5. Risks

- **Review load of phase 2.** Thousands of mechanical edits. The mitigation is
  that English output must stay byte-identical: the existing 976 text asserts
  and the Design QA baseline are the regression test for every extraction
  pull request.
- **Views get harder to read.** `{x:Static t:Text…}` replaces the English
  text in XAML. Key names carry the meaning, and the previewer and Design QA
  still show English.
- **Helper processes that outlive the app.** A session host started under one
  language keeps it until it is restarted. Its text is mostly protocol and
  audit, so the exposure is small, but phase 0 lists what it composes for
  people.
- **Translation quality and upkeep.** Every new English string creates work in
  every language. Falling back to English per message keeps releases from
  blocking on translators.
- **NativeAOT and the resource pipeline.** Unverified until the phase 0 spike;
  the fallback (tables embedded by the generator) is plain generated code.

## 6. Simplifications taken

- **S1. Fixed language per process, restart to apply.** Removes live-switch
  bindings, re-raises, menu rebuilds and mid-run relays (2.1).
- **S2. Generated typed members.** Removes runtime missing-key handling and
  argument-mismatch bugs (2.3).
- **S3. Lower layers read the vocabulary directly.** Possible because of S1.
  The alternative, every layer returning codes and arguments for the UI to
  render, would rewrite more than 20 error types and 210 call sites.
- **S4. Two overrides, language and region.** No per-format settings.
- **S5. Model, log and audit text stays English.** Keeps roughly a third of
  the lower-layer strings out of the vocabulary and keeps logs readable for
  support.
- **S6. Copy lint reads the vocabulary.** Most of the extractor heuristics in
  `check-ui-copy.py` go away after the migration.

## 7. Not in this milestone

Right-to-left layout, the website, translated documentation, per-workspace
language, and translating text Asura did not write.

## 8. Sources

- [Avalonia: Localizing using ResX](https://docs.avaloniaui.net/docs/guides/implementation-guides/localizing)
- [dotnet/runtime#124192: satellite assemblies under Native AOT](https://github.com/dotnet/runtime/pull/124192)
- [.NET: CultureInfo.CurrentUICulture](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-globalization-cultureinfo-currentuiculture)
- [.NET globalization and ICU](https://learn.microsoft.com/dotnet/core/extensions/globalization-icu)

## 9. Decisions

Taken on 2026-12-09:

1. **Languages.** English only in this milestone. Real translations, and with
   them the plural table beyond English, CEF locale files, CJK fonts and
   right-to-left, come later.
2. **Restart to apply.**
3. **The command line** is translated later. What the model reads stays
   English.
4. **Overrides.** Language, Region, and a separate 12- or 24-hour choice.
5. **Two pull requests**, not one per area.

Still open, and not needed until the first translation: who translates, and
whether a platform such as Weblate or Crowdin sits on top of the files.
