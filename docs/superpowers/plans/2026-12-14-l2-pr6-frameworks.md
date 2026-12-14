# L2 PR 6: Frameworks, UE4SS, load order and Plugins.txt, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence the framework chips and tooltips, the loader rows and confirms, the UE4SS built-in rows, the
load-order statuses and the Plugins.txt refusals show a person comes from `CoreStrings.resx`, with the English
byte-identical and the agent still getting English.

**Architecture:** The PR 4 and 5 tools, unchanged: pins first, whole-sentence keys per branch, real counts into
`CoreText.Plural`, keyed stand-ins for thrown types that code catches, and `// not-prose` for names that code matches.
Two things are new here. Static catalogs hold keys and resolve them on read, so a language chosen after first touch
still shows. And `PluginsTxtException`, a sealed type caught by type, becomes `ICoreText` the way
`HeldCopyCollisionException` is. The PR also closes out the four files no PR owned and re-cuts PR 7 into three PRs in
the spec.

**Tech Stack:** .NET 10, C#, xUnit 2.9. Core only. No App code changes.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 6).
**Inventory:** `docs/superpowers/research/2026-12-14-l2-pr6-inventory.md`. Every row, class, pin and display path is
there; this plan names rows by file and line from it. Read its first section (how a thrown message reaches a person)
and its "Riskiest conversions" before any task.

**Starting point:** the fence counts 98 segments in the 17 files: `LoadOrderSupport.cs` 19, `Ue4ssBuiltins.cs` 21,
`LooseMods/LoaderIdentity.cs` 11, `FrameworkDeps.cs` 10, `ProxyLoaderRows.cs` 8, `Frameworks/FrameworkUsage.cs` 6,
`Plugins/BethesdaPluginsPath.cs` 6, `Frameworks/FrameworkRegistry.cs` 4, `Frameworks/KnownFramework.cs` 2,
`FrameworkApplicability.cs` 2, `Plugins/PluginOrderRules.cs` 2, `Plugins/PluginsTxtSync.cs` 2, and 1 each in
`PluginsTxt.cs`, `PluginsTxtFile.cs`, `Ue4ssAutoLocation.cs`, `BepInExPlugins.cs`, `LuaScan.cs`. The whole fence
stands at 486 segments in 79 files. Task 2 also takes `MpCompat.cs` (32), `Manifest/ManifestValidator.cs` (21) and
`NexusRefresh.cs` (1) to zero by marker. The end state is about 334 segments in 59 files.

## Rulings already made (from the inventory's open questions)

- **One PR, not 6a/6b.** 69 real conversions, inside the 60 to 90 that earlier PRs held, with three small exception
  changes. The load-order half gets its own task and a Review Focus line instead of its own PR.
- **Static catalogs hold keys and resolve them on read.** `FrameworkDeps.Catalog` becomes a computed property that
  builds the list on each read, with `Note` resolved then. `Ue4ssBuiltins`' dictionary maps the folder name to
  (title, description key, docs url), and `Lookup` builds the `Ue4ssBuiltin` record per call. `LoaderIdentity.Known`
  becomes (product matcher, consequence key). Record shapes stay unchanged, so the tests that construct
  `FrameworkDep` with a `Note:` literal (FDM:17, FCT:187) are untouched. The catalogs are six and eleven entries,
  read per row build: the allocation is noise.
- **Names code matches are never keyed.** `Mod Engine 2`, `Elden Mod Loader`, `UE4SS`, `Forge or Fabric`, the
  `FrameworkApplicability` pair, `KnownFramework.DisplayName` and `Author`, the `ProxyLoaderRows.Known` name, the ten
  UE4SS built-in titles, the six Bethesda AppData folder names, the loader matchers (`"dlss enabler"`, `"ultimate asi
  loader"`, `"asi loader"`), the LuaScan regex and `Ue4ssAutoLocation.LocationLabel` (dead) get
  `// not-prose: <why>`. Product nouns stay English (spec, *What stays English*).
- **The UE4SS built-in descriptions are keyed.** They are sentences, unlike PR 5's save-type labels, which were names.
  Eleven whole keys, each carrying its own " Ships with UE4SS.", because the rule prefers whole sentences to a shared
  tail.
