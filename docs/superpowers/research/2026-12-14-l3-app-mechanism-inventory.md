# L3 inventory: the App mechanism and its fences, one surface

Research for roadmap item L3 (`docs/roadmap.md:97`), 2026-12-14, master `d31fab66`. Every number below was read from the
tree or measured. "Not found" means a search came back empty. Nothing in the repo was changed except this file.

## Result

L3 is bigger than the roadmap line reads, in three places the line does not name.

1. **Turning ICU on changes `CurrentCulture` for the whole App, not only what `CultureInfo("de-DE")` allows.** Under
   invariant mode `CurrentCulture` is the invariant culture. With ICU it becomes the Windows region. The bootstrap must
   set `CurrentCulture` and `CurrentUICulture` together, from a shipped language, or an English sentence gets a
   Windows-region month name (the problem L2 recorded). See section 1 and section 3.
2. **"Follow Windows" cannot mean "use the Windows display language".** No translation ships in L3. A French Windows
   would get French dates inside English sentences. The setting must resolve to the nearest shipped language, and fall
   back to English.
3. **The Settings surface holds 77 XAML display literals and about 96 C# prose segments, and 8 of the C# ones are
   inline plurals** (`file{(n == 1 ? "" : "s")}`). The plural helper is not the hard part; Core already has one.
4. **Core's `Plurals` already covers the wave-one languages** (en, de, ru, zh). The App reuses it. Nothing is ported
   from RoRoRo except fence shapes.
5. **A test cannot read the built Store manifest in the normal suite.** The built manifest exists only inside the
   `.msix` that `release-msstore.yml` produces. The suite can pin the source `Package.appxmanifest`. The built-manifest
   check belongs in that workflow.

## 1. InvariantGlobalization

| Where | Value | Evidence |
|---|---|---|
| Repo-wide default | `true` | `Directory.Build.props:8` |
| `external/626-mod-plugins` | `true` (own props) | `external/626-mod-plugins/Directory.Build.props:8` |
| `tests/ModManager.Tests` | `false` (L2 override) | `tests/ModManager.Tests/ModManager.Tests.csproj:9`, with the reason beside it |
| Every other project | inherits `true` | no override found in any `.csproj` |

Projects that inherit `true`: `ModManager.App`, `ModManager.Core`, `ModManager.Mcp`,
`ModManager.Plugins.Abstractions`, `tools/ManifestMiner`, `tests/ManifestMiner.Tests`,
`tests/ModManager.App.NexusValidate.Tests`. The flag only takes effect in a host (an exe or a test host), because it
lands in `runtimeconfig.json`. The three libraries inherit it with no effect.

**Which must keep it on.** `ModManager.Mcp` (ruling D, the agent tool stays English: `McpCulture.Pin()` is its first
statement, `src/ModManager.Mcp/Program.cs:6`, and it never builds a named culture). `ManifestMiner` and its tests have no
reason to change. `NexusValidate.Tests` source-links `AppSettingsService.cs` and `AppSettingsFile.cs` with no Core
reference (`ModManager.App.NexusValidate.Tests.csproj:28-44`), so it stays on and its linked files must stay free of
WinUI and of any culture API that needs ICU.

**Today's behavior.**
- `CoreText` works under invariant: `Get` reads `ResourceManager.GetString(key, CurrentUICulture)`; the UI culture is
  the invariant one, so it always returns the neutral table (`src/ModManager.Core/Text/CoreText.cs:51-52`).
- `CultureTestEnvironment` runs as a module initializer and pins UI and formatting cultures to invariant, because the
  test host has ICU on and would otherwise follow the machine (`tests/ModManager.Tests/Text/CultureTestEnvironment.cs`).

**What throws under invariant** (probe built in the scratchpad, .NET 10, `InvariantGlobalization=true`):

