# Vocabulary

Every string a person reads in Asura comes from the `.resx` files in this
folder, one per area: `Common.resx`, `Git.resx`, `Settings.resx`, and so on.
English is the neutral file and the fallback. A translation is a file with a
culture suffix beside it, such as `Git.ru.resx`. See `docs/i18n-plan.md` for
the design.

## Adding a message

1. Add an entry to the area's `.resx`. The key names the screen and the role
   (`StashTitle`, not `StashChanges`) and must be a PascalCase identifier. Put
   a note for the translator in `<comment>`: where the text appears and what
   each placeholder holds.
2. Regenerate the typed classes:

   ```bash
   ./.dotnet/dotnet run --project tools/Asura.Vocabulary
   ```

   This writes `<Area>Text.g.cs` beside each `.resx`. Check both in.
3. Use the member: `GitText.StashKeepStagedOption` in C#,
   `{x:Static v:GitText.StashKeepStagedOption}` in XAML
   (`xmlns:v="using:Asura.Core.Vocabulary"`).

A string shared on purpose ("Cancel") goes in `Common.resx`. Two strings that
only look alike in English get separate keys, because a translation may need
different words for them.

## What the checks hold

- `./.dotnet/dotnet run --project tools/Asura.Vocabulary -- --check` and the
  architecture tests fail when a generated file is out of date, when a
  message does not parse, or when a translation uses a key or placeholder
  that English does not have. A key missing from a translation is fine: it
  shows in English.
- `scripts/check-ui-literals.py` fails when text a person reads is written as
  a literal in AXAML or in the desktop app's C# instead of coming from here.
  A literal that should stay (a product name in a place of its own, sample
  content, an identifier that is also drawn) goes in
  `scripts/ui-literal-allowlist.txt` with its reason.
- `scripts/check-ui-copy.py` checks the English messages against
  `docs/ui-writing-guide.md`: every message here, each plural and select
  branch on its own, and each reference in the place it is used, so a button
  label is still held to title case.

Both scripts run in `./scripts/check.sh`.

In XAML, a binding that formatted a value into a sentence
(`StringFormat='{}{0} icons'`) becomes a view-model property or a converter
that calls the message; see `src/Asura.App/Converters/*TextConverters.cs`.
A test that reads a view's XAML reads it through
`Asura.Testing.XamlVocabulary` (`tests/XamlVocabulary.cs`), which puts the
English text back in place of each reference.

## Message syntax

A small part of ICU MessageFormat, with named placeholders:

| Write | Means | Argument |
|---|---|---|
| `{name}` | the value as is | `string` |
| `{count, number}` | the number with grouping for the region: 1,204 | `long` |
| `{count, plural, =0 {…} one {…} other {…}}` | `=N` first, then the language's plural category; `#` is the count | `long` |
| `{kind, select, file {…} folder {…} other {…}}` | the branch whose key equals the value | `string` |

`other` is required in plural and select. Branches can hold text,
placeholders, and further plurals or selects. `#` stands for the count only
directly inside a plural branch, not inside a select nested in it.

```
ObjectCount     {count, plural, =0 {No objects} one {# object} other {# objects}}
DeleteItemTitle {kind, select, file {Delete File} folder {Delete Folder} other {Delete Item}}
```

The generated members take the placeholders in order of first appearance:
`DatabaseText.ObjectCount(long count)`, `CommonText.DeleteItemTitle(string kind)`.

Apostrophes: "didn't" needs nothing. To show a brace, quote it: `'{'` or
`'{name}'`. `''` is always one apostrophe.

## What stays English

Logs, diagnostics, audit records, exception messages that are not shown to
people, everything the model reads (tool descriptions, prompts, results),
protocol text, and identifiers. Text Asura did not write, such as Git output
or server errors, is shown as it arrives.

## The pseudo-language

With the UI culture set to `qps-Ploc`, every message is the English one with
accented letters, about 40 percent longer, in brackets: `[Ŕéšţåŕţ Ñöŵ ~~~]`.
Plain text on screen is text that is not in the vocabulary yet; a clipped
bracket is a layout that does not grow with its text.
