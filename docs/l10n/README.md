# Translating a culture

This folder holds the inputs of the translation pipeline: `glossary.json`, `voice.md`, `worker-brief.md` and `review-rules.md`. Per-culture work lives in `docs/l10n/<culture>/`. The generated tables are never edited by hand.

The tool is `tools/L10n`. Run it as `dotnet run --project tools/L10n -- <command> --culture <tag>`. It finds the repo root itself. `--root <dir>` overrides that.

## The order

1. `todo`: list what the culture still needs.
2. Translate: dispatch workers with `worker-brief.md`. This is a step, not a command.
3. `merge`: take the workers' work files into `docs/l10n/<culture>/`.
4. Review: an Opus session checks each chunk against `review-rules.md`. This is a step, not a command.
5. `apply`: take the review verdicts and fix the entries.
6. `generate`: write the culture's tables.
7. Test: run the Release suite.

`export` makes the dataset for the Translation Verification tool. See "Review" below.

## The commands

### todo

Lists the entries that are missing or stale. With `--out`, it writes a work file for workers instead. Without `--out` it prints counts: one line per group, where a group is the first PascalCase word of the key (`SettingsAgentToolSetUp.Content` counts under `Settings`), or one line for the prefix when `--surface` is given.

`--surface <prefix>` keeps the keys that start with the prefix: ordinal, case counts. `Settings` takes `Settings_Backdrop` and `SettingsAgentToolSetUp.Content`. `Settings_` takes only the first. `--max <n>` and `--skip <n>` cut the matches, in ordinal key order, into chunks: `--surface Main --max 150`, then `--surface Main --skip 150 --max 150`. A prefix that no English key starts with, a `--skip` past the end and a `--max` below 1 each print a reason and exit 1.

    dotnet run --project tools/L10n -- todo --culture de-DE --surface Settings --max 150 --out dist/l10n/work/de-DE-Settings-1.json

The work file has one item per entry. Workers write only the `text` field.

### merge

Merges a finished work file. It refuses an item whose `en` hash moved or whose key English does not hold. It lists each refusal and exits 1 if there is any.

    dotnet run --project tools/L10n -- merge --culture de-DE --in dist/l10n/work/de-DE-Settings.json

### export

Writes the dataset for the verifier, in the `fields` shape with `profile: "626-ui"`. `--all` includes entries that are already reviewed. `--surface`, `--max` and `--skip` work as in `todo`. A chunked dataset is named `<culture>-<surface>-skip<n>-max<n>.json` in `dist/l10n/`.

    dotnet run --project tools/L10n -- export --culture de-DE --surface Settings --all

### apply

Reads verdicts and applies the fixes. Each result names its `language` as the culture's tool code (`de`, `ru` or `zh-hans`) or its tag (`de-DE`, `ru-RU`, `zh-Hans`), and its `field` as the dataset has it (`app:<key>` or `core:<key>`). A result with any other language is refused with a reason, never skipped. It is a dry run until you add `--write`. Refusals and entries that need a hand fix exit 1.

    dotnet run --project tools/L10n -- apply --culture de-DE --verdicts dist/l10n/work/de-DE-Settings-verdicts.json --write

### generate

Writes `Strings/<culture>/Resources.resw` for the App and `CoreStrings.<culture>.resx` for Core. It refuses if any entry is missing, empty or stale.

    dotnet run --project tools/L10n -- generate --culture de-DE

## Review

The probe of 2026-12-15 ruled for the Opus fallback in all three cultures (`de-DE`, `ru-RU`, `zh-Hans`). The Translation Verification tool cannot read a local dataset. It has no UI-copy rubric, it does not handle plural forms, and it has no `zh` code. Its open issue is translation-verification #13.

So an Opus session reviews each chunk against `review-rules.md`. A chunk is one surface of up to about 150 keys. The session writes verdicts in the tool's JSON schema, and `apply` takes them as they are. Each result's `language` is the tool code (`de`, `ru`, `zh-hans`) or the culture tag, and its `field` is the id the dataset gives (`app:<key>` or `core:<key>`). The tool path waits on #13. The probe is in `docs/superpowers/research/2026-12-15-l6-verifier-probe.md`.

## Test

Never run bare `dotnet test` at the repo root. Run the Release suite:

    dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path <scratch folder>

These fences guard a culture. The rules are in `.claude/rules/app-text.md` and `.claude/rules/core-text.md`.

| Fence | What it checks |
|---|---|
| 3 | Each culture holds exactly English's keys. |
| 4 | Whole tokens (`{0}`) match, in any order. |
| 5 | Every plural category in `Plurals.Required` is present. |
| 6 | The product nouns survive translation. |
| 7 | Every `x:Uid` property key names a property its element has. |
| 8 | No translation is stale, and no generated table was hand-edited. |
| 9 | Every `Loc` and `CoreText` call supplies the holes its English value has. |

## When English changes

Once a culture exists, a PR that adds or edits English carries that culture's translation: `todo`, translate, `merge`, `generate`. Fence 8 fails the PR if it does not.
