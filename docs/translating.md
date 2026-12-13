# Translating Asura

Asura ships in English and 26 other languages. This page is for anyone who
changes the app's text or a translation, people and agents alike. The design
behind it is in [i18n-plan.md](i18n-plan.md) and ADR 0062.

## Where the text is

Every message lives in `src/Asura.Core/Vocabulary`, one `.resx` file per area
of the app (`Git.resx`, `Settings.resx`, 16 in all). The file without a
language in its name is English and is the source. Each language has its own
file beside it: `Git.de.resx`, `Git.zh-Hans.resx`.

| File | What it holds |
| --- | --- |
| `<Area>.resx` | The English messages, each with a `<comment>` for translators |
| `<Area>.<language>.resx` | That language's translation of every message |
| `<Area>Text.g.cs` | Typed members generated from the English file; never edited by hand |
| `glossary.csv` | The term each language uses for a product concept, and names that stay as written |
| `translations.lock` | A hash of the English text each message was translated from |

Code reads a message through the generated members (`GitText.StashTitle`), and
views through `{x:Static v:GitText.StashTitle}`.

## Changing text

**A new message.** Add it to the English file with a comment that says where
it appears and what its placeholders hold. Add its translation to all 26
language files in the same change. Then regenerate and record it:

```sh
./.dotnet/dotnet run --project tools/Asura.Vocabulary
python3 scripts/check-translations.py --accept
```

**Rewording English.** Update the 26 translations of that message to say the
same thing as the new English, then run `check-translations.py --accept`. The
check fails until you do, because a translation made from the old sentence may
now be wrong. If the change does not alter the meaning (a typo, a comma), the
translations can stay as they are; accept it and say so in the commit.

**Removing a message.** Delete it from the English file and from every
language file, regenerate, and accept.

**Fixing one translation.** Edit the language file. Nothing else changes.

## Rules for a translation

- Keep every placeholder the English has, with the same name: `{name}`,
  `{count, number}`. Their order is free.
- A `{count, plural, …}` message needs every plural form the language has:
  `one`, `few`, `many` and `other` in Russian, only `other` in Japanese. The
  rules per language are in `PluralRules.cs`. `=0` and `=1` are for sentences
  that read differently at exactly that number.
- A `{kind, select, …}` message keeps the English branch keys. Only the text
  inside each branch is translated.
- Use the glossary's term for a product concept, in whatever grammatical form
  the sentence needs. Names marked "do not translate" (Git, Docker, Tailscale)
  stay in Latin letters.
- Follow the language's own typography: its quotation marks, its apostrophe
  (Ukrainian uses ’, never '), no space before a colon unless the language
  wants one.
- Text that both the model and a person read stays English. The plan lists it.

## Checks

`./scripts/check.sh` runs all of these except the last:

| Check | What it catches |
| --- | --- |
| `scripts/check-translations.py` | A message a language does not translate; English that changed after it was translated |
| `scripts/check-glossary.py` | A term translated two ways, a product name transliterated, a glossary cell the language does not use |
| `VocabularyContractTests` | A placeholder or key the English does not have, a message that does not parse, a language without a plural rule, a language missing from `Info.plist` or the Linux desktop entry |
| `scripts/check-ui-copy.py` | English that breaks the [writing guide](ui-writing-guide.md) |
| `scripts/check-ui-literals.py` | Text in a view or view model that is not in the vocabulary |
| `scripts/check-design-qa-locales.sh` | Text that fits in English and not in another language |

The packaging scripts also run `check-translations.py --shipped-in <build>`,
which fails a Linux publish or a macOS executable that does not carry every
language's resources.

The last check in the table draws every Design QA capture in English and in
each language and compares the layouts. It takes about half an hour for all
languages, so it is run on demand: after changing a view, or after changing
translations, for the languages touched.

```sh
./scripts/check-design-qa-locales.sh            # every language
./scripts/check-design-qa-locales.sh de ru ja   # these three
```

It reports a place when a label ends in an ellipsis, runs past its box, is
broken in the middle of a word, has ink cut off by whatever clips it, or
pushes a control out of its row, and English does not.
`ASURA_DESIGN_QA_ROUTES="settings-about git-conflict"` draws only those
routes, which takes seconds and is the way to check one view.

Captures at an enlarged text size (`…-scale-200`, `…-scale-250`) are not
compared. They hold English to its layout at those sizes; long words at 250%
need a layout that reflows for text size, which is separate work.

Fix the view so the text has room (let it wrap, let the column grow,
or shorten the translation if it is longer than it needs to be). A place that
is right as it is goes in `tools/Asura.DesignQa/locale-layout-allowlist.txt`
with the reason.

## Adding a language

1. Add its name to `ProductionLanguages` in `LocaleResolution.cs`.
2. Add its plural rule, for whole numbers and for fractions, to `PluralRules.cs`.
3. Add a column to `glossary.csv` and fill every cell.
4. Translate all 16 areas.
5. Add it to `CFBundleLocalizations` in `tools/Asura.Packaging/MacOS/Info.plist.template`,
   and to the `GenericName`, `Comment` and `<summary>` entries in `assets/linux`.
6. If Chromium names the language differently, map it in `BrowserEngineLocale.cs`.
7. Run `./scripts/check.sh --full` and `./scripts/check-design-qa-locales.sh <language>`.

The contract tests fail until steps 1 to 6 agree with each other.
