# Rule: the App's sentences come from the table

Any sentence or label a person reads in the App comes from `src/ModManager.App/Strings/en-US/Resources.resw`. Never a
literal in XAML or code. Spec: `docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md`. Sibling of `core-text.md`.

- XAML uses `x:Uid`. Keys are `<Uid>.<Property>`. An attached property's key is
  `<Uid>.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` (L3c proves it).
- Code uses `Loc.Get`, `Loc.Format` and `Loc.Plural`. A code key is `<Surface>_<Thing>`, with no dots, since dots are `x:Uid`'s.
- A sentence lives in the layer that composes it: Core's in `CoreStrings.resx`, the App's in `Resources.resw`.
- Plurals are a family, `<Key>_one` / `<Key>_other` and the rest. Fence 5 checks every category in `Plurals.Required`, per culture.
- A new language goes into `UiLanguage.Shipped`, the manifest and `ShippedUiLanguage` together, with its tables.
- `AutomationId`s are identity and never move to a table.
- Product nouns stay English (fence 6). 626's own feature names are translated (Este, 2026-12-14).

## The six fences

| # | Check | Test |
|---|---|---|
| 1 | English prose literals in XAML, per file, equal the baseline | `XamlProseFenceTests.The_App_holds_exactly_the_baseline_of_English_sentences_in_XAML` |
| 2 | Every `x:Uid` has a key in the English table | `XamlProseFenceTests.Every_x_Uid_in_XAML_has_a_key_in_the_English_table` |
| 3 | Each culture holds exactly English's keys (cultures read from disk) | `CatalogFenceTests.The_real_tables_pass_every_fence` via `CatalogFences.MissingKeys` |
| 4 | Whole tokens (`{0}`, `{0:N0}`) match, order free | same, `TokenMismatches` |
| 5 | Every plural category in `Plurals.Required` is present | same, `MissingPluralForms` |
| 6 | The 23 product nouns survive translation, case-sensitive | same, `TranslatedNouns` |

Fences 3 to 6 run on both the App's tables and Core's.

- `XamlProseFenceTests` holds per-file counts at `tests/ModManager.Tests/Text/app-xaml-prose-baseline.txt`, exactly. A surface PR lowers
  its line in the same commit, and never adds one. `MMB_UPDATE_BASELINE=1` regenerates it, for inspection only. CI never sets it.
- The scanner counts display attributes (`Text`, `Content`, `Header`, `AutomationProperties.Name` and kin) and the text of `TextBlock`,
  `Run` and `Hyperlink`. A value starting `{` is a binding and never counts.
- Fence 1 counts prose shape only and cannot see one-word labels, so a zero line does not mean a surface is done. A surface is done when
  `XamlProseScanner.CountAll` reaches its kept literals (Settings: 77 today, 5 credit names and licenses when done).
