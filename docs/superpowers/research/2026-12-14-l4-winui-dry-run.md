# L4 dry run on 626 (item 6)

> Provenance: copied from the Vibe-Lingual run folder `docs/cart-runs/2026-12-15-l4-winui-writer/` (`l4-dry-run.md`). The manifest (`l4-dry-run-manifest.json`) stays there. Commands and worktree paths below refer to that run.

Result: the writer reads 626 as stack `winui`, adapter `winui-resw`. The dry run touched nothing in 626. After one writer fix, rows + staged (492) equal `CountAll` (492) on every file.

## Commands

Run from the item 6 worktree (`C:/Users/estev/.cwt/vibe-lingual-l4-winui-writer/06`, branch `cart/l4-winui-writer--06-dry-run-626`). Inventory and scratch live outside 626.

```
node plugins/vibe-lingual/engine/cli.mjs detect  C:/Users/estev/Projects/626-mod-launcher
node plugins/vibe-lingual/engine/cli.mjs scan    C:/Users/estev/Projects/626-mod-launcher --inventory <scratch>/inventory.json
node plugins/vibe-lingual/engine/cli.mjs extract C:/Users/estev/Projects/626-mod-launcher --inventory <scratch>/inventory.json --dry-run --uid-policy automationId-first --manifest docs/cart-runs/2026-12-15-l4-winui-writer/l4-dry-run-manifest.json
```

- detect: `app.stack = winui`, `existingI18n.lib = resw`, 30 XAML files, `src/ModManager.App/ModManager.App.csproj`, resw `src/ModManager.App/Strings/en-US/Resources.resw`.
- Final scan: 492 sites in 27 files.
- Final extract summary: `winui, dry-run: 27 file(s) would change, 466 entrie(s), 26 site(s) staged (uid-collision 26)`. Exit 0. The adapter is `winui-resw` (the summary names `winui`; the registry resolves it).
- No `.vibe-lingual/config.json` exists in 626 and none was written. `--uid-policy automationId-first` came from the CLI. No `--config` flag was needed, so none was added.

## Zero writes in 626

- `git status --porcelain` before and after: identical, `?? docs/cart-runs/` only.
- sha256 of the 30 tracked `.xaml` files before and after: identical (the sorted hash lists have the same sha256, `dd99762ab46c343f...`).
- No `.vibe-lingual/` directory in 626. No dotnet run, no build, no git state change in 626.

## Totals (after the fix)

| Measure | Value |
|---|---:|
| XAML files in 626 | 30 |
| Files that would change | 27 |
| Rows (resw entries) | 466 |
| Distinct x:Uid | 349 |
| Staged sites | 26 |
| Rows + staged | 492 |
| `CountAll` (my recompute, see below) | 492 |
| Fence 1 baseline (prose-shaped) | 361 |
| Key collisions with the existing 179 resw keys | 0 |
| Duplicate keys inside the manifest (also case-insensitive) | 0 |

Rows by property: Text 148, Content 79, ToolTipService.ToolTip 79, AutomationProperties.Name 71, Header 34, PlaceholderText 20, CloseButtonText 18, PrimaryButtonText 14, SecondaryButtonText 3 (466).

Staged by reason: `uid-collision` 26. No other reason occurs on 626 (`no-text-property`, `inline-content`, `property-element`, `not-sole-content`, `setter-value`, `bound-uid`, `uid-invalid`, `uid-unnameable`: 0 each).

## The 493 against 492

The plan quotes 493 for `CountAll`. I could not run dotnet, so I recomputed `CountAll` by two independent routes with the scanner's own rules (display attributes, `TextBlock`/`Run`/`Hyperlink` text, no leading `{`, at least one letter): a node regex walk and `System.Xml.Linq.XDocument` in PowerShell (read only). Both give 492 on this working tree (`docs/l4-spec`). The same code gives 361 prose-shaped, which equals the sum of the fence 1 baseline exactly. So the 1-literal difference is in the quoted 493 (a stale number or a different tree), not in the writer. I cannot name which literal it is without running 626's test.

## Per file

Rows and staged come from the manifest. Baseline is the fence 1 count (`app-xaml-prose-baseline.txt`). The gap between baseline and `CountAll` is always one-word or short labels that fence 1 cannot see (`LooksLikeProse` needs a space and 2 words). `App.xaml`, `SettingsDialog.xaml` (61 x:Uid already, 0 literals) and `Styles/SquaredControls.xaml` have 0 literals and no baseline line.