- **`PluginsTxtException` stays sealed, an `InvalidOperationException`, and becomes `ICoreText`**, copying
  `HeldCopyCollisionException`: a `(key, args)` constructor, the localized text to the base, and English through
  `ICoreText`. The free-text `(string)` constructor is removed. Its two test uses (PDE:178, PFT:118) construct the
  keyed form instead. That edits a fixture, not a pin: PDE:178 then proves more, because the English comes back
  under `PseudoTable`. Exact-type asserts on it stay exact, since the type doesn't change. `NoFileMessage` (a `const`)
  becomes a property. `UnsafeNameMessage` and `RunningMessage` keep their signatures and return
  `CoreText.Format(...)`.
- **`LoadOrderSupport.BethesdaReason` and `IndependentReason` become properties** (as `SaveWritePolicy` did in PR 5).
  `Scanner.cs:1630`'s plain `InvalidOperationException(LoadOrderSupport.BethesdaReason)` becomes a
  `CoreInvalidOperationException` with the same key: the same text and type, now keyed.
- **The load-order splices become whole-sentence keys with identical bytes.** The stuck sentence is four keys
  (collision or mirror, each with `_one` and `_other`). The prefix line is two plural families (plugin and file), with
  the verb inside each. "626 left this/these" is two keys, and so is "Load order applied. 626 left …". The `{list}` and
  `({WhyLeft})` clause joins stay in code, and the spec's PR 2b note already carries them to L6. Within the
  `LoadOrder_` surface, `LoadOrder_AlreadyExists` and `LoadOrder_MirrorManaged` are reused for `WhyLeft`.
- **`ProxyLoaderRows`' headline gets its own key** (`ProxyLoader_Headline`), even though it equals
  `Adoption_Headline_Loader` byte for byte. They are two surfaces, and a copy change to one must not move the other.
- **MpCompat and ManifestValidator are marked, not added to `CoreProseFenceTests.Exempt`.**
  - MpCompat's phrases are matched against authors' English readmes. Translating them would stop the match.
  - ManifestValidator's reasons reach only the manifest miner CLI, never the app.
  - A marker per line keeps the fence watching the rest of each file, so a real sentence added later still counts.
  - The `NexusRefresh.cs:287` comment is reworded so the fence stops counting it.
- **Bugs the inventory noticed and this PR leaves alone:**
  - `UnsafeNameMessage` says "outside plain English letters and numbers", which is stricter than `IsSafeName`. The
    English stays byte-identical, and the wording is carried to L6.
  - MVM:3155 prints `ex.Message` raw (App, L3).
  - `EnginePreset.Hint` is dead copy (PR 7).
  - The `GameStateStripTests:362` fixture drift (harmless).

## Global Constraints

- Branch `feat/l2-pr6-frameworks` off `master`. Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Never kill `ModManager.Mcp` or `ModManager.App`. This
  PR changes no App code. If a task finds it must, it stops and reports.