| Call | Invariant on | ICU on |
|---|---|---|
| `new CultureInfo("de-DE")` | `CultureNotFoundException`: "Only the invariant culture is supported in globalization-invariant mode" | `de-DE` |
| `CultureInfo.GetCultureInfo("de-DE")`, `CreateSpecificCulture`, `new CultureInfo("de")`, `new CultureInfo("zh-Hans")` | same exception | work |
| Assign `CurrentUICulture = new CultureInfo("de-DE")` | same exception (the `new` throws first) | works |
| `new CultureInfo("xx-garbage")` | same exception | `CultureNotFoundException`: "Culture is not supported" |
| `CultureInfo.CurrentCulture` read | invariant (empty name) | Windows region (`en-US` on Neb) |

Two consequences. The bootstrap must catch `CultureNotFoundException` (an unknown language in `app-settings.json` is
reachable by hand-editing). And turning ICU on changes `CurrentCulture` for code that never touches a named culture.

**Culture-sensitive formatting that moves with ICU** (measured from the tree):
- 12 `ToString("<format>")` calls that write names to disk with a date format (`yyyyMMdd-HHmmss` and similar):
  `RestorePointService.cs:30`, `RestorePointOrchestrator.cs:658`, `Scanner.cs:230`, `FrameworkInstaller.cs:132`,
  `DamagedFiles.cs:47`, `PluginsTxtFile.cs:66`. On a non-Gregorian-calendar region (th-TH, ar-SA) these would write
  other years. `"O"` and `"o"` are culture-safe. Fix: pass `CultureInfo.InvariantCulture`. Those 6 are the ones that
  matter; the rest are `Guid.ToString("N")`, which is safe.
- About 39 interpolations with a format specifier (`{x:N0}`, `{x:F1}`), 27 in the App and 12 in Core. With a language
  set, they follow it, as ruling C wants. For example `SettingsDialog.xaml.cs:155` `{manifest.TotalFiles:N0}`.
- 7 `DateTime.TryParse(x, null, ...)` and `int.TryParse(x, out ...)` calls that parse with `CurrentCulture`
  (`UpdateChecker.cs:67`, `RemoteManifestSource.cs:81`, `PluginFeedSource.cs:240`, `ProfileReport.cs:119`,
  `OffBoardingHydrator.cs:207`, `SavesDialog.xaml.cs:891`, `ModSiteUrl.cs:35`). The date ones use `RoundtripKind` on
  ISO text and are safe. Not a blocker; list them for the review.
- 4 sites kept `"MMM d"` invariant with a comment "until L3 sets CurrentCulture":
  `KnownGood.cs:33`, `GameStateStrip.cs:357`, `BrokenModLogs.cs:90`, `MainViewModel.cs:2241`. Two more use
  `CurrentCulture` explicitly (`LaunchVerification.cs:93` "d MMMM", `RestoreJournal.cs:91` "g"). Ruling C says all
  six follow the UI language. L3 decides whether it flips the four invariant ones; L2's plan said it would.

## 2. Culture-sensitive comparisons

The roadmap names 7 files. The tree has more. Search covered `src/ModManager.App`, `.Core`, `.Mcp`: `StartsWith`,
`EndsWith`, `IndexOf`, `LastIndexOf`, `Contains`, `string.Compare`, `CompareTo`, `ToLower`, `ToUpper`, `CurrentCulture*`,
`OrderBy`, `ThenBy`, `Sort`, `Max`, `Min`, `Comparer<string>`. No `ToLower()` or `ToUpper()` exists (the code uses the
`Invariant` forms). `string.Contains(string)` is ordinal already. A `char` argument is ordinal already.

**A. Culture-sensitive `StartsWith`/`EndsWith` with a string and no comparer: 12 sites in 9 files.**