| File | Rows | Staged | Fence 1 baseline | CountAll | Gap |
|---|---:|---:|---:|---:|---|
| AddGameDialog.xaml | 47 | 0 | 42 | 47 | rows+staged = CountAll; 5 one-word labels (no space or under 2 words) fence 1 cannot see |
| CharacterEditDialog.xaml | 18 | 0 | 6 | 18 | rows+staged = CountAll; 12 one-word labels (no space or under 2 words) fence 1 cannot see |
| DiscoveryReviewDialog.xaml | 6 | 0 | 4 | 6 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| Frameworks/FrameworkInstallDialog.xaml | 7 | 0 | 5 | 7 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| Frameworks/FrameworkUnrecognizedNudgeDialog.xaml | 8 | 0 | 7 | 8 | rows+staged = CountAll; 1 one-word labels (no space or under 2 words) fence 1 cannot see |
| GameSetupDialog.xaml | 29 | 1 | 23 | 30 | rows+staged = CountAll; 7 one-word labels (no space or under 2 words) fence 1 cannot see |
| HintBar.xaml | 2 | 0 | 2 | 2 | rows+staged = CountAll; baseline equal |
| IdentifyReviewDialog.xaml | 8 | 0 | 6 | 8 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| IniEdit/IniEditorDialog.xaml | 7 | 0 | 5 | 7 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| LibraryCheckDialog.xaml | 12 | 0 | 7 | 12 | rows+staged = CountAll; 5 one-word labels (no space or under 2 words) fence 1 cannot see |
| LibraryView.xaml | 21 | 5 | 22 | 26 | rows+staged = CountAll; 4 one-word labels (no space or under 2 words) fence 1 cannot see |
| MainWindow.xaml | 101 | 9 | 76 | 110 | rows+staged = CountAll; 34 one-word labels (no space or under 2 words) fence 1 cannot see |
| ManualMatchDialog.xaml | 8 | 0 | 6 | 8 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| NewThemeDialog.xaml | 11 | 0 | 8 | 11 | rows+staged = CountAll; 3 one-word labels (no space or under 2 words) fence 1 cannot see |
| NexusCatalogDialog.xaml | 9 | 0 | 6 | 9 | rows+staged = CountAll; 3 one-word labels (no space or under 2 words) fence 1 cannot see |
| NexusCatalogView.xaml | 19 | 8 | 19 | 27 | rows+staged = CountAll; 8 one-word labels (no space or under 2 words) fence 1 cannot see |
| NexusModDetailDialog.xaml | 13 | 0 | 10 | 13 | rows+staged = CountAll; 3 one-word labels (no space or under 2 words) fence 1 cannot see |
| PatchDayDialog.xaml | 5 | 0 | 5 | 5 | rows+staged = CountAll; baseline equal |
| ProfilesDialog.xaml | 12 | 0 | 6 | 12 | rows+staged = CountAll; 6 one-word labels (no space or under 2 words) fence 1 cannot see |
| SafeClearDialog.xaml | 11 | 1 | 11 | 12 | rows+staged = CountAll; 1 one-word labels (no space or under 2 words) fence 1 cannot see |
| SaveOfferDialog.xaml | 9 | 0 | 9 | 9 | rows+staged = CountAll; baseline equal |
| SavesDialog.xaml | 58 | 1 | 43 | 59 | rows+staged = CountAll; 16 one-word labels (no space or under 2 words) fence 1 cannot see |
| Tools/ToolConfigureDialog.xaml | 10 | 0 | 6 | 10 | rows+staged = CountAll; 4 one-word labels (no space or under 2 words) fence 1 cannot see |
| Tools/ToolsPanel.xaml | 15 | 1 | 12 | 16 | rows+staged = CountAll; 4 one-word labels (no space or under 2 words) fence 1 cannot see |
| UpdateModsDialog.xaml | 7 | 0 | 5 | 7 | rows+staged = CountAll; 2 one-word labels (no space or under 2 words) fence 1 cannot see |
| UpdatesView.xaml | 7 | 0 | 4 | 7 | rows+staged = CountAll; 3 one-word labels (no space or under 2 words) fence 1 cannot see |
| Vortex/VortexTakeoverDialog.xaml | 6 | 0 | 6 | 6 | rows+staged = CountAll; baseline equal |
| **Total** | 466 | 26 | 361 | 492 | 492 sites vs 492 |

## Staged sites (26, all uid-collision)

Two elements in one file would get the same generated x:Uid, so the second stays whole (KTD-8: never suffixed). The first element of each pair is keyed. Per file: GameSetupDialog 1, LibraryView 5, MainWindow 9, NexusCatalogView 8, SafeClearDialog 1, SavesDialog 1, ToolsPanel 1. They are the badge, tooltip and button text inside DataTemplates (for example `BAN RISK`, `Play`, `Update available`, `Get`, `LOADER`, `VARIANT`). 626's glue treats them as by-hand work.

## Watch items

- Plain `ToolTip="..."`: 0 occurrences in 626's XAML. Every tooltip is `ToolTipService.ToolTip`, and all 79 rows carry the `[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip` form. The writer's `<uid>.ToolTip` (no namespace) path has no live case here. It stays a latent trap for other WinUI apps.
- `AutomationProperties.Name` rows carry `[using:Microsoft.UI.Xaml.Automation]`.
- Collisions with `Resources.resw`: none of the 466 keys exists in the 179 current keys.
- No source `x:Uid` in a file the writer scans (only `SettingsDialog.xaml` has them, and it has no literals).

