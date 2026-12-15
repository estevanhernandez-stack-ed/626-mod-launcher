# L3: the App's language mechanism and its fences, on one surface

> Roadmap item L3 (`docs/roadmap.md`, "Now: localize the app's UI"). Written 2026-12-14 from the inventory
> `docs/superpowers/research/2026-12-14-l3-app-mechanism-inventory.md` (every number below comes from it), the L1 spike
> (`docs/superpowers/research/2026-12-13-l1-localization-spike.md`) and RoRoRo's fences
> (`docs/superpowers/research/2026-12-13-localization-lessons-from-rororo.md`). Builds on L2
> (`docs/superpowers/specs/2026-12-13-l2-core-text-design.md`), which is done: Core's prose fence stands at zero.
> Status: approved by Este 2026-12-14, with both questions taken as recommended.

## The problem

Core now asks a table for every sentence, but the App cannot ask for a language. Four things stand in the way:

1. **The App runs in invariant-globalization mode.** `Directory.Build.props:8` turns it on for every project, and under
   it `new CultureInfo("de-DE")` throws. No language but English can ever reach Core's table.
2. **Nothing chooses a language.** There is no `language` setting, no code that sets a culture at startup, and no
   `.resw`. The L1 spike proved the shape and left no code.
3. **The App's own text is literal.** About 570 XAML literals and 660 C# literals. Settings alone holds 77 XAML
   display literals and about 96 C# prose segments.
4. **Nothing stops a regression.** L2's fence guards Core. Nothing guards XAML, and nothing checks a translation
   against the English: missing keys, dropped `{0}` tokens, missing plural forms, translated product names.

## What the inventory found, and how it changes the roadmap's line

The roadmap line is right on the parts and short on three effects. The spec answers each one:

1. **Turning ICU on changes `CurrentCulture` for the whole App.** Under invariant mode it is the invariant culture.
   With ICU it is the Windows region. So the bootstrap sets **both** cultures from the chosen language (ruling C:
   dates and numbers follow the UI language, not the region). The 6 sites that put a date in a file name pass
   `InvariantCulture`. Otherwise a th-TH machine writes Buddhist-era years into restore-point names.
2. **"Follow Windows" cannot mean "use the Windows display language".** L3 ships English only. A French Windows must
   get English sentences with English dates, not English sentences with French dates. The setting resolves to the
   nearest **shipped** language and falls back to English.
3. **Core already has CLDR plurals for wave one** (`src/ModManager.Core/Text/Plurals.cs`: en, de, ru, zh). The App
   reuses it. Nothing is ported from RoRoRo except the shapes of two fences.