- Release check per task: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path
  <scratch> --filter <filter>`. Leave out the tests that walk to repo files: ledger, fence, golden, StoreSku,
  CoreTextKey, DesignLaw, `AdoptionReviewTextTests.Both_review_dialogs_read_the_one_spelling` and MasterShape.
- The English a person sees and the agent reads is **byte-identical**. A pin that goes red is a conversion bug, never a
  reason to edit the pin.
- Follow `.claude/rules/core-text.md`:
  - Keys are `<Surface>_<Thing>`, and plural families use `_one` / `_other`.
  - A value has no leading or trailing spaces.
  - Pass the real count to `Plural`.
  - Each branch gets a whole-sentence key.
  - The key literal sits inside the CoreText call: choose with if/else around whole calls.
  - A separator joined in code stays in code.
  - One ledger header per key.
  - A literal whose hole is a code-side ternary is pinned in both forms instead of ledgered.
  - A plural family whose singular has no `{0}` is pinned in both forms.
- Surfaces: `FrameworkDeps_`, `FrameworkRegistry_`, `FrameworkUsage_`, `LoaderIdentity_`, `ProxyLoader_`, `Ue4ss_`,
  `BepInEx_`, `LoadOrder_`, `PluginOrder_`, `PluginsTxt_`.
- A thrown type that code catches by type keeps its type: `CoreFileNotFoundException` and `CoreInvalidDataException`
  (an `IOException`) in `FrameworkRegistry`, `CoreIOException` in `BepInExPlugins`. Exact-type asserts move to
  `Assert.ThrowsAny<>` of the same base: FRT:137 and FDT:78 to `ThrowsAny<FileNotFoundException>`, BPT:96 to
  `ThrowsAny<IOException>`. Any assert on `InvalidDataException` moves to `ThrowsAny<CoreInvalidDataException>`.
  Before changing a type, check each caller's `catch` (the inventory found none of `InvalidDataException` around
  `FrameworkRegistry`).
- Pseudo assertions are whole-string `Assert.Equal`.
- Lower the prose baseline in the same commit as each change: run that one command with `MMB_UPDATE_BASELINE=1`, then
  read the diff. Only the task's files move, and only down.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`; `BethesdaPluginsPath` tests use the existing
  environment seam. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A language set after a catalog was first read.** Read `FrameworkDeps.Catalog` and `Ue4ssBuiltins.Lookup` once
   under invariant, then again under `PseudoTable` + `UiCultureScope("de-DE")`. Expected: the second read is
   bracketed, not frozen at first touch. Pinned in Tasks 3 and 4.
2. **Names code matches, under a translated table.** Under `PseudoTable`, `StaleLoaders` still finds `Mod Engine 2`
   and `UE4SS`, `FrameworkDeps.ForStrip` still pairs a FromSoft row with its dependency, and
   `ProxyLoaderRows.Known.Single` still resolves `Elden Mod Loader`. Expected: the same results as invariant. Pinned
   in Task 3.
3. **The agent turns a Bethesda plugin on while the game runs, on a German Windows.** Expected: `set_mod_enabled` and
   `intake` (through `ErrorRemedy.Describe` and `SkippedItem.Reason`) return the English refusal byte-identical, while
   the App reads the table. Pinned in Tasks 1 and 6.
4. **The load-order "stuck" line at one and two files, for both causes, on a plugin game and a pak game.** Expected:
   all four forms and both nouns read exactly as today, including the forms nothing pins today (inventory rows
   105, 106, 113, 144, 174). Pinned in Tasks 1 and 5.
5. **A proxy loader row and a UE4SS built-in in `list_mods`.** Expected: `displayTitle` is the English title, and the
   App's row description reads the table. Pinned in Tasks 1 and 4.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/FrameworksEnglishPinsTests.cs`; extend
`SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Whole-string `Assert.Equal` pins through the production entry points, one test per branch, for every row the
  inventory marks UNPINNED, PARTIAL, SELF or TYPE-only (its *English pins needed* list):
  - `LoadOrderSupport`:
    - the `BethesdaReason` and `IndependentReason` text as literals;
    - the stuck sentence at n = 1 and 2, collision and mirror;
    - `2 plugins` and `1 file` on the prefix line;
    - `No files carry 626's load-order prefix.`;
    - `Load order applied. 626 left …` in one and many.
  - `PluginsTxt.UnsafeNameMessage`.
  - `FrameworkDeps`: the six Notes.
  - `FrameworkUsage`: lines 51, 63 and 64, and one whole joined `Lines`.
  - `FrameworkRegistry`'s two messages, through `ThrowsAny`, matching the message.
  - `LoaderIdentity.Consequence`: reshade, dlss, both asi matchers, an unknown product and an unidentified file.
  - `LoaderIdentity.Label`: all three forms.
  - `ProxyLoaderRows`: both Descriptions whole.
  - `Ue4ssBuiltins`: all eleven descriptions and the ten titles.
  - `BepInExPlugins`: the message whole.