| File | Lines | Count | On roadmap? | Note |
|---|---|---|---|---|
| `Core/Tools/ToolDetector.cs` | 66, 67, 68 | 3 | yes | `lower` is already `ToLowerInvariant` |
| `Core/Ue4ssManifest.cs` | 123, 245 | 2 | yes | `TrimStart().StartsWith(";")` |
| `Core/ModSiteUrl.cs` | 23 | 1 | yes | `host.StartsWith("www.")` |
| `Core/PathGate.cs` | 16 | 1 | yes | `n.EndsWith("/")` in a security gate |
| `Core/SaveModInstaller.cs` | 448 | 1 | yes | same shape as PathGate |
| `Core/Scanner.cs` | 1984 | 1 | yes | `.EndsWith(".json")` |
| `Core/Ue4ssLuaInstaller.cs` | 71 | 1 | **no** | `norm.EndsWith("/")` |
| `Core/Intake.cs` | 22 | 1 | **no** | `lower.EndsWith(a)`, `a` a string |
| `Core/SaveModFlow.cs` | 156 | 1 | **no** | `lower.EndsWith(a)` |

None of the 12 changes behavior with `Ordinal`. Every operand is ASCII or already lower-cased. The risk ICU adds is
that linguistic matching ignores zero-width characters, so `"x.pak\u200B".EndsWith(".pak")` becomes true. That matters
most in `PathGate` and `SaveModInstaller`, which are gates.

**B. Culture-sensitive sorts a person sees: 2 sites.**

| File | Line | Code | Does Ordinal change behavior? |
|---|---|---|---|
| `Core/PopularGames.cs` | 63 | `ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)` | Under invariant it is effectively ordinal-ignore-case today. Ordinal keeps today's order. A linguistic sort (ICU) would reorder names with punctuation or accents ("Half-Life", "Pokémon"). The agent tool keeps invariant, so Ordinal also makes the App match what the agent lists. |
| `App/UpdatesView.xaml.cs` | 151 | `ThenBy(s => s.GameName, StringComparer.CurrentCultureIgnoreCase)` | Same. **Not on the roadmap.** |

Decision for the spec: pin both to `OrdinalIgnoreCase` (no change today, matches the agent), or leave them culture
aware on purpose because a person reads the order. The roadmap says Ordinal. A German user would arguably prefer the
linguistic order. This is a product call, not a code one.

**C. Default-comparer string sorts (culture-sensitive under ICU): 4 sites.**
- `Core/IniEdit/IniEditService.cs:47` and `:63`: `OrderByDescending(f => f)` on backup file names
  (`<ini>.<timestamp>.bak`). Same-format timestamps sort the same. Low risk. Switch to `StringComparer.Ordinal`.
- `Core/LuaScan.cs:67` and `:74`: `OrderBy(x => x)` on both sides of a `SequenceEqual`. Consistent on both sides, so
  safe. Switch for clarity.

**D. Already explicit, no action:** `MainViewModel.cs:1506` (`OrdinalIgnoreCase`), `RestorePointRetention.cs:52`
(`CompareOrdinal`), `PluginArchives.cs:84`, and 30-plus `string.Equals(..., Ordinal*)` calls.

Count per file, all categories: `ToolDetector` 3, `Ue4ssManifest` 2, `IniEditService` 2, `LuaScan` 2, and 1 each in
`ModSiteUrl`, `PathGate`, `SaveModInstaller`, `Scanner`, `Ue4ssLuaInstaller`, `Intake`, `SaveModFlow`, `PopularGames`,
`UpdatesView`. Total 20 sites in 14 files. The search reads one line at a time, so a call split across lines would be missed.
Treat 20 as a floor.

## 3. Startup

**Order today** (`src/ModManager.App/Program.cs`):
1. `VelopackApp.Build().SetArgs(args).Run()` (`:25`). Installer hooks can exit the process here.
2. `RedirectedToRunningInstance()` (`:32`). It constructs `new AppSettingsService()` and reads `CloseToTray`, so the
   settings file is already read here, before anything else.
3. `RemoteManifestSource.ApplyCachedAtStartup()` (`:37`). It reads no `CoreText` (grep of `Manifest/` and the source
   found none).
4. `Application.Start(...)` (`:39`) builds `new App()`, which builds the DI host (`App.xaml.cs:28-`); `OnLaunched`
   (`:161`) builds `MainWindow`.