One more fact settles the riskiest question. .NET 7 and later use ICU on Windows 10 1703 and later, and fall back to
NLS on older Windows ([Microsoft: Globalization and ICU](https://learn.microsoft.com/en-us/dotnet/core/extensions/globalization-icu)).
The App's minimum is 10.0.17763 (1809), so ICU loads everywhere 626 installs. The fallback means a missing ICU cannot
stop startup either.

## The rule

**The App never shows an English literal a person reads. XAML gets its text through `x:Uid` from
`Strings/en-US/Resources.resw`. Code asks `Loc` for it by key, with the data as arguments.**

- `Loc.Get(key)`, `Loc.Format(key, args)` and `Loc.Plural(key, count, args)` mirror `CoreText`. `Plural` picks
  `<key>_<category>` through Core's `Plurals.Category`, with the count as `{0}`.
- There are two catalogs, and every fence names the one it reads. Core's sentences are in `CoreStrings.resx` (L2). The
  App's are in `Resources.resw` (L3 on). A sentence lives in the layer that composes it.
- Translations land later (L6) as `Strings/<culture>/Resources.resw` and `CoreStrings.<culture>.resx`, in the same
  PR as their keys.
- `.claude/rules/core-text.md` gets an App sibling, `.claude/rules/app-text.md`, written in L3.

## The pieces

### The language setting

- One key in `app-settings.json`: `language`, a BCP-47 tag string. Missing or empty means "follow Windows". It is
  read through `AppSettingsService` like every other key, and it must stay a plain string property: that file is
  source-linked into `NexusValidate.Tests`, which keeps invariant mode and has no WinUI.
- L3 ships no picker. The picker is L8. Until then the key is only hand-editable, which is enough to test the
  bootstrap end to end.
- The agent's `get_app_settings` gains the field read-only, through the snapshot record.

### Resolving a language (pure, in Core)

`UiLanguage.Resolve(string? setting, IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> shipped)` returns
one shipped tag:

1. If the setting names a shipped language, return it. A match is exact, or by parent (`de-AT` → `de-DE`).
2. Otherwise, take the first Windows language that matches a shipped one, the same way.
3. Otherwise, return `en-US`.

An unknown or malformed tag never throws. It skips to the next step. This function holds all the logic, so it is
fully tested in Core. `UiLanguage.Shipped` is a constant: `["en-US"]` in L3.

### The bootstrap (App, `Program.Main`)

It runs after `VelopackApp...Run()` (`Program.cs:25`) and before `ApplyCachedAtStartup` (`:37`) and
`Application.Start` (`:39`), all inside one `try`:

1. Read the setting and resolve it (above).
2. Set the .NET half: `CultureInfo.DefaultThreadCurrentUICulture`, `DefaultThreadCurrentCulture`, and the current
   thread's two cultures, all to the resolved culture. `CoreText` and every `ToString` read these, on any thread.
3. Set the MRT half, which is what `x:Uid` and `ResourceLoader` resolve against:
   - **Packaged:** write `Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride`.
   - **Unpackaged:** write the WinAppSDK `Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride`.
   - Reuse `AgentToolService.PackageFamilyName()` for the packaged check.
4. On any exception: set both halves to `en-US` where that is still possible, log through `AppDiagnostics`, and go on.
   Startup never fails on language.

**The bootstrap always writes a resolved, named tag and never writes `""`.** That one choice removes two of L1's
traps: a sticky packaged override is overwritten on every launch, and the clearing call that crashed the packaged app
is never made.

### `Loc` (App)

`Loc` sits over the WinAppSDK `ResourceLoader`. That works packaged and unpackaged; L1 measured both. It formats with
`CurrentCulture`. A missing key behaves like `CoreText`: Debug throws, and Release returns the key. The only logic it
holds that is worth testing is plural key choice, and that is Core's `Plurals`, already tested. `Loc` stays thin and is
proven live.

### What turning ICU on touches

- **The App only.** `ModManager.App` sets `InvariantGlobalization=false`. `ModManager.Mcp` keeps it on (ruling D: the
  agent tool stays English, and `McpCulture.Pin` runs first). So do `ManifestMiner` and its tests, and
  `NexusValidate.Tests`. A test asserts that the Mcp project still has invariant mode. The Mcp is published nested
  inside the App, so a flip in `Directory.Build.props` would otherwise reach it silently.
- **Comparisons go `Ordinal` where they match or gate:** the 12 `StartsWith`/`EndsWith` sites in 9 files, including
  the three the roadmap missed (`Ue4ssLuaInstaller:71`, `Intake:22`, `SaveModFlow:156`), and the 4 default-comparer
  sorts (`IniEditService:47,63`, `LuaScan:67,74`). None of these changes behavior today. ICU's linguistic matching
  ignores zero-width characters, and that matters most in `PathGate` and `SaveModInstaller`, which are gates.
- **The 2 sorts a person reads** (`PopularGames.cs:63`, `UpdatesView.xaml.cs:151`): see question 1 below.
- **On-disk date names:** the 6 `ToString("yyyyMMdd-HHmmss")`-style calls pass `InvariantCulture`.
- **Dates a person reads:** the 4 `"MMM d"` sites L2 kept invariant "until L3" (`KnownGood.cs:33`,
  `GameStateStrip.cs:357`, `BrokenModLogs.cs:90`, `MainViewModel.cs:2241`) switch to `CurrentCulture`, per ruling C.
  In `en-US` they render the same.

### The manifest and the trimmed languages

- `Package.appxmanifest` replaces `x-generate` with `<Resource Language="en-US" />` (L1 trap 1: one `.resw` makes
  `x-generate` declare whatever it finds). `docs/release-msstore.md:111-113`, which says to leave `x-generate` alone,
  is rewritten in the same PR.
- `TrimWinUiLanguages` (`ModManager.App.csproj:203-209`) reads its keep list from an item group, not from the literal
  `en-us`.
- One test asserts that three lists agree: `UiLanguage.Shipped`, the manifest's `Resource` list, and the csproj keep
  list. Adding a language means changing all three, or the suite goes red.
- `release-msstore.yml` checks the **built** manifest inside the `.msix` (next to `check-store-seal.ps1`): its
  `Resource` set must equal the shipped list. The suite cannot do this, because the built manifest exists only in the
  Store build.

## The fences, first

They land in the mechanism PR, before Settings moves. Each one follows L2's idioms: repo-root walk, equality against a
baseline where it ratchets, and a vacuity floor made of **a planted fixture**, never a count that L3 cannot reach. L3
ships one culture, so a "six cultures" floor like RoRoRo's would be a lie. Each fence's logic is a pure function in the
test project, run against the real tree and against fixtures.

1. **No raw prose in XAML.** Scan every `.xaml` under `src/ModManager.App` for prose in display attributes:
   - `Text`, `Content`, `Header`, `Title`, `PlaceholderText`, `Description`;
   - `ToolTipService.ToolTip`, `AutomationProperties.Name`, `AutomationProperties.HelpText`;
   - the `ContentDialog` button texts;
   - the element text of `Run` and `TextBlock`.

   RoRoRo's list missed `AutomationProperties.Name`, and Settings has 12. "Prose" uses Core's shape rule (`CoreProseScanner.LooksLikeProse`). The fence holds a per-file count baseline and asserts **equality**, so
   converting a surface lowers its line in the same commit. The floor: at least 20 files scanned, plus a planted
   fixture file that must count.
2. **Every `x:Uid` has its keys.** Every `x:Uid` in XAML has at least one `<Uid>.<Property>` key in `en-US`. Without
   this fence, a misspelled `x:Uid` renders an empty control and nothing goes red.
3. **Every key in every culture.** Read the cultures from disk, never from a list (RoRoRo shipped 32 untranslated keys
   in 6 languages with a listed set). Each culture's key set equals `en-US`'s, in both directions, except that plural families compare by base name:
   which categories exist is fence 5's job, so a correct Russian or Chinese table passes both (amended in L3b). The same check runs
   on Core's `CoreStrings.<culture>.resx` satellites. The floor: a fixture with two cultures and one missing key must
   fail.
4. **The same format tokens.** For every key in every non-English culture, the multiset of `{n}` tokens equals the
   English one. This applies to both catalogs. The floor: a fixture with a dropped `{1}` must fail.
5. **Every plural category.** For every `_one`/`_other` family in English, each culture has every category in
   `Plurals.Required[culture]`. This is the first reader of `Plurals.Required`, which nothing reads today. It applies to
   both catalogs. The floor: a Russian fixture without `_few` must fail.
6. **Product nouns stay English.** If an English value contains a noun from the list, every translation of that key
   contains it too, case-sensitive. It applies to both catalogs. The floor: a fixture that translates "Steam" must fail.
   The list: Nexus, Nexus Mods, Steam, Xbox, Game Pass, Microsoft Store, EA app, Discord, Claude, Claude Code,
   Claude Desktop, MCP, 626, UE4SS, Mod Engine 2, BepInEx, MelonLoader, SMAPI, ReShade, Vortex, MO2, Mica, Acrylic.
   626's own feature names are question 2 below.

Fences 3 to 6 have nothing real to read until L6 adds a culture. Their fixtures are what keeps them honest until then.
That is deliberate: the fences exist before the first translation does, not after.

## Settings, end to end (the reference surface)

Settings converts completely: 77 XAML literals become `x:Uid`, and about 96 C# segments become `Loc` calls. When it
is done, `XamlProseScanner.CountAll` for Settings reaches 0, from 77 today (amended in L3c: the credits are built in code from one key, so no name or license stays literal in the XAML).
Fence 1 counts prose shape only and cannot see one-word labels, so its Settings line reaching 0 is not the test (amended in L3b), and the C# file passes a scan like Core's. The hard parts and
their answers:

- **The About credits sentence**, cut across 9 `Run`s and 3 `Hyperlink`s (`SettingsDialog.xaml:353-364`). It becomes
  one key per sentence with the link texts as `{0}`/`{1}` holes, built in code into `Run` and `Hyperlink` inlines. A
  translator then sees whole sentences. The names and licenses are link holes in that key, so none stays in the XAML
  (amended in L3c).
- **The 8 inline plurals** (`word{(n == 1 ? "" : "s")}`) become `Loc.Plural` families with the real count. Russian
  needs `few` and `many`, which L6 supplies and fence 5 enforces.
- **The 4 English fallbacks handed to `ErrorRemedy.Describe`** are resolved through `Loc` by the caller, before the
  call.
- **Sentences built over 2 or 3 lines** (`404-406`, `484-485`, `793-795`) become one key each.
- **`Human()` size units** ("KB", "MB", "GB"), carried from L2, get keys. The decimal separator follows
  `CurrentCulture`.
- **`AutomationProperties.Name` through `x:Uid`.** The key form is `Foo.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`.
  L1 proved this only for `Content`. The Settings PR proves it first with a UIA walk on one control. If it fails, the
  name is set from code through `Loc`, and `.claude/rules/automation-ids.md` records the outcome.
- **`AutomationId`s do not change** (35 in Settings). They are identity, not copy.
- **The smoke harness** matches 3 English labels (`scripts/smoke-run.ps1`). Those stay English until L7, or move to
  `AutomationId`s if Settings' labels change.

## Order of work

Three PRs. Each one is shippable alone, and the first two change nothing a person sees in English.

1. **L3a. ICU on, comparisons pinned.** Done (plan `docs/superpowers/plans/2026-12-14-l3a-icu-on.md`).
   - Turn `InvariantGlobalization` off for the App.
   - Pin both .NET cultures to `en-US` at the top of `Program.Main`, inside a `try`. Without that pin, L3a alone would
     hand every App thread the Windows region's formats until L3b lands. L3b replaces the pin with the resolved
     language.
   - Add the Mcp guard test.
   - Switch the 16 comparisons and sorts to `Ordinal`, and pass `InvariantCulture` at the 6 on-disk date names.
   - Before the flip, search for every other date or number a person reads that is formatted implicitly. Each one
     either renders the same in `en-US` or is listed in the PR (see *Exit criteria*).
   - Verify on Neb that the unpackaged, Velopack and Store builds start.
   L3a's result: the App runs ICU, `Program.PinCultures` sets both cultures to `en-US` right after Velopack, and
   `GlobalizationModeTests` guards the agent tool's invariant mode, the App's ICU flag and the pin's place in startup.
   ICU did change a gate: a linguistic `EndsWith("/")` read a zip entry ending in U+200B as a folder, so
   `PathGate` and `SaveModInstaller` dropped it. Both use `Ordinal` now, with tests. The final count is 12 comparisons
   and 6 sorts. Two more file-name dates than counted here took `InvariantCulture` (`BulkSnapshot` profile names,
   Palworld backup names), 12 in all, and a fifth `"MMM d"` site (`KnownGood.cs:132`) moved to `CurrentCulture`. Three
   `"g"` stamps turn 12-hour: `RestoreJournal.cs:91`, `SavesDialog.xaml.cs:197` and `:353`. A Debug build started
   and closed cleanly on Neb; the Velopack and Store builds are a pending smoke.
   Carries to L3b, from L3a's final review: under ICU, `CultureInfo.GetCultureInfo("xx-YY")` returns a made-up
   culture instead of throwing, so the resolver needs its own test for an unknown tag; the pin's `try` does not
   cover it. The pin test checks where `PinCultures()` sits, not what it does; L3b's bootstrap test should assert the
   cultures it sets. About 8 display dates still format with the implicit culture (`SavesDialog.xaml.cs:270`, `:896`,
   `:1360`, `OffBoardingHydrator.cs:208` and others). They render the same under `en-US`; name the culture when L3b
   or L5 touches them.
2. **L3b. The mechanism and the fences.** Done (plan `docs/superpowers/plans/2026-12-14-l3b-mechanism-and-fences.md`).
   - Add the `language` key, `UiLanguage.Resolve`, the bootstrap, `Loc`, and an empty-but-real `Strings/en-US/Resources.resw`.
   - Pin the manifest and the trim list, and add the three-list test, the built-manifest workflow check and the
     `release-msstore.md` rewrite.
   - Land all 6 fences with their fixtures, with the XAML baseline at today's counts.
   - Write `app-text.md`.
   L3b's result: `UiLanguage` (`Resolve`, `Apply`, `Shipped`) lives in Core. The `language` key sits in
   app-settings.json, `get_app_settings` reports it, and the agent tool's `catalogVersion` goes to 10. `Program.ApplyLanguage` sets the .NET cultures and the MRT
   override together, always with a named tag, never `""`. `Loc` exists with no caller, `Resources.resw` is empty, and the
   manifest is pinned to `en-US` (no `x-generate`). The manifest, `ShippedUiLanguage` and `UiLanguage.Shipped` agree by
   test (`ShippedLanguagesAgreeTests`), and `scripts/check-store-languages.ps1` checks the built manifest in the Store CI.
   The 6 fences are in with planted fixtures. The XAML baseline is 28 files and 416 prose-shaped literals (MainWindow 76,
   SettingsDialog 55). `XamlProseScanner.CountAll` counts every display literal: 570 overall, Settings 77. Live on Neb, 5
   cases (no key, `en-US`, `de-DE`, `xx-garbage`, a corrupt file) each started in English, `app-errors.log` did not
   change, and the settings file was restored byte-identical. Three rulings changed the design, (a) and (b)
   are amended in place above: (a) Settings is done at `CountAll` 5, not at fence 1 zero; (b) fence 3 compares plural
   families by base name. (c) is recorded here: the unpackaged build writes `ModManager.App.pri`, not `resources.pri`,
   and the parameterless `ResourceLoader` falls back to that exe-named file.
   Carries to L3c: `Loc`'s lazy loader caches a factory failure and turns it into a missing key with no log. Build it
   outside `TryGet`, log once as "loc", and prove the Resources section reaches the .pri when the first key lands. The
   17 one-word labels in Settings convert by hand. The Velopack and Store smokes in `docs/smoke-tests/pending.md` (ICU
   from L3a, the language bootstrap from L3b) run before the next tag.
3. **L3c. Settings.** Done (plan `docs/superpowers/plans/2026-12-14-l3c-settings.md`). Convert it end to end. Settings is done when
   `XamlProseScanner.CountAll` reaches 0 (amended in L3c from 5, see below). Fence 1's shape count can reach 0 with one-word labels left, so 0 alone is not proof.
   Verify live with a UIA walk.
   L3c's result: `SettingsDialog.xaml` holds 61 `x:Uid`s (70 keys) and the code holds 99 `Settings_` keys (109 table entries,
   each plural family counted once). `XamlProseScanner.CountAll` for the file is 0. The UIA walk (`scripts/walk-settings-text.ps1`) reads
   130 lines, and the Debug and Release builds walked byte-identical to the expected walk. The one accepted change from the pre-L3c walk
   is the About credits: single spaces around the names (the old inline whitespace rendered double) and the new `AutomationId`
   `CreditsText`. Both attached-property forms (`AutomationProperties.Name`, `ToolTipService.ToolTip`) apply live, proven on a clean
   Debug build and re-read in Debug and Release, so no code fallback was needed. Ruling 1: the credits come from one key
   (`Settings_Credits`) with link holes, so the target is 0, not 5. New fences: `AppProseFenceTests`, `AppLocKeysTests`,
   `AppConversionLedgerTests` and `SettingsHasNoEnglishTests`.
   Carries to L6: `", "` and `" "` joins built in code; a backup sentence with two counts; `Settings_FileCount` keeps the English
   "1 files" on purpose; `Settings_ArchiveUnresolved` puts a count in a sentence with no plural family; two `x:Uid` twins
   (`NexusConnectButton.Content` and `Settings_NexusConnectAccount`, `ThemeNameBox.Text` and `Settings_ThemeFromAvatar`) can diverge in
   translation; the theme name "From avatar" is written to disk as the theme's name and slug.

Ruling E still holds: `S` items from Next can run between these PRs.

## Testing

- **Byte-identical English.** Every existing pin stays green unchanged. For Settings, the proof is a UIA walk before
  and after L3c, compared text by text. With the literals gone, a missing or misspelled key shows an empty control,
  so the walk catches what no headless test can. Fence 2 catches it earlier.
- **Core-pure, fully tested:** `UiLanguage.Resolve`, with exact match, parent match, the Windows list, an unknown tag,
  garbage, an empty setting, and a null setting.
- **Every fence** runs against the tree and against its planted fixture.
- **Live, recorded in `docs/smoke-tests/pending.md`:**
  - the unpackaged, Velopack and Store builds each start with no setting, with `"language": "en-US"`, with
    `"de-DE"` (not shipped, so it resolves to English) and with `"xx-garbage"`;
  - after the Store build runs once with `"de-DE"`, the language override still reads `en-US` and nothing is stuck.
- **Source-scan tests** run with `--artifacts-path` inside the repo (`dist/<name>`), because they find the repo by
  walking up (L2's closing sweep).

## Not in L3

- Any translation (L6). L3 ships zero non-English words.
- A language picker (L8). Live switching (L8a).
- Every surface but Settings (L4, L5).
- **The couplings carried from L2**: App labels named inside Core sentences ("Re-detect", "Play", "Play vanilla",
  "Stop", "Profiles", "+ Game", "+ Add"). Each belongs to the PR that converts the App surface it names (L5). Settings
  names none of them.

## Este's rulings, 2026-12-14

Both questions below were approved as recommended: the two sorts go `OrdinalIgnoreCase`, and 626's feature names
are translated.


1. **The two sorts a person reads** (`PopularGames` for the game picker, `UpdatesView` for updates by game name). **I
   recommend `OrdinalIgnoreCase`.** It matches today's order exactly, and the agent tool's order too. It also keeps
   L3a free of visible change. The alternative is a culture-aware sort: a German user would see accented names sorted
   the German way, and English users would see a small one-time reorder ("Half-Life" beside "Halo"). That fits ruling
   C better, but it is a visible change. If you prefer it, it can arrive in L6 with the first translation.
2. **626's own feature names: "Patch Day", "Safe Clear", "Known Good", "What broke".** Do they stay English in every
   language like product nouns, or does a translator localize them? **I recommend translating them.** They read as
   plain descriptions, not as brands, and a German user who sees "Patch Day" inside German copy reads a foreign
   phrase. If you would rather keep them as English brand names, they join fence 6's list.

## Exit criteria

- The App runs with ICU, and the agent tool stays invariant, pinned by test.
- A language setting exists. The bootstrap resolves it to a shipped language, sets both halves, and never stops
  startup. This is proven on the unpackaged, Velopack and Store builds.
- `Loc`, `Resources.resw` and all 6 fences are in, each fence with a planted floor.
- The manifest, the trim list and the shipped list agree, by test. The built Store manifest is checked in CI.
- Settings holds no English literal beyond the 5 credit names and licenses. Its `XamlProseScanner.CountAll` is 5 (fence 1's shape count at 0 is not proof), and a UIA walk shows the same English as before
  L3c.
- English is byte-identical everywhere, except date and time strings that now follow `en-US` where they followed the
  invariant culture. Each such site is listed in L3a's PR. L3a's search found three: `RestoreJournal.cs:91`,
  `SavesDialog.xaml.cs:197` and `:353`, whose `"g"` format turns 24-hour time into `en-US` 12-hour time.
- The suite passes, `CorePurityTests` included.
