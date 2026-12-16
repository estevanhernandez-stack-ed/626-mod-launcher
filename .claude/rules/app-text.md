# Rule: the App's sentences come from the table

Any sentence or label a person reads in the App comes from `src/ModManager.App/Strings/en-US/Resources.resw`. Never a
literal in XAML or code. Spec: `docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md`. Sibling of `core-text.md`.

- XAML uses `x:Uid`. Keys are `<Uid>.<Property>`. An attached property's key names its namespace, and both forms apply live
  (proven 2026-12-14, Settings): `<Uid>.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` and
  `<Uid>.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip`.
- An `x:Uid` is dot-free. Where its control has a dot-free `AutomationId`, the `x:Uid` equals it; otherwise it is `Settings<Thing>`.
- Code uses `Loc.Get`, `Loc.Format` and `Loc.Plural`. A code key is `<Surface>_<Thing>`, with no dots, since dots are `x:Uid`'s.
  `Loc` fails loudly: if the table cannot load, Debug throws and Release logs once and returns keys.
- A sentence lives in the layer that composes it: Core's in `CoreStrings.resx`, the App's in `Resources.resw`.
- Plurals are a family, `<Key>_one` / `<Key>_other` and the rest. Fence 5 checks every category in `Plurals.Required`, per culture.
- A new language goes into `UiLanguage.Shipped`, the manifest and `ShippedUiLanguage` together, with its tables.
- `AutomationId`s are identity and never move to a table.
- Once a culture exists under `docs/l10n/`, a PR that adds or edits English carries that culture's translation (fences 3 and 8): `todo`, translate with `worker-brief.md`, `merge`, `generate`. Fence 8 (`StaleTranslationFenceTests`) fails on a stale translation or a hand-edited generated table.
- A status line the App composes goes through `SetStatus(() => ...)`. Rule: `language-switch.md`.
- Product nouns stay English (fence 6). 626's own feature names are translated (Este, 2026-12-14).

## The fences

| # | Check | Test |
|---|---|---|
| 1 | English prose literals in XAML, per file, equal the baseline | `XamlProseFenceTests.The_App_holds_exactly_the_baseline_of_English_sentences_in_XAML` |
| 2 | Every `x:Uid` has a key in the English table | `XamlProseFenceTests.Every_x_Uid_in_XAML_has_a_key_in_the_English_table` |
| 3 | Each culture holds exactly English's keys (cultures read from disk) | `CatalogFenceTests.The_real_tables_pass_every_fence` via `CatalogFences.MissingKeys` |
| 4 | Whole tokens (`{0}`, `{0:N0}`) match, order free | same, `TokenMismatches` |
| 5 | Every plural category in `Plurals.Required` is present | same, `MissingPluralForms` |
| 6 | The 23 product nouns survive translation, case-sensitive | same, `TranslatedNouns` |
| 8 | No translation is stale against its English, and no generated culture table was hand-edited | `StaleTranslationFenceTests.The_real_tree_has_no_stale_translation` via `StaleTranslationFence.Problems` |

Fences 3 to 6 and 8 run on both the App's tables and Core's.

- `XamlProseFenceTests` holds per-file counts at `tests/ModManager.Tests/Text/app-xaml-prose-baseline.txt`, exactly. A surface PR lowers
  its line in the same commit, and never adds one. `MMB_UPDATE_BASELINE=1` regenerates it, for inspection only. CI never sets it.
- The scanner counts display attributes (`Text`, `Content`, `Header`, `AutomationProperties.Name` and kin) and the text of `TextBlock`,
  `Run` and `Hyperlink`. A value starting `{` is a binding and never counts.

## The App's fences beside the table

- `AppProseFenceTests`: English sentences in App `.cs`, per file, equal `app-prose-baseline.txt`. A `// not-prose: <why>` line is skipped.
- `AppLocKeysTests`: every `Loc` key is in the English table, every `Loc.Plural` has `_one` and `_other`, no dot-free key is dead, and a
  key that is not a string literal fails. Keys with a dot belong to fence 2.
- `AppConversionLedgerTests`: `app-conversion-ledger.txt` holds `Key<TAB>literal` under a `# <file>` header, and the table reproduces it.
  A dotted key's literal is the XAML value, XML-decoded. A plural family ledgers each form by hand.
- Fence 9, `ArgumentCountFenceTests` (scanner: `ArgumentCountScanner`): every `Loc.Format`, `Loc.Plural` and `Core*` call with a literal key
  supplies as many arguments as the English value's highest `{n}` plus 1. A plural counts the count as `{0}`. A lone `args` pass-through
  or a `..` spread is skipped. It reads both tables, so Core's calls are held too.
- Done-test: a surface is done when `XamlProseScanner.CountAll` and `AppCodeScanner.Unkeyed` both reach its kept literals, 0 for
  most. Fence 1 alone cannot see one-word labels. `SettingsHasNoEnglishTests` is the per-surface done-test: one row per surface in its
  `Surfaces` table (Settings and the nine small dialogs so far). Settings credits are built from `Settings_Credits`.
- Fence 7, `XUidKeyPropertyTests`: every `<Uid>.<Property>` key in the table (and the two bracketed attached forms) names a property the
  element carrying that `x:Uid` has, from an explicit per-element table in the test. A property the element lacks throws when the XAML loads, and
  no walk sees it. A new element type or property is added to the table only after checking the WinUI docs.