**Settings read.** `AppSettingsService` ctor (`Services/AppSettingsService.cs:164-185`) calls
`AppSettingsFile.Read` on `%APPDATA%\ModManagerBuilder\app-settings.json`. Core owns the format
(`Core/AppSettingsFile.cs`). The snapshot is a positional record (`:10-18`, built at `:86`). It is also read by the
agent (`Mcp/Tools/AppStateTools.cs:32`).

**Language key: not found.** No `language` key, no culture code in the App. `CultureInfo` appears in the App only at
`NexusModDetailDialog.xaml.cs:239` and `MainViewModel.cs:2241`, both invariant.

**Where the bootstrap goes.** After step 1 (so installer hooks never pay for it) and before step 3 and step 4. It can
sit before or after the redirect check; before is cheaper to reason about because the redirect returns early. It must
set, in this order:
- `CultureInfo.DefaultThreadCurrentUICulture` and `DefaultThreadCurrentCulture`, plus the current thread. The default
  properties matter because `CoreText` reads `CurrentUICulture` on any thread, and the App runs work on `Task.Run`
  threads (`App.xaml.cs` startup tasks).
- the MRT override, as the L1 spike found: packaged writes `Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride`
  always, including `""`; unpackaged writes the WinAppSDK `Microsoft.Windows.Globalization...PrimaryLanguageOverride`
  only for a named language and never `""`.
- all of it in one `try`. A throw falls back to English and logs. L1 trap 3 shows why.

The .NET cultures and the MRT override are two separate mechanisms. The override changes what `x:Uid` and
`ResourceLoader` resolve, not `CultureInfo`. `CoreText` and every `ToString` need the .NET half.

**Packaged check: reuse exists.** `AgentToolService.PackageFamilyName()` (`Services/AgentToolService.cs:133-137`) wraps
`Package.Current` in a `try` and returns null when unpackaged. It is `internal static`. Not found: any other helper.

**L1 spike code: gone.** The spike left no code. `PrimaryLanguageOverride` appears in no `.cs`, `.xaml` or script under
`src/`, `tests/` or `scripts/`; only the docs commit `3cb98291` mentions it. No `Strings/` folder, no `.resw`
(`find` over the repo).

**Shared-file constraint.** `AppSettingsService.cs` and `AppSettingsFile.cs` compile inside
`ModManager.App.NexusValidate.Tests` with no WinUI. A `language` property goes there. Culture application code goes in
`Program.cs` or a new App-only file. Adding a member to `AppSettingsSnapshot` changes its constructor, which has one
caller (`AppSettingsFile.cs:86`), and extends the agent's `get_app_settings` output.

## 4. Packaging

**Manifest.** `src/ModManager.App/Package.appxmanifest:34-36`: `<Resources><Resource Language="x-generate" /></Resources>`.
It is used only by `Configuration=Store` (`ModManager.App.csproj:87-108`). No `DefaultLanguage`,
`NeutralLanguage` or `SatelliteResourceLanguages` property exists anywhere (grep of `.csproj`, `.props`, `.targets`).

**Doc conflict.** `docs/release-msstore.md:111-113` tells the reader to leave `x-generate` alone and never hard-code a
language list. L1 trap 1 and L3 reverse that, because one `.resw` makes `x-generate` declare a language. The spec
should update `docs/release-msstore.md` in the same PR.

**Velopack publish.** `scripts/build-velopack-release.ps1:77-90` runs `dotnet publish -c <cfg> -r win-x64
--self-contained true -p:Platform=x64`. `vpk pack` uses `--packId 626ModLauncher` (frozen). `.resw` files compile into
the App's `.pri`, so the publish folder carries them; L1 measured this on a Release publish.

