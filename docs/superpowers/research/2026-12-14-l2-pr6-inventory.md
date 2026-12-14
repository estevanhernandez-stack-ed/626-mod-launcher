# L2 PR 6 inventory: frameworks, UE4SS, load order, Plugins.txt

Source: scanner replica (a line-for-line Python port of `CoreProseScanner`: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the 17 PR 6 files plus the four unassigned files (MpCompat, EnginePresets, ManifestValidator, GameDefinitionImport) and every other file in `core-prose-baseline.txt`. 98 counted segments in scope, and every file matches `core-prose-baseline.txt` exactly (FrameworkDeps 10, FrameworkRegistry 4, FrameworkUsage 6, KnownFramework 2, FrameworkApplicability 2, LoadOrderSupport 19, LoaderIdentity 11, ProxyLoaderRows 8, BethesdaPluginsPath 6, PluginOrderRules 2, PluginsTxt 1, PluginsTxtFile 1, PluginsTxtSync 2, Ue4ssBuiltins 21, Ue4ssAutoLocation 1, BepInExPlugins 1, LuaScan 1). The unassigned four also match (MpCompat 32, EnginePresets 23, ManifestValidator 21, GameDefinitionImport 13). The whole baseline sums to 486, equal to the file.
Class: UI = a person reads it in the App; AGENT = the MCP tool returns it (`+A` = the agent also reads it); LOG = thrown but never reaches a person; INTERNAL = matcher, token, identity, format string, regex, fence false positive (gets a `// not-prose` marker); PERSISTED = written to disk; CATALOG = data in a catalog record (names, descriptions).
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing. A test that compares a function to itself (`Assert.Equal(X.Message(), result.Refusal)`) is UNPINNED for the English and is marked SELF.

A segment is a regex capture, not a sentence. A nested quote inside an interpolation hole splits one literal in two and shifts the pairing, so a counted segment is sometimes the gap between two literals (marked "artifact"), and one sentence spread over three `+`-joined lines is three segments. The source has em-dash characters (shown as `-` here).

Abbreviations. MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, TP `src/ModManager.App/Tools/ToolsPanel.xaml.cs`, MW `src/ModManager.App/MainWindow.xaml`. Tests under `tests/ModManager.Tests/`: FCT FrameworkComponentTests, FDM FrameworkDepsModelTests, FDC FrameworkDepsCatalogTests, FRT Frameworks/FrameworkRegistryTests, FDT Frameworks/FrameworkDisableTests, FUT Frameworks/FrameworkUsageTests, LNR LoadOrderNoRenameTests, LRT LooseRootTruthTests, PLR ProxyLoaderRowsTests, POR Plugins/PluginOrderRulesTests, PFT Plugins/PluginsTxtFileTests, PTT Plugins/PluginsTxtToggleTests, PRT Plugins/PluginsTxtReorderTests, PIT Plugins/PluginsTxtIntakeTests, BPT BepInExPluginsTests, BMT BuiltinMetadataTests, UBT Ue4ssBuiltinsTests, PDE Text/PatchDayErrorStaysEnglishTests.

## How a thrown message reaches a person on this surface (read this first)

`ErrorRemedy.Body` switches on TYPE (`src/ModManager.Core/ErrorRemedy.cs`):

- `Plugins.PluginsTxtException => e.Message` (shown whole, no suffix) and, in `BodyEnglish`, `CoreTextLog.English(e)`. So this sealed type is shown verbatim and its English must survive on disk: PDE:178 puts `new PluginsTxtException("The game is running.")` through `DescribeEnglish`. It does not implement `ICoreText` today.
- `FileNotFoundException` / `DirectoryNotFoundException`: message DROPPED, `ErrorRemedy_Missing` shown. `FrameworkRegistry`'s two "No install manifest" texts are shadowed on every path that goes through `Describe`. Two App paths print the message raw and so un-shadow it: `MVM.UninstallFramework` (MVM:3155, `$"Couldn't uninstall {frameworkId}: {ex.Message}"`) and `VanillaLaunch` (`r.Error` / `ex.Message`, `VanillaLaunch.cs:~121, ~147`, shown at MVM:2819, 2847).
- `IOException` (Win32 in-use / disk-full) is replaced by a generic; any other `IOException` (and a keyed `CoreIOException` / `CoreInvalidDataException`, which are `IOException`s) falls to `Sentence(e.Message) + try-again suffix`. `BepInExPlugins`'s IOException never reaches `ErrorRemedy` bare: `Scanner` wraps it in `CoreInvalidOperationException("Scanner_EnableFailed"/"Scanner_DisableFailed", [name, CoreTextArg.MessageOf(e)], e)` (Scanner:744-745, 894-895, 1285-1286), so the inner text rides inside an already-keyed sentence.
- `InvalidOperationException` default: sentence + suffix. `Scanner.cs:1630` throws a plain `InvalidOperationException(LoadOrderSupport.BethesdaReason)` (see bugs).

The agent (`src/ModManager.Mcp`) never references any of the 17 files directly (grep of Mcp for LoadOrder, Plugins., Ue4ssBuiltins, LoaderIdentity, ProxyLoaderRows, FrameworkDeps, FrameworkUsage, BepInExPlugins, LuaScan, Ue4ssAutoLocation: no hits). It reaches them two ways: `ErrorRemedy.Describe(e)` in `GameWriteTools.cs:134, 235` and `IntakeTools.cs:137, 216` (so a `PluginsTxtException` refusal reaches `set_mod_enabled` and `intake`), and `ModTools.cs:140` `displayTitle = m.DisplayName` in `list_mods` (so `ProxyLoaderRows`' DisplayName and `Ue4ssBuiltins`' Title are AGENT +A). `Program.cs:6` runs `McpCulture.Pin()`, so the agent gets the neutral table, English.

## FrameworkDeps.cs (10: UI 7, INTERNAL 3)

Catalog is `static ... Catalog { get; } = new[]`, built once at type init. `Note`, `Name`, `GetUrl` are positional parameters of the `FrameworkDep` record (construction in FDM:17, FCT:187 passes `Note:` literals). Notes display only as a tooltip: MVM:1183 `MissingFrameworkNote = primaryMissing?.Note` -> MW:632 `ToolTipService.ToolTip`. `Describe()` display: MVM:203-206 `MissingFrameworksSummary` ("Missing: " + joined) -> strip chip; MVM:1055 builds `_presences`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 83 | `{Dep.Name} - {string.Join(` (artifact: a split of `$"{Dep.Name} - {string.Join(", ", parts)}"`) | UI | no | the real literals are `"{Label(c)} present"` / `"{Label(c)} missing"` (line 82, one word each, invisible to the fence), the `" - "` join, `", "` join and the `"part"` fallback in `Label` (line 87). Two states x a list joined in code; comma list | PINNED FCT:108 (`UE4SS - loader present, runtime missing`), :115 (bare name); GameStateStripTests:303 feeds the string in | MVM:203-206 -> MissingFrameworksSummary |
| 110 | Required for Lua mods and Blueprint LogicMods paks. Plain content paks don't need it. | CATALOG (UI) | no | whole sentence; product nouns UE4SS-adjacent stay English | UNPINNED (FDC:55 non-blank only) | MW:632 tooltip via MVM:1183 |
| 130 | Unity plugin loader. Required for any .dll mod under BepInEx/plugins/. | CATALOG (UI) | no | whole | UNPINNED | same |
| 140 | Stardew Valley mod loader. Required for any folder mod under Mods/ with a manifest.json. | CATALOG (UI) | no | whole | UNPINNED | same |
| 144 | `Name: "Mod Engine 2"` | INTERNAL | no | identity: `StaleLoaders.cs:108` `Single(d => d.Name == "Mod Engine 2")`, `FrameworkApplicability.FromSoftRowNeeds`, `ForStrip`'s `needed.Contains(d.Name)`, MVM:2567. Also displayed as chip text, a product noun | n/a | strip chip, row chip |
| 155 | FromSoft folder-based mod loader. Required for /mod folder mods; not needed for direct-inject loose files. | CATALOG (UI) | no | whole | UNPINNED | tooltip |
| 159 | `Name: "Elden Mod Loader"` | INTERNAL | no | identity: MVM:1155 `primaryMissing?.Name == "Elden Mod Loader"`, `StaleLoaders.cs:95`, `FromSoftRowNeeds`, `ProxyLoaderRows.Known`, `KnownFramework.DisplayName` | n/a | chip |
| 176 | Elden Mod Loader - DLL proxy that direct-inject ER mods chain through (dinput8.dll). Only needed if you run a direct-inject mod that doesn't bring its own proxy; Seamless Co-op and ReShade do. | CATALOG (UI) | no | whole; em-dash inside; product nouns | PARTIAL FDC:45 (`Contains("Elden Mod Loader", entry.Note)`) | tooltip |
| 180 | `Name: "Forge or Fabric"` | INTERNAL | no | name, a product-noun phrase with an English "or" | n/a | chip |
| 187 | Minecraft mod loader. Forge OR Fabric - install whichever matches your modpack. | CATALOG (UI) | no | whole | UNPINNED | tooltip |

Spec ruling needed: catalog sentences (the six Notes) are displayed copy, not names. Precedent (PR 5) left catalog LABELS as data. These are sentences, so keying them is the consistent read; the cost is the record shape (see Plan inputs, risk 3).

## Frameworks/FrameworkRegistry.cs (4: LOG/UI 4, two sentences at two sites each)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 50 | No install manifest for framework '{frameworkId}'. | UI (raw paths) / LOG (via Describe) | `FileNotFoundException(msg, manifestPath)` (Uninstall) | whole; `ex.FileName` carries the path | TYPE-only FRT:137 exact `Throws<FileNotFoundException>` | MVM:3155 raw; Safe Clear `UninstallFrameworks` (`RestorePointEngine.cs:724-727`, inside the clear try) ; shadowed by `ErrorRemedy_Missing` elsewhere |
| 53 | Couldn't parse manifest for '{frameworkId}'. | UI (raw) | `InvalidDataException` (Uninstall; only on a literal `null` JSON body: a malformed file throws a raw BCL `JsonException` instead) | whole | UNPINNED | MVM:3155 raw |
| 93 | No install manifest for framework '{frameworkId}'. | UI via VanillaLaunch | `FileNotFoundException` (`LoadManifest`, used by `Disable`/`Enable`) | same text as 50, one key | TYPE-only FDT:78 exact `Throws<FileNotFoundException>` | `VanillaLaunch` `r.Error` -> MVM:2819 "Couldn't switch to vanilla: ...", MVM:2847 |
| 95 | Couldn't parse manifest for '{frameworkId}'. | UI via VanillaLaunch | `InvalidDataException` | same as 53 | UNPINNED | same |

Keyed forms: `CoreFileNotFoundException(key, args, fileName)` keeps `FileNotFoundException`; `CoreInvalidDataException` is an `IOException` (`InvalidDataException` is sealed), so any `catch (InvalidDataException)` on these two would stop firing. Grep of src for a catch of it around FrameworkRegistry: none (`VanillaLaunch` and MVM catch `Exception`). Exact-type asserts to move to `ThrowsAny`: FRT:137, FDT:78.

## Frameworks/FrameworkUsage.cs (6: UI 6)

Reach: `FrameworkUsage.Describe` <- MVM:258 `FrameworkUsageFor` <- TP:99-103 `OnFrameworkClick`: `UsageTip.Subtitle = string.Join("\n", usage.Lines) + "\n\nDocs: {url}"` (the "Docs:" and "How to use" are App literals). Read live from the framework's own ini each click, so the culture is read per call (no static freeze).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 51 | UE4SS loads with the game - just launch it normally. There's no separate .exe to run. | UI | no | whole, two sentences, em-dash | UNPINNED (FUT:96 `Contains("game")`) | TP:101 |
| 58 | Hot-reload Lua mods in-game: Ctrl + {hotKey}. | UI | no | whole; key name is data, "Ctrl" is a literal in the sentence | PARTIAL FUT:42, 71 (`Ctrl + R`, `Ctrl + F5`) | TP:101 |
| 63 | Debug console: on - it opens with the game. | UI | no | ternary of two whole sentences (63/64): one key per branch | PARTIAL FUT:53, 72 (`Console`) | TP:101 |
| 64 | Debug console: off - enable ConsoleEnabled in ue4ss/UE4SS-settings.ini to turn it on. | UI | no | same ternary; setting and path are data | PARTIAL FUT:53 | TP:101 |
| 66 | Mods go in: {modsPath} | UI | no | label + path | PARTIAL FUT:85 (`Contains(expectedMods)`) | TP:101 |
| 72 | Installed at: {installPath} | UI | no | label + path (`Generic`) | PARTIAL FUT:126 | TP:101 |

## Frameworks/KnownFramework.cs (2: INTERNAL/CATALOG 2)

| line | literal excerpt | class | notes | pin |
|---|---|---|---|---|
| 33 | `DisplayName: "Elden Mod Loader"` | CATALOG, INTERNAL identity | Product noun. Shown in `FrameworkInstallDialog` and `MVM.UninstallFramework` ("Uninstalled {DisplayName}.", MVM:3153). Spec: product nouns stay English. | n/a |
| 59 | `Author: "RE-UE4SS team"` | CATALOG | A credit line, "by {Author}" at `FrameworkInstallDialog.xaml.cs:17`. A name, not a sentence; fence false positive (two words). | n/a |

Both get `// not-prose: catalog name`.

## FrameworkApplicability.cs (2, one line: INTERNAL)

| line | literal excerpt | class | notes |
|---|---|---|---|
| 31 | `mod.IsFolder ? "Mod Engine 2" : "Elden Mod Loader"` | INTERNAL-matched | Return values are compared against `FrameworkDep.Name` (`ForStrip`, MVM:1135 row chip) and shown as the chip's framework name. One line carries both, so one marker covers both. |

## LoadOrderSupport.cs (19: UI 19)

All reach the person as a status line or a strip chip. Display: `Reason` -> MVM:2416 `StatusText` (entering load-order mode) and `LoadOrderApplyResult.Describe` (MVM:2486 `status = result.Describe()`); `LoadOrderUndoPlan.Describe` -> MVM:1275 plan -> `LoadOrderPrefixed` (MVM:609) -> the LOAD ORDER chip; `LoadOrderUndoResult.Describe` -> MVM:2194 `StatusText`. Not persisted, not agent-visible. Existing resx keys reusable byte-for-byte: `LoadOrder_AlreadyExists` ("{0} already exists", resx:213) and `LoadOrder_MirrorManaged` ("a mirror folder is managed by {0}", resx:212) already carry the exact clauses `WhyLeft` hard-codes at 85; `LoadOrder_AnotherTool` (172) and `LoadOrder_RenameFailed*` (214-215) feed `LeftAlone` / `Failures` from `Scanner`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 32 | 626 arranges plugins through Plugins.txt on Skyrim Special Edition, Fallout 4 and Starfield. On this game it won't rename them, because the game would stop finding them. | UI | no (`const string BethesdaReason`; also thrown at Scanner:1630) | `const`, so it must become a property (as `SaveWritePolicy` did in PR 5); game names are product nouns | SELF only: LNR:68, 175 compare `Reason` to the constant | MVM:2416 |
| 34 | Load order doesn't apply to these mods - they load independently. | UI | no (`const IndependentReason`) | `const`; also the fallback in `Describe` and MVM:2416 | SELF only: LNR:186 | MVM:2416, MVM:2486 |
| 85 | {Taken ?? To} already exists | UI | no | `WhyLeft` ternary arm 1; equals key `LoadOrder_AlreadyExists`. A clause later spliced as `"{From} ({WhyLeft})"` in `LoadOrderUndoResult.Describe` | PINNED LNR:126, 326, 420 (inside the whole line) | MVM:2194 |
| 85 | a mirror folder is managed by {MirrorHeldBy} | UI | no | arm 2; equals `LoadOrder_MirrorManaged` | PINNED LNR:314 | MVM:2194 |
| 105 | its original name is taken | UI | no | clause of the stuck sentence, plural by ternary | PINNED LNR:336 (whole line, one) | strip chip |
| 105 | their original names are taken | UI | no | same, plural arm | UNPINNED | strip chip |
| 106 | 626 can't safely put its original name back | UI | no | mirror-held clause, one | UNPINNED | strip chip |
| 106 | 626 can't safely put their original names back | UI | no | plural | UNPINNED | strip chip |
| 107 | `)} 626's load-order prefix, but {why}; see the status for which.` (artifact tail of `$"{n} {(one ? "file carries" : "files carry")} 626's load-order prefix, but {why}; ..."`) | UI | no | one sentence built from count + verb-by-ternary + a spliced clause `{why}`: the spec's L6 "clause splice". Whole-sentence keys need 4 (taken/mirror x one/other), the clause not spliced | PINNED LNR:336 (one, taken); GameStateStripTests:381 feeds the same text in by hand | strip chip |
| 113 | `)} a load-order prefix from 626.` (artifact tail of `$"{n} {noun} {(one ? "carries" : "carry")} a load-order prefix from 626."`) | UI | no | noun picked by ternary (plugin/plugins/file/files) AND verb by ternary: 4 whole sentences (plugin/file x one/other) | PINNED LNR:102 (1 plugin), :364 (2 files). `2 plugins` and `1 file` (plugin game) UNPINNED | strip chip |
| 117 | Load order applied by renaming 1 file. Undo puts the original name back. | UI | no | singular arm has a hard-coded `1`, so no `{0}` (ledger cannot hold it: pin both forms) | PINNED LNR:139 | strip chip |
| 118 | Load order applied by renaming {n} files. Undo puts the original names back. | UI | no | plural arm; `CoreText.Plural` family with the 117 singular | PINNED LNR:371 | strip chip |
| 135 | Removed 626's prefix from {Renamed} file{(Renamed == 1 ? (artifact: split at the ternary) | UI | no | inline `"s"` plural built in code | PINNED LNR:92 (4 files), :105 (1 file) | MVM:2194 |
| 141 | 626 left this as it is:  | UI | no | lead chosen by `left.Count == 1`; "this"/"these", "it is"/"they are": two whole keys. Followed by a list joined in code and a `"."` | PINNED LNR:126 (one); :326 (many) | MVM:2194 |
| 141 | 626 left these as they are:  | UI | no | arm 2 | PINNED LNR:326 | MVM:2194 |
| 144 | No files carry 626's load-order prefix. | UI | no | whole | UNPINNED | MVM:2194 |
| 172 | 626 didn't apply the load order: {list}. | UI | no | `{list}` is `"{Mod} ({Why.TrimEnd('.')})"` joined by ", " in code: a clause splice plus a trimmed final period | PINNED LNR:499, IntakeRefusalTextTests:162, 170, ScannerClauseTextTests:226, 230; PARTIAL LNR:469 | MVM:2486 |
| 173 | Load order applied. | UI | no | whole | PINNED LNR:484 | MVM:2486 (and MVM:2471 default) |
| 174 | Load order applied. 626 left {(LeftAlone.Count == 1 ? (artifact) | UI | no | ternary inside the sentence ("this mod as it is" / "these mods as they are") plus the list: two whole keys | UNPINNED | MVM:2486 |

Also in this file and invisible to the fence: none (every string is counted). `WhyLeft`, `Describe(bool pluginGame)` take `pluginGame` to pick the noun.

## LooseMods/LoaderIdentity.cs (11: UI 8, INTERNAL 3)

`Consequence` display: MVM:1642-1644 `GateLooseLoaderDisableAsync` -> `ConfirmLooseLoaderDisable(row.DisplayName, consequence)`, a confirm dialog, on both the loose-root loader toggle (MVM:1655) and the proxy-loader toggle on any engine (MVM:1665). `Label` display: `LaunchVerifier.cs:147-149` (verification line "{name} is loaded in the game") and `LooseModScan.cs:59` (evidence string, PR 8 file). The `Known` array is a `static readonly` tuple table.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 24 | ReShade and any addons that ride on it will not load. | UI | no | whole; the matcher `"reshade"` is a single word (not counted) but is a match key on the same line | PARTIAL LRT:~170 (`Contains("ReShade")`, `Contains("addons")`) | MVM:1643 dialog |
| 25 | `"dlss enabler"` | INTERNAL | no | lowercase substring matcher, same line as its consequence: a `// not-prose` marker would also hide the consequence, so split the line first | n/a | none |
| 25 | DLSS and frame generation will not be available. | UI | no | whole | PARTIAL LRT:~172 (`Contains("frame generation")`, no "ASI") | MVM:1643 |
| 26 | `"ultimate asi loader"` | INTERNAL | no | matcher; must precede 27 (first `Contains` wins) | n/a | none |
| 26 | Every .asi plugin in the game folder will not load. | UI | no | whole; same text as 27, one key | UNPINNED | MVM:1643 |
| 27 | `"asi loader"` | INTERNAL | no | matcher | n/a | none |
| 27 | Every .asi plugin in the game folder will not load. | UI | no | duplicate of 26 | UNPINNED | MVM:1643 |
| 49-51 | "{fileName}" is a loader other mods ride on. Several different loaders ship under this filename, so 626 can't tell which one this is from the file alone - anything depending on it will stop loading. | UI | no | one sentence pair over three `+`-joined literals (3 segments); filename in quotes | PARTIAL LRT:~183 (`Contains("can't tell which one")`) | MVM:1643 |
| 55 | "{fileName}" is {p}. Anything that rides on it will stop loading. | UI | no | head sentence + tail, `{p}` is a product string read from the DLL (data) | PARTIAL LRT:188 (`Contains("rides on it")`) | MVM:1643 |
| (invisible) | `"{name} (loader)"` (line 83), `"{name} - {p}"`, `"{name} - {p} {v}"` (85-86) | UI (hand-convert) | no | `Label`: "(loader)" is one word so the fence cannot see it | PINNED LRT:141-152 | LaunchVerifier:149, LooseModScan:59 |

The product `Consequence` for a recognised product is `"\"{fileName}\" is {p}. " + match.Consequence`: two sentences joined with a space in code, with the second chosen from the table. Convert as head key + per-product key joined by `" "`, not as one spliced string. Because the table holds the sentence, resolve it at call time (a static array of resolved strings would freeze the culture).

## ProxyLoaderRows.cs (8: UI 7, INTERNAL 1)

DisplayName reaches the person in the mod row title and the agent in `list_mods` (`ModTools.cs:140`, AGENT +A, English via the invariant pin). Description is shown in the row detail (not read by the agent). `Known` is `internal static readonly` and is also compared by `StaleLoaders.cs:97` `Known.Single(k => k.Name == name)`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 45 | `"Elden Mod Loader"` (KnownProxyLoader name) | INTERNAL identity + CATALOG | no | matched by `StaleLoaders:97`; product noun | PARTIAL PLR:136 | row title |
| 81 | `{name} - mod loader` | UI +A | no | ternary arm 1 (no signature): equals existing key `Adoption_Headline_Loader` ("{0} - mod loader", resx:471) byte for byte. Arm 2 `"{known.Name} ({name})"` has no words (invisible, nothing to convert) | PINNED PLR:145 | row title; `list_mods` displayTitle |
| 91-93 | Loaded into the game by Windows on every start. 626 did not install this - several different loaders ship under this filename, so it can't be named from the file alone. Turning it off steps the file aside; mods that ride on it will stop loading. | UI | no | one description over three literals (3 segments) | PARTIAL PLR:147 (`Contains("can't be named from the file alone")`) | row detail |
| 94-96 | {known.Name} - loaded into the game by Windows on every start, and what the mods here ride on. 626 did not install this, so it isn't tracked for updates. Turning it off steps the file aside; every mod that needs it will stop loading. | UI | no | one description over three literals; `{known.Name}` is a product noun arg | PARTIAL PLR:97, 123 (`Contains("626 did not install this")`) | row detail |

## Plugins/BethesdaPluginsPath.cs (6: INTERNAL 6)

| line | literal excerpt | class | notes |
|---|---|---|---|
| 48-53 | Skyrim Special Edition / ... MS / ... GOG / ... EPIC / Fallout4 MS / Fallout4 EPIC | INTERNAL | `FolderName`: the real folder names under `%LocalAppData%` where the game keeps its own Plugins.txt. Identity of an on-disk path, never shown. Lines 54-55 (`Fallout4`, `Starfield`) are one word so uncounted. Six `// not-prose: the game's own AppData folder name` markers; changing any of them points 626 at the wrong file. |

## Plugins/PluginOrderRules.cs (2: UI 2)

Reach: `Scanner.ApplyPluginsTxtOrder` (Scanner:1674, 1680) -> `LoadOrderApplyResult.Refusal` -> MVM:2484 `StatusText = result.Refusal`. Plain strings, not exceptions.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 25 | {plugin} is a regular plugin, so it loads after every master. 626 won't place it above {master}. | UI | no | whole, two data args | PINNED POR:34; SELF PRT:77 | MVM:2484 |
| 28 | {plugin} needs {master}, so it has to load after it. 626 won't move it above {master}. | UI | no | whole; `{master}` used twice (a repeated hole, key uses `{0}` twice or three args) | PINNED POR:41; SELF PRT:89 | MVM:2484 |

## Plugins/PluginsTxt.cs, PluginsTxtFile.cs, PluginsTxtSync.cs (1 + 1 + 2: UI 4)

`PluginsTxtException(string message) : InvalidOperationException(message)` is sealed, caught by type at Scanner:1667, 1683, 2372 and MVM:2429, 2439 and named in `ErrorRemedy`. Tests construct it with free text (PDE:178, PFT:118) and `Assert.Throws<PluginsTxtException>` / `ThrowsAsync<...>` exact (PFT:22, 24; PTT:126, 162, 175, 186). The keyed version must stay this same type (as `HeldCopyCollisionException` does: sealed, `InvalidOperationException`, `ICoreText`), keep a plain-string constructor for those tests, and add a `(key, args)` one. A subclass would break the exact-type asserts.

| file:line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| PluginsTxt.cs:132 | 626 can't list "{name}" in Plugins.txt yet: its name has characters outside plain English letters and numbers. | UI +A | `PluginsTxtException` (PluginsTxtSync:50 `GuardWritable`) | whole; method `UnsafeNameMessage(string)` is public static, used by tests | SELF only: PTT:163, 187, 212 (`Contains(... .TrimEnd('.'))`); English UNPINNED | toggle/enable-all via `ErrorRemedy` -> status; agent `set_mod_enabled` and `intake` |
| PluginsTxtFile.cs:10 | Launch the game once first, so it creates its plugin list. | UI +A | `PluginsTxtException` (PluginsTxtFile:18, PluginsTxtSync:51) | `public const string NoFileMessage` -> property | PINNED PFT:23 (whole); SELF PIT:114, PRT:128, PTT:176 | status line; Refusal MVM:2484; intake `Skipped.Reason` (Scanner:2372-2376 -> `IntakeTools.cs:225`) |
| PluginsTxtSync.cs:43 | `Close {(... ? ` + ` : gameName)} first. It rewrites its plugin list when it exits, and that would undo this change.` (two artifacts of one sentence) | UI +A | `PluginsTxtException` (PluginsTxtSync:61 `GuardNotRunning`) | ternary INSIDE the sentence: `gameName` or the literal "the game". Two whole keys (named, unnamed) | PINNED PTT:127 (named, whole); SELF PFT:119, PIT:101, PRT:115 | same as above |

Persisted: none. `Scanner.cs:2372` copies `e.Message` into `SkippedItem.Reason` (a display and agent string, not written to the manifest). A restore point's `RestorePluginsTxt` swallows the exception. `PluginsTxtWriteCheck.RedirectedMessage` (App) is App text.

## Ue4ssBuiltins.cs (21: CATALOG 21)

`Catalog` is a `static readonly Dictionary` built at type init. Display: `Metadata.cs:89-95` sets `m.BaseTitle`/`DisplayName` (Title), `m.Description`, `m.Source` (DocsUrl) on a built-in UE4SS mod row; Title is also the agent's `displayTitle`. The folder-name key (`BPModLoaderMod`, ...) is identity.

| line | literal excerpt | class | notes | pin |
|---|---|---|---|---|
| 17, 19, 21, 23, 25, 27, 29, 33, 35, 37 | Titles: Blueprint Mod Loader, BP ModLoader Generic Functions, Console Enabler, Console Commands, Cheat Manager Enabler, Line Trace, Split Screen, Actor Dumper, Lua Profiler, Shared (UE4SS internal) | CATALOG, AGENT +A | These are the in-game mod names (the real mods are `ConsoleEnablerMod` etc.), UE4SS product nouns, listed in the agent's `displayTitle`. Spec: product nouns stay English. `Keybinds` (31) is one word, uncounted. Recommend data with `// not-prose: catalog title`, on its own line | PINNED BMT:30 (`Console Enabler`) |
| 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38 | Descriptions, e.g. "Loads Blueprint (LogicMods) pak mods. Required for blueprint mods to load. Ships with UE4SS." | CATALOG (UI) | Displayed in the row description. Eleven whole sentences, each ending in " Ships with UE4SS." (repeat, so either eleven whole keys or one shared tail key joined by " "; the rule prefers whole). Resolve in `Lookup()`, never in the static dictionary | UNPINNED (BMT:31, UBT:28-29 non-blank only) |

## Ue4ssAutoLocation.cs (1: INTERNAL)

| line | literal excerpt | class | notes |
|---|---|---|---|
| 15 | `UE4SS Mods` | INTERNAL (dead) | `LocationLabel` goes into `ModLocationCtx.Label`; nothing reads a `ModLocationCtx.Label` for display (grep of Core, App, Mcp: `ModTools.cs:41` and `GameSetupDialog.xaml.cs:139` read the REGISTRY location's label, not the ctx). Key it anyway only if a reader appears; otherwise `// not-prose: location label, never shown`. |

## BepInExPlugins.cs (1: UI)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 50 | "{name}" already has a disabled copy - resolve it first. | UI | `IOException` (`SetEnabled`, enable path / disable path) | whole; quoted name | PARTIAL + exact type BPT:96-97 (`Assert.Throws<IOException>` then `Contains("already has a disabled copy")`) | wrapped by Scanner:745/895/1286 as `Scanner_EnableFailed`/`_DisableFailed` with `MessageOf(e)`, then status; `RestorePointEngine.cs:740, 865` swallow |

Keyed form `CoreIOException` is still an `IOException`, so `Assert.Throws<IOException>` (exact) must move to `ThrowsAny<IOException>` (BPT:96).

## LuaScan.cs (1: INTERNAL)

| line | literal excerpt | class | notes |
|---|---|---|---|
| 19 | `RegisterKeyBind\s*\(\s*Key\.(\w+)\s*(?:,\s*\{([^}]*)\})?` | INTERNAL | regex; the escape strip leaves words. `// not-prose: regex`. |

## Hand-convert literals (invisible to the fence) and the other Frameworks/* and Plugins/* files

`Frameworks/FrameworkInstaller.cs`: zero prose, because PR 2a already converted it (every message is a `FrameworkInstaller_*` key; the only other literals are paths and `yyyyMMddHHmmss`). Absent from the baseline for the right reason. `Plugins/InstalledPluginsStore.cs`, `ModSourceRegistry`, `PluginFeedInstaller`, `PluginGate`, `PluginHeader` (`TES4`, `MAST`), `PluginIndex`, `PluginIntegrity`, `PluginSignature`, `PluginSigningKey`, `PluginsTxtEnvironment`, `PluginsTxtRedirect`, `SourceMetadataMapper`, `StalePluginPlan`: none holds a counted or an invisible sentence (a literal scan for 3+ letter non-path strings found only format strings and identifiers).

Invisible literals inside the in-scope files, to hand-convert:

| file:line | literal | why the fence misses it | action |
|---|---|---|---|
| FrameworkDeps.cs:82 | `$"{Label(c)} present"`, `$"{Label(c)} missing"` | one word each after the hole strip | key as `{0} present` / `{0} missing`, or fold into two whole keys |
| FrameworkDeps.cs:87 | `"part"` (the fallback label for an unnamed component) | one word | key `FrameworkDeps_UnnamedPart`, or keep (FCT:150 says unnamed halves cannot ship) |
| FrameworkDeps.cs:83 | `" - "` and `", "` joins | no words | a join in code; carried to L6 like other joined lists |
| LoaderIdentity.cs:83 | `$"{name} (loader)"` | one word | key `LoaderIdentity_Label_Unknown`; PINNED LRT:151-152 |
| LoaderIdentity.cs:85-86 | `$"{name} - {p}"`, `$"{name} - {p} {v}"` | no words | format keys or keep; PINNED LRT:143 |
| LooseModScan.cs:59 (PR 8 file) | " - a loader in the game root" | counted there (PR 8) | note the dependency on `LoaderIdentity.Label` |

## Unassigned files

### MpCompat.cs (32): exempt, INTERNAL-matched

Every segment is a phrase in `SpOnlyPhrases` / `RiskyPhrases` / `SafePhrases` (lines 36-38, 42-44, 48-51) matched with `text.ToLowerInvariant().Contains(p)` against an AUTHOR's English readme or description (`InferFromText`). They are not our sentences; translating them would stop the match. Display: none (the output is a `MpRisk` enum, `ModRowViewModel.cs:202`). Pin: `MpCompatTests` exist by behavior. Recommendation: exempt, 10 `// not-prose: matched against an author's English readme text` markers (one per array line; a marker hides the whole line), baseline 32 -> 0. No PR work beyond that. Note for L6, not L2: a non-English readme never matches.

### EnginePresets.cs (23): PR 7

| line | literal | class | notes |
|---|---|---|---|
| 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34 | `Label`: Unreal Engine 4/5 (.pak), Bethesda (Creation Engine), Minecraft (Forge/Fabric), BepInEx (Unity), SMAPI (Stardew Valley), Source / Source 2, MelonLoader (Unity), FromSoftware (Mod Engine 2), Decima (loose-root), Custom (set manually), Frostbite (EA) | UI, CATALOG | Engine dropdown text: `AddGameDialog.xaml.cs:83, 110` (also the Steam import rows) and `GameSetupDialog.xaml.cs:148`. Mostly product nouns; the translatable parts are "(set manually)", "(loose-root)", "(.pak)". UNPINNED (`EnginePresetsTests:69` non-empty). Needs a ruling: keep as data like the save-type labels, or key the labels whose parenthetical is prose. |
| 15, 17, 19, 21, 23, 25, 27, 29, 31, 33, 35 | `Hint`: "Mods are pak/ucas/utoc under ...", "Skyrim/Fallout/Starfield mods live in the Data folder.", ... | CATALOG, dead | `EnginePreset.Hint` is read nowhere in App, Mcp or Core (grep for `.Hint` on a preset: none). Eleven sentences nobody sees. Recommend deleting the field's text from the fence by marking, or keying if a reader is planned. Do not spend keys on dead copy. |
| 86 | ` Mod Launcher` (`WindowTitle = name + " Mod Launcher"`) | PERSISTED | The default window title written into `games.json` (`GameEntry.WindowTitle`). A product name concatenated to the game name and persisted: leave English, marker. Also the `"Game"` fallback name (line 69, one word, invisible) is persisted as the game's name. |

Display of `Label` in the agent: none (`GameWriteTools.cs:58-60` prints engine KEYS in an agent-only error).

### Manifest/ManifestValidator.cs (21): exempt, INTERNAL (developer text)

`LoaderReleaseProblem`, `LoaderProblem` and `ExtraTreeProblem` return reason strings. In the app they are only tested `is not null` (`ManifestValidator.cs:104, 120`; the result lists hold ids, not texts). The text reaches a person only through the manifest miner CLI (`tools/ManifestMiner/LoaderOverrides.cs:78`, `OverridesValidate.cs:87-89` where `why` is spliced into "has an extra mod tree '{tree}' that {why}") at build time, and `LoaderReleaseWatch.cs`. UNPINNED. They name JSON field names (`displayName`, `steamAppId`, `getUrl`). Recommendation: `// not-prose: curator diagnostic for the manifest miner, never shown in the app` on the 21 lines (or list the file in `CoreProseFenceTests.Exempt` with that reason), baseline 21 -> 0. No `CoreText` use: `Core` stays free of keys the miner would then need to carry.

### GameDefinitionImport.cs (13): PR 7

UI: `AddGameDialog.xaml.cs:146-149` (`ShowProfileStatus(string.Join("  ", result.Errors), "ThemeDanger")`) and :205-224 (batch rows `SKIPPED  {name}` + errors). Errors are `IReadOnlyList<string>`, plain strings (no exception). The user pastes JSON an LLM wrote, and the messages quote JSON field names (`name`, `engine`, `saveRoot`, `saveSubPath`, `modPath`, `steamAppId`: INTERNAL data, passed as args), engine keys and the allowed lists. Segments: 40 (Expected a JSON array of profiles.), 46 and 55 (`"Not valid JSON: " + e.Message`, BCL `JsonException` text embedded: not a keyed exception, so `MessageOf` does not apply, pass `e.Message` as an English arg), 56 (Empty profile.), 59, 60, 63, 66 (Missing required field: {0}. x4, one key), 62 (+ tail artifact) and 65 (Unknown engine / saveRoot, `Allowed: {string.Join(", ", ...)}` list joined in code), 70 (The {label} path must be relative ...), 73 (steamAppId must be digits only: ...). Pin: PARTIAL, `GameDefinitionImportTests:37-70, 107` (`Contains("engine"/"saveRoot"/"path"/"name"/"array"/"steamAppId")`, case-insensitive). Needs English pins first (whole strings).

## Every other file in the baseline

PR numbers follow the spec's PR 7 (registration, setup, launch, profiles, transport) and PR 8 (mod rows, tree text, browse offers, empty states, hints, library check). PR 7 as scoped is far over the spec's ~65 (186 segments): propose 7a/7b/7c below. "exempt" = `// not-prose` marker or `Exempt` entry, no key.

| file | count | proposed PR | one-clause reason |
|---|---|---|---|
| AppSettingsFile.cs | 2 | 7a | two refusals about saving settings (persistence sibling of RegistryStore) |
| ArchiveReader.cs | 2 | 7c | archive entry / destination exists, intake plumbing; check if LOG |
| BaseGameFiles.cs | 3 | 8 | line 46 is a regex (exempt); 388/391 are `BaseGameFileException` refusals (an `ErrorRemedy` type arm, like PluginsTxtException) |
| BulkSnapshot.cs | 2 | 7c | "bulk change" profile-name token (exempt, matched) and "Saved your current set as ..." (UI) |
| Catalog/KnownDirectInjectMod.cs | 5 | exempt | catalog identities (`DLL mod loader` is matched by name; Seamless Co-op, ERSS2 Frame Gen are product nouns) |
| CurseForgeClient.cs | 1 | 8 | "CurseForge request failed (n)" browse error |
| CurseForgeRequests.cs | 3 | exempt | query-string and URL formats |
| DataDirMove.cs | 10 | 7a | data-folder move refusals and verify text |
| DataDirMoveJournal.cs | 4 | 7a | interrupted-move breadcrumb sentences |
| EnginePresets.cs | 23 | 7a | engine dropdown labels (UI), dead Hints, persisted window-title suffix |
| EngineScan.cs | 1 | exempt | `Stardew Valley.exe` file name |
| FirstRunHints.cs | 5 | 8 | onboarding hints |
| FolderNames.cs | 1 | exempt | `\\?\UNC\` path prefix false positive |
| GameDefinitionImport.cs | 13 | 7a | Add Game JSON-profile validation errors |
| GameRequestUrl.cs | 10 | exempt | exact option strings of an external GitHub issue form, must stay verbatim English |
| HomePlay.cs | 6 | 7b | launch-readiness clauses |
| LaunchOptions.cs | 13 | 7b | launch-option copy (anti-cheat toggle, Play modded) |
| LaunchScan.cs | 4 | 7b | Play button labels |
| LaunchStatus.cs | 1 | 7b | "Launched {game}" status |
| LaunchTargetPicker.cs | 4 | 7b | Play vanilla labels |
| LaunchVerification.cs | 8 | 7b | "{name} is loaded / did not load" verification lines (uses `LoaderIdentity.Label`, so after PR 6) |
| Library/LibraryList.cs | 1 | exempt | `steam://rungameid/` URL |
| LibraryCheck/LibraryCheckApply.cs | 5 | 8 | undo statuses of the library check |
| LibraryCheck/LibraryChecker.cs | 13 | 8 | findings text (uses `LibraryCopy.Possessive`) |
| LongOperationSlot.cs | 2 | 7b | "{op} is already running" gate |
| LooseMods/LooseModScan.cs | 4 | 8 | loose-root row evidence strings (embeds `LoaderIdentity.Label`) |
| LooseMods/LooseRootListing.cs | 3 | 8 | hold-record warning on a row |
| Manifest/EmbeddedGameManifest.cs | 2 | exempt | programmer-error throws about a broken build resource |
| Manifest/ManifestValidator.cs | 21 | exempt | miner-CLI curator diagnostics, never shown in the app |
| ModEngine2Config.cs | 4 | exempt | regexes and toml text written to a config |
| ModEngine2Listing.cs | 1 | exempt | `mod engine 2` location tag matched |
| ModListing.cs | 12 | 8 | shared-library row notes ("needs it") |
| ModOnlyFolders.cs | 8 | 8 | mod-only folder reasons, tree text |
| ModTreesText.cs | 24 | 8 | tree text |
| ModUninstall.cs | 1 | exempt | dynamic key name `ModUninstall_Left_{...}` false positive |
| MpCompat.cs | 32 | exempt | phrases matched against authors' English readmes |
| Nexus/NexusModPage.cs | 1 | exempt | URL template |
| Nexus/NexusTokenSet.cs | 1 | exempt | redacted `ToString` for logs |
| NexusRefresh.cs | 1 | exempt | the fence counts a quoted phrase inside a trailing `//` comment on line 287; reword the comment |
| PakClassifier.cs | 1 | exempt | regex |
| PendingUpdateGroups.cs | 2 | exempt | grouping key `nexus:{domain}:{id}` |
| Persistence/DamagedFiles.cs | 3 | 7a | damaged-file notices |
| Persistence/RegistryStore.cs | 4 | 7a | games.json refusals |
| RealPath.cs | 2 | exempt | `\\?\` prefix strings |
| ReforgedLaunch.cs | 1 | exempt | regex |
| RegistrationChange.cs | 13 | 7a | registration-edit refusals and warnings |
| RegistrationRepairText.cs | 18 | 7a | registration repair sentences |
| SayWhatYouCanDo.cs | 19 | 8 | empty states and browse offers |
| SteamCdn.cs | 4 | exempt | URL and JSON request body |
| SteamInstall.cs | 1 | exempt | `appmanifest_{id}.acf` file name |
| Stores/MicrosoftStoreArt.cs | 1 | exempt | URL |
| Stores/MicrosoftStoreInstall.cs | 2 | 7b | "Play (Xbox app)" label (UI); the `shell:` string is exempt |
| Stores/SteamNonGames.cs | 2 | exempt | Steam entry names matched, never shown |
| Themes.cs | 6 | 7c | CSS strings (exempt) and the contrast-floor / invalid-theme reasons (UI + agent `apply_theme`) |
| Tools/ToolCatalog.cs | 6 | exempt | tool names and short ids (product nouns, matched) |
| Tools/ToolRegistry.cs | 2 | 7c | tools.json read errors, `e.Message` spliced |
| Transport/PendingRestore.cs | 4 | 7c | backup hold refusals and counts (inline plurals) |
| Transport/PersonalDataScan.cs | 3 | 7c | share warning |
| Transport/ProfileReport.cs | 16 | 7c | archive summary with inline plurals |
| Transport/ProfileRestore.cs | 13 | 7c | restore result sentences |
| Transport/SafeExtractPath.cs | 1 | 7c | traversal refusal |
| Transport/SaveBundle.cs | 7 | 7c | save bundle refusals (moved from PR 5) |

Subtotals, reconciled to the 486 baseline: PR 6 98; PR 7a 90 (AppSettingsFile 2, DataDirMove 10, DataDirMoveJournal 4, EnginePresets 23, GameDefinitionImport 13, DamagedFiles 3, RegistryStore 4, RegistrationChange 13, RegistrationRepairText 18); PR 7b 40 (HomePlay 6, LaunchOptions 13, LaunchScan 4, LaunchStatus 1, LaunchTargetPicker 4, LaunchVerification 8, LongOperationSlot 2, MicrosoftStoreInstall 2); PR 7c 56 (ArchiveReader 2, BulkSnapshot 2, Themes 6, ToolRegistry 2, PendingRestore 4, PersonalDataScan 3, ProfileReport 16, ProfileRestore 13, SafeExtractPath 1, SaveBundle 7); PR 8 97 (BaseGameFiles 3, CurseForgeClient 1, FirstRunHints 5, LibraryCheckApply 5, LibraryChecker 13, LooseModScan 4, LooseRootListing 3, ModListing 12, ModOnlyFolders 8, ModTreesText 24, SayWhatYouCanDo 19); exempt 105 (MpCompat 32, ManifestValidator 21, GameRequestUrl 10, ToolCatalog 6, KnownDirectInjectMod 5, SteamCdn 4, ModEngine2Config 4, CurseForgeRequests 3, EmbeddedGameManifest 2, PendingUpdateGroups 2, RealPath 2, SteamNonGames 2, and twelve one-segment files: EngineScan, FolderNames, LibraryList, ModEngine2Listing, ModUninstall, NexusModPage, NexusTokenSet, NexusRefresh, PakClassifier, ReforgedLaunch, SteamInstall, MicrosoftStoreArt). 98 + 90 + 40 + 56 + 97 + 105 = 486. Files assigned to 7 and 8 also hold a few exempt segments each (EnginePresets line 86, the BulkSnapshot token, Themes CSS, the BaseGameFiles regex, the `shell:` string), so their real conversion counts run a handful lower than the figures above.

## Plan inputs

### 1. Recommended PR 6 scope

Files: all 17 in scope, 98 segments. Of those, 29 are `// not-prose` markers (FrameworkDeps names 3, KnownFramework 2, FrameworkApplicability 2, ProxyLoaderRows 1, LoaderIdentity matchers 3, BethesdaPluginsPath 6, Ue4ssBuiltins titles 10, Ue4ssAutoLocation 1, LuaScan 1) and 69 are real conversions (FrameworkDeps 7, FrameworkRegistry 4, FrameworkUsage 6, LoadOrderSupport 19, LoaderIdentity 8, ProxyLoaderRows 7, PluginOrderRules 2, PluginsTxt 1, PluginsTxtFile 1, PluginsTxtSync 2, Ue4ssBuiltins 11, BepInExPlugins 1). About 55 new keys, because five of the conversions reuse existing ones (`LoadOrder_AlreadyExists`, `LoadOrder_MirrorManaged`, `Adoption_Headline_Loader`) and several segments are one sentence.

One PR is within the 60-90 range, and the exception work is small (three typed exceptions: `PluginsTxtException` kept sealed and made `ICoreText`, two `FrameworkRegistry` types, one `CoreIOException`). If the review budget says split anyway, cut here:
- **6a Frameworks and loaders (67 segments, about 36 conversions):** FrameworkDeps, FrameworkRegistry, FrameworkUsage, KnownFramework, FrameworkApplicability, LoaderIdentity, ProxyLoaderRows, Ue4ssBuiltins, Ue4ssAutoLocation, BepInExPlugins, LuaScan.
- **6b Load order and Plugins.txt (31 segments, 25 conversions):** LoadOrderSupport, PluginOrderRules, PluginsTxt, PluginsTxtFile, PluginsTxtSync, BethesdaPluginsPath. This half carries the real design work (the splices, the `const` to property change, `PluginsTxtException`) and is the one that deserves its own review.

PRs 7 and 8 are far larger than the spec's estimates (~65 and ~50). By the file list: PR 7 is 186 segments and PR 8 is 97, with 105 more segments that are exempt and need only a marker. Plan on 7a/7b/7c as the table splits it, and say so in the spec's order-of-work before PR 7 starts.

### 2. English pins needed before anything moves

Write these as one `Pr6EnglishPinsTests` (whole strings, in the style of `SavesEnglishPinsTests`), run under the invariant culture first, then under `PseudoTable` after conversion:
- LoadOrderSupport, UNPINNED today: `BethesdaReason` and `IndependentReason` text (LNR only compares them to themselves); stuck, plural (105) and the two mirror clauses (106) with `n` = 1 and 2, both collision and mirror; the plugin-game noun forms `2 plugins`, `1 file` (113); `No files carry 626's load-order prefix.` (144); `Load order applied. 626 left this mod as it is: ...` and the `these mods as they are` plural (174).
- PluginsTxt: `UnsafeNameMessage` whole text.
- FrameworkDeps: the six Notes (whole), Describe for a missing-only and both-present-missing ordering is already PINNED (FCT:108, 115).
- FrameworkUsage: whole lines for lines 51, 63, 64 and the exact joined `Lines` (FUT:96 only checks "game").
- FrameworkRegistry: the two messages, as `ThrowsAny<FileNotFoundException>` message equality (today type only).
- LoaderIdentity: the full `Consequence` for each branch (reshade, dlss, asi, unknown product, unidentified). ProxyLoaderRows: the whole Description for both branches.
- Ue4ssBuiltins: all eleven descriptions (BMT/UBT only check non-blank).
- BepInExPlugins: whole message (BPT:97 is Contains).
- An agent-side pin that `list_mods` `displayTitle` for a proxy row and a UE4SS built-in stays English under `McpCulture.Pin()`, and that a `PluginsTxtException` through `ErrorRemedy.DescribeEnglish` stays English under `PseudoTable` (PDE:178 is the model).

### 3. Riskiest conversions

1. **`PluginsTxtException` (sealed, caught by type, agent-visible).** Four catch sites plus `ErrorRemedy`'s two arms plus exact-type asserts at PFT:22/24 and PTT:126/162/175/186. It must stay the same type and implement `ICoreText` (the `HeldCopyCollisionException` pattern), keep its `(string)` constructor (PDE:178, PFT:118 build it with free text, so `EnglishMessage` must fall back to `Message`), and the `Scanner.cs:2372` intake path copies `e.Message` into `SkippedItem.Reason`, which `IntakeTools.cs:225` returns to the agent. `UnsafeNameMessage`, `RunningMessage`, `NoFileMessage` are public statics (and a `const`) that tests call by name, so keep the signatures and turn the const into a property.
2. **`LoadOrderSupport`'s splices.** The spec (PR 2b note) carried lines 85, 136 and 171 to L6 because they splice a clause into a sentence (`"{From} ({WhyLeft})"`, `TrimEnd('.')` on a `Why`, a list joined in code). Moving them off the fence means whole-sentence keys with the same byte output, so the clause and list shapes stay as they are and are noted for L6, as PR 3-5 did. `BethesdaReason`/`IndependentReason` are `const` used as `LoadOrderSupport.BethesdaReason` in tests and at Scanner:1630: properties keep source compatibility but a `case` label or attribute use would not.
3. **Static catalogs freeze the culture.** `FrameworkDeps.Catalog` and `Ue4ssBuiltins.Catalog` build at type init. A converted `Note`/`Description` must resolve on read (`CoreText.Get` in a getter or `Lookup`), or the `PseudoTable` proof cannot see it and a language chosen after first touch is ignored. For `FrameworkDep` that means a record shape change (a `NoteKey`, or `Note` becoming a computed property) while FDM:17 and FCT:187 construct it with a `Note:` literal. Decide this before writing the plan.
4. **Matched names.** `Mod Engine 2`, `Elden Mod Loader`, `UE4SS`, `DLL mod loader`, `REFramework` are compared by value at MVM:1155, `StaleLoaders:95-108`, `ProxyLoaderRows.Known.Single`, `ForStrip`. Never key them; mark them. `LoaderIdentity.Known` has matcher and consequence on the same line, so a marker would hide the sentence from the fence: restructure first.
5. **Exact-type asserts that break.** FRT:137, FDT:78 (`Throws<FileNotFoundException>` -> `ThrowsAny`), BPT:96 (`Throws<IOException>` -> `ThrowsAny`). `CoreInvalidDataException` is an `IOException`, not an `InvalidDataException`; no catch of the old type exists around `FrameworkRegistry`.
6. **Agent-visible text.** `ProxyLoaderRows` DisplayName and `Ue4ssBuiltins` titles reach `list_mods`; Plugins.txt refusals reach `set_mod_enabled` and `intake` through `ErrorRemedy`. The agent pins the invariant culture, so English holds if the keys are in the table, but each needs its pin.

No persisted text in PR 6 (nothing here is written to a manifest, restore point or registry). The only on-disk neighbour is `EnginePresets`' window title (PR 7).

### 4. Behavior bugs noticed (listed, not fixed)

- `Scanner.cs:1630` throws a plain `InvalidOperationException(LoadOrderSupport.BethesdaReason)`: `ErrorRemedy` appends "If it keeps happening, try again after a Refresh", which cannot help (and it is unreachable in practice, because `For` only picks `PluginsTxt` when a sync exists).
- `MVM.UninstallFramework` (MVM:3155) prints `ex.Message` raw, and a corrupt `install.json` makes `FrameworkRegistry.Uninstall` throw a raw BCL `JsonException`, so the person reads .NET's JSON text; only a literal `null` file reaches "Couldn't parse manifest". The message also uses the id, not the display name.
- `Ue4ssAutoLocation.LocationLabel` is written into `ModLocationCtx.Label` and never read; dead copy.
- `EnginePreset.Hint` (11 sentences in `EnginePresets`) is read nowhere; dead copy the fence nevertheless counts.
- `PluginsTxt.UnsafeNameMessage` says "outside plain English letters and numbers", but `IsSafeName` accepts any printable ASCII (0x20-0x7E), spaces and punctuation included. The wording is stricter than the rule.
- `FrameworkDeps.Describe`'s `"part"` fallback is guarded by FCT:150 (an unnamed split component fails a test), so it is unreachable for catalog data.
- `GameStateStripTests:362` hands the strip `"4 mod files carry a load-order prefix from 626."`, a sentence `LoadOrderUndoPlan.Describe` cannot produce (its nouns are plugin(s) and file(s)); harmless fixture drift.
- `NexusRefresh.cs:287` has a quoted phrase in a trailing comment that the fence counts as prose; reword the comment (a baseline-lowering side effect, not a bug).
- The fence counts three segments for one `+`-joined sentence (LoaderIdentity 49-51, ProxyLoaderRows 91-96) and misaligns on a nested quote inside a hole (FrameworkDeps:83, LoadOrderSupport 107/113/135/174, PluginsTxtSync:43). The baseline for those files lowers by the segment count, not the sentence count; use the per-file number from this inventory when updating `core-prose-baseline.txt`.