## uidPrefix differences

No config in 626, so the CLI used `defaultPrefix` (strip one trailing `View`, `Dialog`, `Page` or `Window`). The three 626 overrides compare like this:

| File | defaultPrefix | 626 override | Differs |
|---|---|---|---|
| `MainWindow.xaml` | `Main` | `Main` | no |
| `LibraryView.xaml` | `Library` | `Library` | no |
| `Tools/ToolsPanel.xaml` | `ToolsPanel` | `Tools` | yes |

Only `ToolsPanel` differs. 13 of its 15 keys use the generated prefix (`ToolsPanelConfigure`, `ToolsPanelClickToLaunch`); with the override they become `ToolsConfigure`, `ToolsClickToLaunch`. 626's run must write `uidPrefix` for `Tools/ToolsPanel.xaml` in its config before the real extract (or copy this manifest after the same change). Keys taken from a literal AutomationId do not use a prefix.

## Writer fixes (commit `dce516c`, in the worktree)

The first dry run (before the fix) gave 445 rows + 26 staged = 471 against 492. Two writer bugs, each with failing tests first:

1. The WinUI scan used the JS heuristics. `isIdentifierShaped` drops ALL-CAPS words (`MODS`, `VIG`, `TOOLS`, `INI`), the path placeholder `C:\...\YourGame` (contains a dot), and the 1-2 char floor drops `Content="SP"` / `"MP"`. 23 real labels were lost in 5 files (CharacterEditDialog 8, MainWindow 10, ToolsPanel 3, AddGameDialog 1, UpdatesView 1). Fix: `scanXamlFileDetailed(rel, text, { stack: 'winui' })` keeps any literal with a letter. Element text keeps the 1-2 char floor, so inline fragments like `or` between two inlines still stage as before. `scanXaml` and `transformWinUiSource` pass the stack. WPF passes nothing and is unchanged.
2. `<x:Boolean>True</x:Boolean>` (2 in `SquaredControls.xaml`) was read as copy and staged `no-text-property`. Fix: `Boolean`, `Double`, `Int32`, `Int64`, `Single` join `VALUE_ELEMENTS`. This applies to WPF too and changes no fixture.

Tests: `tests/scan-winui.test.mjs` (labels with and without the stack option, `x:Boolean/Double/Int32`), `tests/winui-transform.test.mjs` (ALL-CAPS and two-letter label keyed). Full suite 22 suites, 440 tests, green. WPF and JS fixtures untouched.

## Carries

- Config `adapter` enum still lacks `winui-resw` (item 5's note); the CLI dispatches by stack, so the dry run did not need it.
- The manifest in this folder was produced with `--dry-run`: its `rows` and `staged` are what 626's `apply-xaml-manifest.ps1` reads. It carries `schemaVersion: 1`, `dryRun: true`. A real run in 626 should regenerate it after the `Tools` prefix override.

## Applied to 626's ledger (scratch)

Result: `scripts/apply-xaml-manifest.ps1` adds 466 ledger lines under 27 new headers to a scratch copy of the App ledger. It makes no other change. The real ledger, baseline and XAML in 626 were not touched.

Command, with scratch copies of the ledger and baseline and `-NoBaseline`:

```
pwsh -NoProfile -File scripts/apply-xaml-manifest.ps1 -Manifest <Vibe-Lingual run folder>/l4-dry-run-manifest.json -Ledger <scratch>/app-conversion-ledger.txt -Baseline <scratch>/app-xaml-prose-baseline.txt -NoBaseline -Report <scratch>/staged.txt
```

- Baseline: skipped on purpose. The XAML is unchanged, so regenerated counts would match today's baseline and prove nothing.
- Ledger lines added: 466 (171 lines became 664, which includes the 27 header lines).
- Headers added: 27 (one per changed XAML file; 10 headers already existed and none gained rows).
- Staged: 26 sites, all `uid-collision` (the list is in "Staged sites" above and matches the script's report).
- `CountAll` measures 492, not 493. The 493 in the plan is stale. Rows plus staged (466 + 26) equal 492.

Refusal on the first run: exit 1, nothing written. The script refuses a row whose literal holds a line break or tab. Two `FrameworkUnrecognizedNudgeDialog` rows have a multi-line literal:

- `FrameworkUnrecognizedNudgeThisZipLooks.Text`
- `FrameworkUnrecognizedNudgeIfYouWant.Text`

This manifest predates a writer fix for multi-line text. The fixed writer single-spaces those two literals, so the real run will not hit this refusal. To get the numbers above, a scratch copy of the manifest had whitespace runs in those two literals collapsed to one space. The manifest in Vibe-Lingual is unchanged. The second run exited 0.