**`TrimWinUiLanguages`** (`ModManager.App.csproj:203-209`): `AfterTargets="Publish"`, includes `$(PublishDir)**\*.mui`,
excludes `$(PublishDir)en-us\**\*.mui`, then `RemoveDir` on each folder that held one. The keep list is the literal
`en-us`. Driving it from a shared list (L1: "driven by the same list as the manifest") means replacing that literal
with an item group. L3 ships no second language, so the list stays `en-us` in L3 and only the mechanism lands.

**Reading the built manifest from a test.**
- Source file: `src/ModManager.App/Package.appxmanifest` is plain XML, walkable from the repo root the way
  `DesignLawTests.cs:224` does. A test can assert there is no `x-generate` and the `Resource` list equals a constant.
- Built file: `AppxManifest.xml` exists only inside `src/ModManager.App/AppPackages/*/ModManager.App_*_x64_Store.msix`
  (gitignored: `.gitignore:9`) after a Store build. No `AppxManifest.xml` sits loose in the tree. `release-msstore.yml:53`
  builds it and `scripts/check-store-seal.ps1` already scans the output, so the built-manifest assertion fits there
  (unzip the `.msix`, read `AppxManifest.xml`, compare the `Resource` set). A test that skips when no `.msix` exists
  would pass on nothing; give it a floor or keep it in the workflow.

## 5. The Settings surface

`SettingsDialog.xaml` is 370 lines. `SettingsDialog.xaml.cs` is 1,355 lines. It is a `ContentDialog`.

**XAML display literals: 77** (letters-only filter; glyph-only strings excluded).

| Attribute | Count |
|---|---|
| `Text` | 31 |
| `Content` | 25 |
| `AutomationProperties.Name` | 12 |
| `ToolTipService.ToolTip` | 6 |
| `PrimaryButtonText`, `CloseButtonText`, `Header` | 1 each |
| **Total** | **77** |

Also present: 0 `x:Uid`, 35 `AutomationProperties.AutomationId` (these stay), 9 bound display strings
(`{x:Bind Timestamp}`, `Detail`, `FolderName` and the `*AutomationName` properties, lines 238-312). `x:Uid` in a
`DataTemplate` row works; the bound ones come from C#.

**C# prose segments in `SettingsDialog.xaml.cs`: about 96 in 93 lines** (shape filter: two or more words; some
double-count a sentence split across lines, for example 404-406 and 793-795). Groups:
- 8 inline plurals, `word{(n == 1 ? "" : "s")}`: lines 150, 154, 362, 364, 366, 454, 536, 1057, 1237. They need `_one` /
  `_other` families.
- 6 record properties with composed accessible names: `RestorePointRow` lines 27-28, `LeftoverRow` lines 38-40 (names
  built as `"Restore the point from " + Timestamp`).
- About 20 status and error lines, several wrapped around `ErrorRemedy.Describe(ex, "Could not open {name}")`
  (lines 1085, 1143, 1218, 1311): the **App passes an English fallback into Core**.
- `KindLabel` (`:975-983`): 4 labels from a `switch`.
- Number and size formatting: `Human()` (`:628`), `{bytes / GiB:F1} GB` (`:989-990`), `{x:N0}` (`:155`).

**What Settings shows from Core, already keyed:** `ErrorRemedy.Describe` (lines 160, 200, 540, 624, 1010, 1085, 1143,
1218, 1311), `ProfileReport.Headline` (`:197`, `:228`), `result.Summary` (`:616`), `ProfileReportText.Human` (`:536`),
`SaveWritePolicy.Refusal` (`:311`), restore-point and Safe Clear text.

**Hard to convert:**