- [ ] Agent pins (the file's existing pattern: `PseudoTable` + `UiCultureScope("de-DE")` + `McpCulture.Pin()`):
  - a `PluginsTxtException` refusal through `ErrorRemedy.Describe` is plain English;
  - the proxy row `DisplayName` and a UE4SS built-in title are plain English.
- [ ] A branch no public entry point reaches without a src change goes in the report, and the conversion task pins it
  at table level.
- [ ] Prove each group can fail: change one expected character, watch it go red, restore. Commit
  `test(core-text): pin the frameworks and load-order sentences`.

### Task 2: Mark what nobody reads, and close the unassigned files

**Files:** `FrameworkDeps.cs` (the three `Name:` lines), `KnownFramework.cs`, `FrameworkApplicability.cs`,
`ProxyLoaderRows.cs` (the `Known` name), `Plugins/BethesdaPluginsPath.cs`, `Ue4ssBuiltins.cs` (titles only),
`Ue4ssAutoLocation.cs`, `LuaScan.cs`, `MpCompat.cs`, `Manifest/ManifestValidator.cs`, `NexusRefresh.cs`, baseline.

- [ ] Mark the INTERNAL and identity rows from the rulings with `// not-prose: <why>`, each on its own line:
  - `catalog name, matched by value` (FrameworkDeps names, KnownFramework, FrameworkApplicability, the ProxyLoaderRows name);
  - `catalog title, a UE4SS product name` (the Ue4ssBuiltins titles: where a title shares a line with its description,
    split the entry across lines first, so the description stays visible to the fence);
  - `the game's own AppData folder name` (BethesdaPluginsPath);
  - `location label, never shown` (Ue4ssAutoLocation);
  - `regex` (LuaScan).
- [ ] `MpCompat.cs`: one `// not-prose: matched against an author's English readme` per phrase-array line.
  `ManifestValidator.cs`: one `// not-prose: curator diagnostic for the manifest miner, never shown in the app` per
  counted line. `NexusRefresh.cs:287`: reword the trailing comment so it holds no quoted phrase (meaning unchanged).
- [ ] `LoaderIdentity` matchers are not marked here: they share lines with sentences, and Task 4 restructures them.
- [ ] Baseline down for these files only. MpCompat, ManifestValidator, NexusRefresh, BethesdaPluginsPath,
  KnownFramework, FrameworkApplicability, Ue4ssAutoLocation and LuaScan reach zero. Suite green. Commit
  `refactor(core-text): mark the frameworks surface's names and close the unassigned files`.

### Task 3: Framework dependencies, the registry and usage

**Files:** `FrameworkDeps.cs`, `Frameworks/FrameworkRegistry.cs`, `Frameworks/FrameworkUsage.cs`, resx, ledger,
baseline. Tests: create `tests/ModManager.Tests/Text/FrameworksReadTheTableTests.cs`; FRT:137, FDT:78.

- [ ] Failing tests first:
  - a pseudo test per branch;
  - Review Focus 1: read `FrameworkDeps.Catalog` under invariant, then under the pseudo table, and the second Note
    comes back bracketed;
  - Review Focus 2: under `PseudoTable`, `StaleLoaders` finds `Mod Engine 2` and `UE4SS`, and `ForStrip` pairs a
    FromSoft row.
  Watch them fail.
- [ ] `FrameworkDeps.Catalog` becomes `public static IReadOnlyList<FrameworkDep> Catalog => Build();`, where `Build()`
  creates the six entries with `Note: CoreText.Get("FrameworkDeps_Note_<Name>")`. Six whole keys.
- [ ] `FrameworkDeps.Describe`: `{0} present` and `{0} missing` as two keys (`FrameworkDeps_ComponentPresent` and
  `FrameworkDeps_ComponentMissing`), converted by hand, since the fence can't see them. The `" - "` and `", "` joins
  and the `"part"` fallback stay in code. The fallback is unreachable per FCT:150: mark it `// not-prose`.
- [ ] `FrameworkRegistry`, lines 50 and 93 (one key) and lines 53 and 95 (one key):
  - "No install manifest" through `CoreFileNotFoundException(key, args, manifestPath)`, keeping `FileName`;
  - "Couldn't parse" through `CoreInvalidDataException`.
  - FRT:137 and FDT:78 move to `ThrowsAny<FileNotFoundException>`.
- [ ] `FrameworkUsage`: the six lines as whole keys. The console ternary (63 and 64) becomes two keys chosen by if/else
  around the whole call.
- [ ] Ledger every moved literal, lower the baseline, run the suite and the Release filter. Commit
  `refactor(core-text): framework dependencies, the registry and usage read the table`.

### Task 4: Loaders, UE4SS built-ins and BepInEx

**Files:** `LooseMods/LoaderIdentity.cs`, `ProxyLoaderRows.cs`, `Ue4ssBuiltins.cs`, `BepInExPlugins.cs`, resx,
ledger, baseline. Tests: extend `FrameworksReadTheTableTests.cs`; BPT:96.

- [ ] Failing pseudo tests per branch first, including Review Focus 1 for `Ue4ssBuiltins.Lookup` and the
  `LoaderIdentity` table (read once invariant, then pseudo).
- [ ] `LoaderIdentity.Known` becomes `(string Product, string ConsequenceKey)[]`, with each matcher literal on its own
  line, marked `// not-prose: lowercase product matcher`. `Consequence` resolves the key when called. The two asi
  matchers share one key (`LoaderIdentity_AsiPlugins`). The "rides on it" product consequence is the head key
  (`LoaderIdentity_IsProduct`: `"{0}" is {1}.`) plus the per-product key, joined with `" "` in code. The
  unidentified-file sentence (49-51) is one whole key. `Label`: `{0} (loader)` gets a key
  (`LoaderIdentity_Label_Unknown`). The two `{name} - {p}` forms carry no words: leave them as format strings in code.
- [ ] `ProxyLoaderRows`: `ProxyLoader_Headline` (`{0} - mod loader`), and the two three-literal Descriptions as two
  whole keys (`{0}` = known.Name in the second).
- [ ] `Ue4ssBuiltins`: the dictionary values become (Title, DescriptionKey, DocsUrl). `Lookup` builds
  `new Ue4ssBuiltin(title, CoreText.Get(key), url)`. Eleven whole description keys.
- [ ] `BepInExPlugins`: `CoreIOException("BepInEx_DisabledCopyExists", [name])`. BPT:96 moves to
  `ThrowsAny<IOException>`, keeping its Contains check.
- [ ] Ledger, baseline, suite, Release filter. Commit
  `refactor(core-text): loaders, UE4SS built-ins and BepInEx read the table`.

### Task 5: Load order

**Files:** `LoadOrderSupport.cs`, `Plugins/PluginOrderRules.cs`, `Scanner.cs` (line ~1630 only), resx, ledger,
baseline. Tests: extend `FrameworksReadTheTableTests.cs`.

- [ ] Failing pseudo tests per branch first, including every Task 1 load-order form (Review Focus 4).
- [ ] `BethesdaReason` and `IndependentReason` become `public static string … => CoreText.Get(...)`. Every reader
  compiles unchanged: grep for a `case` label or an attribute use first. `Scanner.cs:1630` throws
  `new CoreInvalidOperationException("LoadOrder_BethesdaReason", [])`.
- [ ] `WhyLeft` reuses `LoadOrder_AlreadyExists` and `LoadOrder_MirrorManaged`.
- [ ] The stuck sentence becomes two plural families on the real count, `LoadOrder_StuckTaken_one`/`_other` and
  `LoadOrder_StuckMirror_one`/`_other`, each a whole sentence with its clause inside. Nothing is spliced.
- [ ] The prefix line becomes two families, `LoadOrder_PrefixPlugins_*` and `LoadOrder_PrefixFiles_*`, chosen by
  if/else on `pluginGame`.
- [ ] The applied-by-renaming pair (117 and 118) becomes one family. Its singular has a literal `1`: pin both forms
  and don't ledger it.
- [ ] The rest:
  - `Removed 626's prefix from {n} file(s)…` becomes a family;
  - `626 left this as it is:` and `626 left these as they are:` become two keys, and the list and its `"."` stay
    joined in code;
  - `No files carry…` and `Load order applied.` become whole keys;
  - `626 didn't apply the load order: {0}.` keeps its list built in code;
  - `Load order applied. 626 left this mod as it is: {0}` and the plural form become two keys.
- [ ] `PluginOrderRules`: two whole keys. Line 28 repeats `{master}`, so use `{1}` twice in the value.
- [ ] Ledger, baseline, suite, Release filter. Commit `refactor(core-text): load order reads the table`.

### Task 6: Plugins.txt refusals

**Files:** `Plugins/PluginsTxtFile.cs` (the exception and `NoFileMessage`), `PluginsTxt.cs`, `PluginsTxtSync.cs`,
resx, ledger, baseline. Tests: extend `FrameworksReadTheTableTests.cs`; PDE:178 and PFT:118 (constructors only);
`CoreTextExceptionTests.cs` (a stand-in test beside `HeldCopyCollisionException`'s).

- [ ] Failing tests first:
  - `PluginsTxtException("PluginsTxt_NoFile", [])` under `PseudoTable` has a bracketed `Message`, while
    `CoreTextLog.English` and `ErrorRemedy.DescribeEnglish` give the English;
  - the agent pin from Task 1 stays green (Review Focus 3);
  - an intake of a Bethesda plugin while the game runs puts the localized sentence in `SkippedItem.Reason`.
- [ ] `PluginsTxtException` stays `sealed`, derives from `InvalidOperationException`, and implements `ICoreText` the
  `HeldCopyCollisionException` way. Remove the `(string)` constructor. The four throw sites become keyed:
  - `PluginsTxt_NoFile`;
  - `PluginsTxt_UnsafeName`;
  - `PluginsTxt_CloseGameNamed` / `PluginsTxt_CloseGame`, two whole keys for the ternary inside today's sentence,
    chosen by if/else.
- [ ] `NoFileMessage` becomes a property. `UnsafeNameMessage(string)` and `RunningMessage(string?)` keep their
  signatures and return `CoreText.Format(...)`. Every catch by type (Scanner:1667, 1683, 2372; MVM:2429, 2439) and
  `ErrorRemedy`'s two arms compile unchanged.
- [ ] PDE:178 and PFT:118 construct the keyed form. Their asserts don't change.
- [ ] Ledger, baseline, suite, Release filter. Commit `refactor(core-text): Plugins.txt refusals read the table`.

### Task 7: Docs

- [ ] Spec *Order of work*:
  - Mark item 6 done, with the fence count and the L6 carries: the load-order clause and list joins, the UE4SS
    " Ships with UE4SS." tails as eleven whole keys, `UnsafeNameMessage`'s stricter-than-the-rule wording, and the
    `" - "` and `", "` joins in `FrameworkDeps.Describe`.
  - Record MpCompat and ManifestValidator as marked, with the reason.
  - Re-cut item 7 into 7a, 7b and 7c, and give item 8 its real size, from the inventory's *Every other file in the
    baseline* table:
    - 7a, registration and setup: about 90 segments;
    - 7b, launch: about 40;
    - 7c, profiles and transport: about 56;
    - 8: about 97;
    - the exempt one-segment files, listed for marking in whichever PR touches them.
- [ ] `docs/roadmap.md`: a PR 6 line with the fence count.
- [ ] `.claude/rules/core-text.md`: add one line: "A static table (a catalog, a known-product list) holds keys and
  resolves them on read, never resolved text: a static initializer freezes the language at first touch." Add one more:
  a sealed type caught by type gets `ICoreText` in place, with `PluginsTxtException` as the second reference.
- [ ] Suite green. Commit `docs(core-text): frameworks and load order done, and PR 7 re-cut in three`.

## Not taken

- `EnginePresets.cs` and `GameDefinitionImport.cs`: PR 7a. The engine labels need their own ruling, and the dead
  `Hint` copy needs a decision.
- `LooseModScan.cs:59` (" - a loader in the game root", which embeds `LoaderIdentity.Label`): PR 8.
- MVM:3155's raw `ex.Message` on a framework uninstall failure, and the raw `JsonException` text a corrupt
  `install.json` shows: App copy and a behavior fix, L3.
- Rewording `UnsafeNameMessage` to match `IsSafeName`: a copy change, L6.