| Item | Where | Why |
|---|---|---|
| About credits sentence split across 9 `Run`s and 3 `Hyperlink`s | `SettingsDialog.xaml:353-364` | A sentence cut into fragments cannot be one key. Needs one sentence with `{0}` holes, or inline-link handling. Names (BenGrn/..., licenses) stay literal. |
| 8 inline plurals | see above | Need plural families, and Russian needs `few` / `many`. |
| English fallback handed to `ErrorRemedy.Describe` | 4 sites | A localized fallback must be resolved by the caller before the call. |
| Sentences built in two or three lines | 404-406, 484-485, 793-795 | One key each, not three. |
| `Human()` size units "KB", "MB", "GB" | `:628`, `:989-990` | L2 carried the unit strings to L3. Decimal separator follows `CurrentCulture` once ICU is on. |
| `Mica`, `Acrylic` | XAML lines for the backdrop `ComboBoxItem`s and the tooltip | Windows material names. Decide: keep English like a product noun, or translate. |
| `AutomationProperties.Name` through `.resw` | 12 literals | `x:Uid` reaches an attached property only with the `[using:Microsoft.UI.Xaml.Automation]` key form. L1 verified `Content` only. Verify before relying on it. |
| Smoke harness matches English labels | `scripts/smoke-run.ps1` (3 `Name '...'` matches; L2's 8a plan names `:1569`) | Keep the harness on English until L7, or key it by `AutomationId`. |

**Product nouns that must stay English** (counts in `SettingsDialog.xaml` / `.cs`): Nexus 11 / 36, Claude 5 / 3,
Mica 2 / 2, Acrylic 2 / 2, 626 1 / 5, MCP 1 / 0, Discord 1 / 0, EA 0 / 3, Steam 0 / 2, Patch Day 0 / 2, Safe Clear 0 / 2.
Also "Claude Code", "Claude Desktop", the repo and license names in About. Many of the `.cs` Nexus hits are identifiers,
not copy.

**L3 couplings carried from L2** (App names that sit inside Core sentences, so a rename in the App drifts the
sentence): "Re-detect" (`7a`), "Play", "Play vanilla", "Stop" (`7b`), "Profiles" (`7c`), the `MainViewModel`
`MRVM:31` name (`8a`), "+ Game" and "+ Add" (`8b`). They live in Core keys, not in Settings, so they are out of the
reference surface but inside L3's "carried to L3" list (`docs/superpowers/specs/2026-12-13-l2-core-text-design.md:227-296`).
Decide in the spec whether L3 or L5 owns them.

## 6. RoRoRo's mechanism

Repo: `C:\Users\estev\Projects\ROROROblox` (master `5a8fe61e`). WPF, so the XAML side differs; the shapes carry over.

| Piece | File | Size | Notes |
|---|---|---|---|
| Plurals | `src/ROROROblox.App/Localization/Plurals.cs` | 51 lines | CLDR integer rules for fr, de, es, pt, ru, pl, en. `Required` table by language. `Category(culture, n)`. Tests: `ROROROblox.Tests/PluralsTests.cs`, 86 lines, theory rows for ru and pl. |
| Loc helper | `.../Localization/Loc.cs` | 44 lines | `Get`, `Format`, `Plural` over `TranslationSource` (a WPF `ResourceManager` wrapper, 60 lines). `Plural` picks `{key}_{category}` and passes the count as `{0}`. The WinUI equivalent is a `ResourceLoader`. |
| Culture bootstrap | `.../Localization/UiCulture.cs` | 104 lines | Tests: `UiCultureTests.cs`, 150 lines. |
| Test isolation | `Tests/MutatesUiCultureCollection.cs` | 12 lines | `DisableParallelization = true`. |

**Core's `Plurals` already covers this** (`src/ModManager.Core/Text/Plurals.cs`, 35 lines): en, de, ru, zh (`Required`
at `:12-18`, `Category` at `:20-34`), ported from RoRoRo in L2 PR 1. It has no `pl`, `fr`, `es` or `pt`, which wave one
does not need. `Plurals.Required` is declared and **never read** (grep of `src` and `tests`: no consumer). The App reuses
`ModManager.Core.Text.Plurals` and the plural fence can be its first consumer. Its tests are 1 theory in
`tests/ModManager.Tests/Text/CoreTextTests.cs:128`. A `zh` row and a `ru` few/many sweep are worth adding.

**RoRoRo's fences, one by one.**

| Fence | RoRoRo file | Vacuity floor | What it got wrong first |
|---|---|---|---|
| Every key in every culture | `CultureKeyParityFenceTests.cs` (138 lines) | 1,000 neutral keys, 6 cultures (`:51-58`); checks both directions | The earlier `LocKeyParityFenceTests` only checked XAML refs against the neutral catalog. 32 keys shipped English in 6 languages (`da1c0e44`). Cultures are now discovered from disk, not listed. |
| No raw prose in XAML display attributes | `NoRawXamlProseFenceTests.cs` (131 lines) | 20 files, 50 text sinks (`:78`, `:101`); a self-test of the scanner | Attribute list is exact `LocalName` match on `Text, Header, Content, ToolTip, Title, PlaceholderText`. It does **not** see `AutomationProperties.Name` (a separate accessible-naming fence covers it). 626 has 12 such literals in Settings alone. |
| Same format tokens in each translation | `scripts/lint-translations.py` (`TOKEN_RE`, `:37-39`, `:117-130`) | none in the script | Python, not xUnit. Compares tokens as a sorted multiset. |
| Every plural category present | named in `Plurals.cs` comments ("drives the lint plural guard") | not found | **Not found** in `lint-translations.py` or the tests (grep for "plural" in the scripts finds only docs). RoRoRo declared the table and never enforced it. |
| Product nouns kept English | `lint-translations.py:35` `PRODUCT_NOUNS` (5 names, case-sensitive) | none | Python only. `BrandNameFenceTests.cs` / `NoVendorNameFenceTests.cs` guard the repo's own name in C# sinks, a different job. |
| Core string boundary | `CoreStringBoundaryFenceTests.cs` | n/a | Banned a member name; seven composers slipped through. L2 already replaced it with shape-based `CoreProseFenceTests`. |

So 2 of the 5 L3 fences have a C# model (keys, raw XAML prose). The other 3 (tokens, plurals, nouns) are new work in C#
or a Python script. 626's L2 fence idioms apply: per-file baseline counts, equality assertions, a planted-fixture
scanner check.

## 7. Tests that can see the App

- No test project has a `ProjectReference` to `ModManager.App` (the WinUI project hangs a bare build; `CLAUDE.md`).
- `tests/ModManager.App.NexusValidate.Tests` (net10.0, invariant on) source-links 4 App/Core files, no Core reference.
- `tests/ModManager.Tests` reads App source as text. Examples: `LibraryHomeReadsTheTableTests.cs:187`
  (`AppReadsTheNoModLaneCaptionWhenShown`: walks up from `AppContext.BaseDirectory` to `src/ModManager.App`, then
  `Assert.Contains` on `MainWindow.xaml.cs`); `DesignLawTests.cs:224` and `:349` (reads the App folder and
  `ModManager.App.csproj`); `BanRiskCallSiteTests`, `BanRiskCopyTests`, `GuideLinksTests`, `SmokeCatalogueTests`.
- Core-side models for the fences: `CoreProseFenceTests.cs:25-45` (repo-root walk, `obj`/`bin` exclusion, per-file
  baseline, `core-prose-baseline.txt`), `CoreTextKeyTests.cs` (keys in the `.resx` vs keys used), `PseudoTable.cs`
  (the "reads the table" pattern, `StateStripReadsTheTableTests` the reference).
- A XAML fence follows that shape: walk to the repo root, `XDocument.Load` each `.xaml`, floor on files scanned.

**The Release `--artifacts-path` trap.** Source-scan tests find the repo by walking up from the test output folder.
With `--artifacts-path <scratch>` outside the repo the walk fails by construction
(`docs/superpowers/plans/2026-12-13-l2-pr3b-display.md:42`). The closing sweep used `--artifacts-path dist/sweep-art`,
inside the repo (`plans/2026-12-14-l2-closing-sweep.md:15`), which works and is gitignored. A live `ModManager.Mcp`
locks the Debug and default Release DLLs, so the new fences need that in-repo path (or to run in CI). Two running
`ModManager.Mcp.exe` processes were present when this inventory ran (PIDs 49144, 47748); no `ModManager.App` was.

## 8. Risks

| Risk | Effect | Mitigation to spec |
|---|---|---|
| ICU on changes `CurrentCulture` globally | Dates and numbers in English sentences follow the Windows region. 4 invariant `"MMM d"` sites, ~39 format-specifier interpolations, 6 on-disk date names change meaning. | Set both cultures in the bootstrap from a shipped language. Pass `InvariantCulture` at the 6 on-disk date names. |
| "Follow Windows" resolves to an unshipped language | French dates in an English sentence (L2's stated problem). | Resolve to the nearest shipped language, else English. |
| Bootstrap throws | App never starts (L1 trap 3 did exactly this). | One `try`, catch `CultureNotFoundException` and `COMException`, fall back and log through `AppDiagnostics`. |
| Packaged override is sticky | A package keeps German after the setting is cleared. | Packaged build writes the `Windows.Globalization` override every launch, including `""`. |
| `x-generate` plus any new `.resw` | The Store manifest declares a language the app does not serve. | Pin the `Resource` list to `en-US`; check the built manifest in `release-msstore.yml`; update `docs/release-msstore.md:111-113`. |
| Trimmed WinUI languages | Built-in control text stays English in a translated build. | No effect in L3 (English only). Make the keep list an item group now. |
| ICU availability on the oldest target | `TargetPlatformMinVersion` is 10.0.17763.0 (`ModManager.App.csproj:7`). .NET uses the OS ICU. **Not verified** on a 17763 machine whether the runtime falls back to NLS or fails. | Test on the oldest supported build, or raise the question to Este. |
| `Mcp` is published nested from the App | Its `InvariantGlobalization` is inherited true and must stay. | Add a test that reads `ModManager.Mcp.runtimeconfig.json` or the csproj, so a global flip never reaches it. |
| Linked files in `NexusValidate.Tests` | A culture API in `AppSettingsService.cs` that needs ICU or WinUI breaks that project. | Keep the language getter plain; keep application code App-only. |
| Pinning a sort to Ordinal | A sort a person sees may change for ICU users. | Section 2B. Decide per site. |
| One-shot messages hold their language | A status line shown before a switch stays in the old language (roadmap L8a). | Restart-to-apply in L3 (ruling A); not a regression. |
| XAML fence misses `AutomationProperties.Name` | 12 literals in Settings escape a RoRoRo-style attribute list. | Include `AutomationProperties.Name`, `AutomationProperties.HelpText` and `ToolTipService.ToolTip` in the list. |
| Fence vacuity with one culture | "Every key in every culture" has 1 culture (`en-US`) in L3. A floor of 6 cannot hold. | Floor on key count and on culture folders found (>= 1), plus a planted fixture culture in the fence's own self-test. |
| `.resw` and `.resx` are two catalogs | Settings keys live in `Strings/en-US/Resources.resw`; Core's in `CoreStrings.resx`. Fences must name which catalog they read. | Say so in the spec. L2's `CoreTextKeyTests` covers only the second. |

## Questions the code cannot settle

1. Does the runtime fall back to NLS on Windows 10 1809 (build 17763, the minimum) with `InvariantGlobalization=false`,
   or does a missing `icu.dll` break startup? Needs a test machine or a Microsoft source.
2. Does `x:Uid` reach `AutomationProperties.Name` and `ToolTipService.ToolTip` in an unpackaged build (resource key
   `Foo.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`)? L1 verified `Content` only.
3. Sorts a person sees (`PopularGames`, `UpdatesView`): Ordinal, or culture aware on purpose?
4. Does L3 ship a second `.resw` culture, even a pseudo one, so the fences have more than one culture to read?
5. Do the "carried to L3" couplings (Re-detect, Play, Play vanilla, Stop, Profiles, + Game) belong to L3 or L5?
6. `Mica` and `Acrylic`: product nouns, or translated?
