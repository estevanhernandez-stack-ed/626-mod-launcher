# L2 PR 8 inventory: mod rows, tree text, browse offers, empty states, hints, library check

Source: scanner replica (the line-for-line Python port of `CoreProseScanner` used for 7b and 7c: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the eleven PR 8 files plus every other file under `src/ModManager.Core/LibraryCheck/` and `src/ModManager.Core/LooseMods/`, at master `9a6fd14e`. **97 counted segments in scope, and every file matches `core-prose-baseline.txt` exactly**: ModTreesText 24, SayWhatYouCanDo 19, LibraryCheck/LibraryChecker 13, ModListing 12, ModOnlyFolders 8, LibraryCheck/LibraryCheckApply 5, FirstRunHints 5, LooseMods/LooseModScan 4, LooseMods/LooseRootListing 3, BaseGameFiles 3, CurseForgeClient 1. No mismatch. The other six files in the two folders (`LibraryCheckLog.cs`, `LibraryCopy.cs`, `LibraryFinding.cs`, `LoaderIdentity.cs`, `LooseIdentify.cs`, `LooseRootIntake.cs`) scan to 0 and are not on the baseline. `LoaderIdentity` already reads the table (converted with the frameworks PR). A second pass for literals the fence cannot see is in *Hand-convert list*.

Out of scope here: the closing sweep. The rest of the baseline is 50 segments in 21 one- and few-segment files (`GameRequestUrl` 10, `Tools/ToolCatalog` 6, `Catalog/KnownDirectInjectMod` 5, `ModEngine2Config` 4, `SteamCdn` 4, `CurseForgeRequests` 3, and 15 files at 1 or 2). It is mostly URLs, regexes, file names, catalog identities and an external form's option strings, and it is not inventoried here.

Class: UI = a person reads it in the App; AGENT = the MCP tool returns it (`+A` = the agent also reads it); LOG = thrown or logged but never read by a person; INTERNAL = matcher, token, identity, format string, regex (gets a `// not-prose` marker); PERSISTED = written to disk; UNREAD = composed for a person, but no surface shows it today.
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing. A test that compares a member to itself is UNPINNED for the English and is marked SELF.

A segment is a regex capture, not a sentence. One sentence over `+`-joined lines is several segments (ModListing 214-216 is one branch, three segments), and a nested quote inside an interpolation hole splits one literal in two (ModTreesText 49 and 60, LibraryChecker 157 and 162). The ternary arms (`"file"` / `"files"`, `"Some files in "` / `"Files in "` count separately because each has two words) and one-word labels are listed in *Hand-convert list*. The source has em-dash characters (shown as `-` here; where a hyphen-minus and an em-dash differ, the table says so).

Abbreviations. MW `src/ModManager.App/MainWindow.xaml.cs`, MWX `MainWindow.xaml`, MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, MRVM `ViewModels/ModRowViewModel.cs`, LVM `ViewModels/LibraryViewModel.cs`, LCS `src/ModManager.App/Services/LibraryCheckService.cs`, LCD `src/ModManager.App/LibraryCheckDialog.xaml.cs`, HB `src/ModManager.App/HintBar.xaml.cs`, ER `src/ModManager.Core/ErrorRemedy.cs`, WT `src/ModManager.Mcp/Tools/WriteTools.cs`, GWT `src/ModManager.Mcp/Tools/GameWriteTools.cs`, IT `src/ModManager.Mcp/Tools/IntakeTools.cs`, MT `src/ModManager.Mcp/Tools/ModTools.cs`. Tests under `tests/ModManager.Tests/`: MTTT ModTreesTextTests, MTRT MultiTreeToggleRowTests, NATT NameAliasToggleTests, LRST LibraryRowStateTests, SWT SayWhatYouCanDoTests, NMLT Stores/NoModLaneTests, DRT DropRouterTests, ITT Mcp/IntakeToolsTests, FRHT FirstRunHintsTests, LCFT LibraryCheck/LibraryCheckFindTests, LCDKT LibraryCheck/LibraryCheckDiskKindsTests, LCAT LibraryCheck/LibraryCheckApplyTests, LCCT LibraryCheck/LibraryCopyTests, REPT Text/RegistrationEnglishPinsTests, RRTT Text/RegistrationReadsTheTableTests, LRTT LooseRootTruthTests, LRLT LooseMods/LooseRootListingTests, BGFT BaseGameFilesTests, BGTT BaseGameFilesToggleTests, PRGT PaksRootGuardTests, BACT BethesdaArchiveCompanionTests, RBPT RegulationBinProvenanceTests, CFCT CurseForgeClientTests, SCAT RestorePoints/SafeClearAllowlistTests, SCR6 RestorePoints/SafeClearRound6Tests.

## How text reaches a person on this surface (read this first)

Five routes. PR 8 is mostly **shown-once display text**: three thrown sentences (BaseGameFiles 2, CurseForgeClient 1) plus one sentence that is thrown from a file outside the fence (`ModListEmptyState.NoModLane`, thrown at `ModToggle.cs:101`).

- **Row text bound straight to the mod list.** `ModTreesText.Line` / `.Tooltip` -> `ModRowViewModel.AlsoInText` / `AlsoInTooltip` (MRVM:283-289) -> the row's "also in" `TextBlock`, its tooltip and its `AutomationProperties.HelpText` (MWX:596-600). `Mod.Description` (library rows from `ModListing`, loose rows from `LooseRootListing`) -> MRVM:131 (the row's description line) and MRVM:150 (the Readme modal's fallback text). Composed on every reload, never stored.
- **Status lines and dialogs.** `ModTreesText.LeftoverStatus` -> MVM:1697 `AnswerStatus`. `ModListEmptyState.MessageFor` -> MVM:1542 -> the `ModListEmptyText` panel (MWX:790). `ModListEmptyState.NoModLane` -> `StatusText` at MVM:1741 (via MW), 2808, 2840, 2860, 3740, 4020, 4649, and the drag caption (MW:2490). `BrowseAffordance` -> MVM:3183-3190 -> the browse button's label, tooltip and `AutomationProperties.Name`/`HelpText` (MWX:204-213), and the remedy dialog (MW:1050-1052, `InAppLabel` as its title). `FrameworkOffer` -> the NEEDS chip's dialog (MW:1006-1016), reached from MRVM:383 and the strip's FRAMEWORK chip (MW:2060). `FirstRunHint.Text` -> `HintBar` (HB:35), from LVM:273 and MVM:523.
- **Library check.** `LibraryFinding.Problem` + `" "` + `Fix` -> `LibraryCheckFindingRow.Label` (LCD:119, the `LibraryCheckFinding.<gameId>.<kind>` `TextBlock`), and `Problem` alone as an apply error (LCS:128). `LibraryCheckUndoOutcome.Message` -> LVM:477 -> `CheckUndoMessage`, **only when the status is not `Ok`**. See *What is persisted*: none of these strings is stored.
- **Thrown, then `ErrorRemedy` or the agent.** `BaseGameFileException` has its own arm in ER (Body: `e.Message` whole; BodyEnglish: `CoreTextLog.English(e)`), so its sentence is shown as is. It is caught **by name** at WT:81 (agent `set_mod_enabled`, `detail = e.Message`) and the same sentence reaches the agent's uninstall refusal through `UninstallRefusal` (ModUninstall.cs:92 -> GWT:197). The `NoModLane` throw (`InvalidOperationException`) reaches ER's default arm from the App and `CoreTextLog.English` in the agent audit. `CurseForgeClient`'s `HttpRequestException` reaches ER's default arm at MVM:3052 ("Refresh metadata"); every other caller swallows it (`catch { }` at MVM:4720, 4724, 4885, 4890; `catch { continue; }` in Scanner's search loop).
- **Never read.** `ModOnlyFolders.WhyModOnly` is only ever tested for null in `src/` (RestorePointEngine.cs:198, RestorePointRemainder.cs:223); `ModOnlyFlagProblem` is tested for null by ManifestValidator.cs:52 and its text is read only by the manifest miner (`tools/ManifestMiner/OverridesValidate.cs:107`, a curator tool that never ships). The library check's **quiet** findings (store mismatch, manifest relink) are applied silently and the home shows App-side sentences for them (LVM:400-405); `LibraryCheckNotice.Sentence` is discarded at once by `RecentQuiet()` (LCS:66, `""`).

Agent reach (`src/ModManager.Mcp` grep for every type in scope). Only `ModListing.Resolve` is called (GWT:188, 223, 242; MT:129; WT:55), and `list_mods` returns `name`, `displayTitle`, `class`, `location`, `files`, flags, `loader`, `author`, `sourceUrl`: **never `Description`**. So the library-row and loose-row sentences are UI-only, but a row **name** is agent identity (the agent matches `modName` against `m.Name`). Beyond that: `NoModLane` as the intake refusal `detail` (IT:78, through `DropRouter.Blocked`) and the dry run's `blocked` (IT:279); the two `BaseGameFiles` refusals (WT:81-85, GWT:197). `McpCulture.Pin` keeps all of them English.

**What is persisted, exactly.**
- `library-check.json` (`LibraryCheckLog`) stores `applied[] { id, gameId, kind, utc, changes[] { field, before, after }, fingerprint }`, `skipped[] { gameId, kind, fingerprint, utc }` and `lastRunUtc`. **No `Problem`, `Fix` or undo sentence is stored.** `kind` is a `LibraryFindingKinds` token (`store-mismatch`, `manifest-relink`, `launch-stale`, `moved`, `missing`), compared by value in `IsSkipped`, `FixFields`, `RecentQuiet` and the Undo refusal. `field` is a camelCase property name. `before` / `after` are the `GameEntry` field's own JSON.
- **Fingerprints hash no prose.** Each is `string.Join("|", kind, <disk facts>)`: package family name, Steam id, launch URL (store mismatch, LibraryChecker:84); old and new manifest id (relink, :108); each proposed launch target as `Label>Kind>Target>Args` and each mod location path (launch stale, :124-126); old and new root (moved, :153); the root (missing, :171). The one human-looking input is `LaunchTarget.Label`, and every label `LaunchScan` writes is already a marked English literal ("persisted in games.json and compared by value (LibraryChecker.SameTargets)": LaunchScan.cs:36, 63, 82, `MicrosoftStoreInstall.LaunchLabel`, `LaunchOptions` :85). Latent risk: `LaunchScan.cs:51` falls back to `opt.TargetLabel ?? opt.Title`. Today the one `Internal` launch option has a `TargetLabel`; a future one without it would put a keyed (localized) title into games.json, into `SameTargets` and into the fingerprint, so a language switch would raise a launch-stale finding for that game.
- `hintsSeen` (app-settings.json) stores `HintIds` values only. The same ids are the automation fact ids (`AutomationProperties.ItemType = "Hint.<id>"`, HB:35) and are compared with a chip id at MVM:526 (`c.Id == HintIds.BanRisk`). One-word kebab tokens: invisible, identity, never keyed.
- `GuidePage` values are file names checked against `docs/guide/` (`GuideLinks.Pages`), INTERNAL.
- `LooseModScan`'s proxy-row **name** (`"<stem> (ASI loader)"`) is persisted: it is the row key, the holding folder name and `__626mod.json`'s `name` (`DirectInject.DisabledMeta.Name`), and the agent's handle for the mod. It stays English (marker). `DirectInjectMod.Evidence` is not persisted (the disabled-row meta has no evidence field; LooseRootListing:106 reuses the first entry name).
- Library-check automation ids are built from `GameId` and `Kind` (LCD:121-127), the library home's from singletons. **No id in scope is built from display text**, so keying changes no id.

So PR 8 needs **no `StoredText`** and no English-on-disk move. The markers cover the persisted row name, the regex, the folder-name set entry and the never-read reasons.

## ModTreesText.cs (24: UI 24)

Display: `Line` and `Tooltip` per row (MWX:596-600, `HelpText` too); `LeftoverStatus` on the status line (MVM:1697). Not persisted, not agent-visible. Every branch is **pinned whole** by MTTT (21 facts) and MTRT, plus NATT:577.

Six `public const string` tooltips (23-30) become `static string ... => CoreText.Get(...)` properties. Grep: no `case`, attribute or default-parameter use anywhere; the only readers are inside the file.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 23 | 626 turns these on and off with the mod. | UI | no | const -> property | PINNED MTTT:37, MTRT:65 | tooltip |
| 24 | 626 turned these off with the mod. Turning it on puts them back. | UI | no | const; two sentences, one key | PINNED MTTT:115, MTRT:206 | tooltip |
| 26 | 626 doesn't move this mod's files in these folders. They stay where they are, on or off. | UI | no | const; the whole tooltip for `RowNotMoved` | PINNED MTTT:95 | tooltip |
| 28 | These files didn't move when the mod was turned off. Turn it on and off again to move them. | UI | no | const | PINNED MTTT:134 | tooltip |
| 29 | 626 can't tell which folders these came from. | UI | no | const; also appended by `WithHeldLeftover` | PINNED MTTT:157, MTRT:173 | tooltip |
| 30 | 626 couldn't check whether this mod's other files are held here. | UI | no | const | PINNED MTTT:168, MTRT:190 | tooltip |
| 43 | `Also turned off in ` + join | UI | no | no period: `EndSentence` (110) adds `"."` when a second sentence follows (ruling 8). List joined with `", "` | PINNED MTTT:114, 143 | line |
| 44 | Some files are held in {heldUnknown.Path}. | UI | no | same sentence as 78: one key | PINNED MTTT:156, MTRT:172 | line |
| 45 | 626 couldn't read {heldUnknown.Path}. | UI | no | whole | PINNED MTTT:167, MTRT:189, NATT:577 | line |
| 49 | Files in {string.Join( | UI | no | segment 1 of 2 (nested `", "` splits it) | PINNED MTTT:133, MTRT:157 | line |
| 49 | , still)} are still on. | UI | no | segment 2 | same | line |
| 60 | Files in {string.Join( | UI | no | segment 1 of 3 | PINNED MTTT:145-146 | tooltip |
| 60 | , still)} didn't move when the mod was turned off. | UI | no | segment 2, trailing space is the sentence join | same | tooltip |
| 61 | Turn it on and off again to move them. | UI | no | segment 3; same words as the tail of 28 but a different sentence: one key for 60-61 whole | same | tooltip |
| 70 | `Also has files in ` + join | UI | no | no period (as 43) | PINNED MTTT:36, MTRT:64 | line |
| 78 | Some files are held in {path}. | UI | no | duplicate of 44 (`WithHeldLeftover`); joined after `EndSentence(Line)` | PINNED MTRT:282, 296 | line |
| 88 | {modName} is on, but some of its files are still held in {leftover.Path}. 626 couldn't tell where they go. | UI | no | two sentences, one key | PINNED MTTT:185 | MVM:1697 |
| 89 | {modName} is on, but 626 couldn't read {leftover.Path} to check for leftover files. | UI | no | whole | PINNED MTTT:194 | MVM:1697 |
| 98 | ` stay where they are: 626 can't tell they belong only to this mod.` | UI | no | **spliced tail**: `Lead()` (107) supplies "Files in X" or "Some files in X". Branch keys (see Keys) | PINNED MTTT:46, 55, 105 | tooltip |
| 102 | ` stay where they are: another tool manages ` | UI | no | spliced tail, plus a **plural on the folder count** (103) | PINNED MTTT:65-66, 86 | tooltip |
| 103 | that folder. | UI | no | singular arm; the count never appears in the text | PINNED MTTT:66 | tooltip |
| 103 | those folders. | UI | no | plural arm | PINNED MTTT:74 | tooltip |
| 107 | Some files in | UI | no | lead branch when a named tree also moves | PINNED MTTT:105 | tooltip |
| 107 | Files in | UI | no | lead branch otherwise | PINNED MTTT:46 | tooltip |

Keys (branches made whole, per the rule): `ModTrees_MovingTip`, `ModTrees_OffTip`, `ModTrees_RowNotMovedTip`, `ModTrees_StillOnTip`, `ModTrees_UnknownHeldTip`, `ModTrees_UnreadableHeldTip`; `ModTrees_AlsoOff` ("Also turned off in {0}"), `ModTrees_AlsoHas` ("Also has files in {0}"), `ModTrees_HeldIn` ("Some files are held in {0}.", used by 44 and 78), `ModTrees_CouldntRead`, `ModTrees_StillOnLine` ("Files in {0} are still on."), `ModTrees_StillOnDetail` ("Files in {0} didn't move when the mod was turned off. Turn it on and off again to move them."); `ModTrees_LeftoverHeld`, `ModTrees_LeftoverUnreadable`; `ModTrees_CantTellAll` / `ModTrees_CantTellSome` ("Files in {0} stay ..." / "Some files in {0} stay ..."); `ModTrees_OwnedAll_one/_other` and `ModTrees_OwnedSome_one/_other` (`CoreText.Plural(key, owned.Count, list)`, the list as `{1}`; neither form contains `{0}`, so **neither can be ledgered**: pin both forms' English, as the rule says). 18 names, 20 resx entries. `Lead()` goes; the `", "` joins and `EndSentence` stay in code (ruling 8).

## ModListing.cs (12: UI 12)

Display: `Mod.Description` on a **library row** (MRVM:131, 150). Not in `list_mods`. Not persisted: `Metadata.MergeMetadata` keeps it only in memory (Metadata.cs:71). `MpCompat.InferAll` scans `Mod.Description` for English phrases (MRVM:202): none of these sentences contains one, and a translation cannot match the English tables, so no MP verdict moves.

`DescribeLibrary` (207-232): one head sentence, then one of four branch tails. The head is a whole sentence, so **head key + tail key joined with `" "` is legitimate** (two sentences, not a fragment).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 210 | A shared library other mods load. 626 did not install this. | UI | no | two sentences, the head of every branch | UNPINNED whole | MRVM:131, 150 |
| 214 | {head} {enabled[0]} is on and needs it - turning it off would stop that mod loading. | UI | no | em-dash; `{0}` a mod name. Segment 1 of 3 | PARTIAL LRST:91 | same |
| 215 | To play without mods for a session, use Play vanilla, which steps everything aside | UI | no | segment 2; names the App's **Play vanilla** (L3 coupling) | UNPINNED | same |
| 216 | together and puts it back afterwards. | UI | no | segment 3 | UNPINNED | same |
| 219 | {head} {enabled.Count} mods that are on need it ({string.Join( | UI | no | **count is always >= 2** here (1 is the branch above). Em-dash after the list. Segment 1 of 3 | UNPINNED | same |
| 220 | turning it off would stop all of them loading. To play without mods for a session, | UI | no | segment 2 | UNPINNED | same |
| 221 | use Play vanilla, which steps everything aside together and puts it back afterwards. | UI | no | segment 3 | UNPINNED | same |
| 224 | {head} Nothing that needs it is on right now - {Names(dependents)} would need it | UI | no | em-dash; `{0}` a `", "` list. Segment 1 of 2 | PARTIAL LRST:104 | same |
| 225 | again when turned back on. Safe to switch off until then. | UI | no | segment 2 | UNPINNED | same |
| 228 | {head} Nothing readable declares that it needs it, which is not the same as nothing | UI | no | segment 1 of 3 | UNPINNED | same |
| 229 | needing it - a mod may load it in a way we can't see from its files. Left switched | UI | no | em-dash; segment 2 | UNPINNED | same |
| 230 | on for that reason. To play without mods for a session, use Play vanilla. | UI | no | segment 3 | UNPINNED | same |

Keys: `ModListing_LibraryHead`; `ModListing_LibraryInUseOne` ("{0} is on and needs it - ..."); `ModListing_LibraryInUse_one/_other` (`{0}` the count, `{1}` the list; ruling 3); `ModListing_LibraryIdle`; `ModListing_LibraryUnknown`. 5 names, 6 resx entries.

## LooseMods/LooseModScan.cs (4: UI 3, INTERNAL 1)

Display: `DirectInjectMod.Evidence` -> `"Detected: " + Evidence` (LooseRootListing:136) -> `Mod.Description`, UI only. `LooseRootIntake:58` runs the same detector for classification and never shows the evidence.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 44 | loose {ext} in game root | UI | no | lowercase phrase finished by "Detected: " (ruling 11); `{0}` an extension | UNPINNED | MRVM:131 |
| 59 | {LoaderIdentity.Label(...)} - a loader in the game root | UI | no | em-dash; `{0}` is already-keyed `LoaderIdentity_Label*` output | PARTIAL LRTT:220-221 ("ReShade", version) | same |
| 60 | proxy loader DLL in game root | UI | no | whole phrase | PINNED LRTT:231 | same |
| 61 | ` (ASI loader)` | INTERNAL | no | **part of the mod's NAME**: row key, holding folder, `__626mod.json` `name`, the agent's `modName`. Comment 54-56 says the name stays derived from the file name. Marker, `// not-prose: part of the row name, persisted as the holding folder and matched by the agent` | PINNED LRTT:211 ("version (ASI loader)") | row name |

Keys: `LooseScan_EvidenceLoose`, `LooseScan_EvidenceIdentified`, `LooseScan_EvidenceProxy`. 3. Marker: 1.

## LooseMods/LooseRootListing.cs (3: UI 3)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 119 | Disabled, but its manifest (__626mod.json) is missing or unreadable - | UI | no | em-dash; file name stays in the key. Segment 1 of 3 | UNPINNED (LRLT:145-160 asserts state only) | MRVM:131, 150 (the unrestorable row) |
| 120 | the launcher won't guess which files to restore. Move them back by hand from | UI | no | segment 2 | UNPINNED | same |
| 121 | , or re-disable a fresh copy. | UI | no | segment 3; `{0}` = the holding folder path, spliced between 120 and 121 | UNPINNED | same |

`IsUnrestorable` reads `Location == UnrestorableLocation` (a token), never this text. Not persisted (the comment at Metadata.cs:68-70 is about surviving the in-memory merge).

Hidden (hand-convert): line 136 `"Detected: " + d.Evidence`, one word, invisible. The same literal is at `DirectInjectListing.cs:85` (baseline 0), where `Evidence` comes from the direct-inject catalog. Convert both to one shared `ModRow_Detected` ("Detected: {0}") so the two lanes cannot drift. Fixtures in DirectInjectMetadataMergeTests:19, 57 and LooseIdentifyTests:145 are inputs, not pins.

Keys: `LooseRoot_Unrestorable` ("Disabled, but its manifest (__626mod.json) is missing or unreadable - the launcher won't guess which files to restore. Move them back by hand from {0}, or re-disable a fresh copy."), `ModRow_Detected`. 2.

## BaseGameFiles.cs (3: UI-thrown +A 2, INTERNAL 1)

`TurnOffRefusal` / `RemoveRefusal` (388, 391) are the message of the sealed `BaseGameFileException : InvalidOperationException` (470-483), thrown at ModToggle.cs:110, ModUninstall.cs:206, Scanner.cs:799, 863, 882, and the text of `UninstallRefusal(GameFile, ...)` at ModUninstall.cs:92 **with no key** (its `EnglishMessage` falls back to `Message`).

Catch sites by name: ER Body (`BaseGameFileException => e.Message`) and BodyEnglish (`CoreTextLog.English(e)`, which today returns `e.Message` because the type is not `ICoreText`); WT:81 (agent `set_mod_enabled`, `detail = e.Message`). Agent uninstall: GWT:197 passes `why.Message, why.EnglishMessage`. Type asserts: PRGT:40, 85, 115 `Throws<BaseGameFileException>` (exact, stays exact: a sealed type caught by its own name keeps its type); BGTT, BACT, RBPT already use `ThrowsAny<InvalidOperationException>`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 46 | `^SFBGS[^.\\/]*\.esm$` | INTERNAL | no | a regex (the fence reads `SFBGS`, `esm`). Marker | n/a | none |
| 388 | {file} is part of the game, so 626 won't turn it off. | UI+A (thrown) | BaseGameFileException | whole; `{0}` a file name | PINNED BGFT:118, 228 (through ER); BGTT:149, 256, 333 (agent detail), 413; BACT:329; PRGT:41, 116; RBPT:113 | ER (MVM toggle paths), WT:85, agent audit |
| 391 | {file} is part of the game, so 626 won't remove it. | UI+A (thrown) | BaseGameFileException | whole | PINNED BGFT:119, 210, 270 (agent detail); BGTT:178, 180, 415, 417 | ER, `UninstallRefusal` (App uninstall dialog), GWT:197 |

**App copy beside it.** MRVM:31 has its own sentence, without the period, as the locked switch's `AutomationProperties.Name`: `"{DisplayName} is part of the game, so 626 won't turn it off"`. `scripts/smoke-run.ps1:1569` matches **that** App string by name. Core keying does not touch it; L3 should key MRVM:31 as a name, not reuse this sentence.

Keys: `BaseGameFiles_TurnOffRefused`, `BaseGameFiles_RemoveRefused`. 2. Marker: 1. Shape of the change (ruling 10): `BaseGameFileException` becomes `ICoreText` in place through `CoreTextParts`, and ModUninstall.cs:92 passes the key and `[file]` to `UninstallRefusal`.

## SayWhatYouCanDo.cs (19: UI 16, UI+A 2, UI-thrown, see below)

Three surfaces in one file: the in-app browse door (`ModBrowseRules`), the empty mod list (`ModListEmptyState`), the NEEDS chip's offer (`FrameworkOfferRules`). Three `public const string` (`InAppLabel`, `BrowserLabel`, `NoModLane`) become properties. Grep: no `case`, attribute or default-parameter use.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 52 | Find mods (in-app) | UI | no | const; button label, its `AutomationProperties.Name` (bound; the button's id is the static `BrowseNexusButton`), and the remedy dialog title | SELF SWT:75, 92; PARTIAL SWT:76 ("in-app") | MWX:204-213, MW:1050 |
| 56 | Find mods in browser | UI (dead) | no | const; **no App reader**: MWX:219, 223 hardcode the same words (bug list) | SELF SWT:75; PARTIAL SWT:77 ("browser") | none in the App |
| 67 | Sign in to Nexus to browse this game's mods without leaving the launcher. | UI | no | whole | PARTIAL SWT:32 ("Sign in") | tooltip, HelpText, remedy dialog |
| 72 | In-app browsing needs the Nexus plugin. Install it from Settings. | UI | no | names the App's **Settings** (L3) | PARTIAL SWT:43 ("Settings") | same |
| 76 | Browse this game's Nexus mods in the launcher - sorted, filterable, and marked with what you already have. | UI | no | em-dash | UNPINNED | tooltip, HelpText |
| 103 | The launcher doesn't turn mods on or off for this game yet. It tracks the game and warns about its anti-cheat. | UI+A, thrown | InvalidOperationException (at ModToggle.cs:101) | const `NoModLane`, segment 1 of 2. Three sentences, one key | PINNED SWT:198-201; SELF NMLT:45, DRT:42, ITT:391 | empty panel, `StatusText` (8 sites), drag caption, ER, agent intake refusal + dry run + audit |
| 104 | Mod tools for this game replace EA's anti-cheat launcher, which the launcher won't do. | UI+A, thrown | same | segment 2 | PINNED SWT:198-201 | same |
| 108 | No game registered yet. Add one with + Game. | UI | no | names the App's **+ Game** button (L3) | PARTIAL SWT:106 | MVM:1542 |
| 118 | No mods here yet. Drop a mod archive on this window, or use + Add mods. | UI | no | names **+ Add mods** (L3) | PARTIAL SWT:114-115 | MVM:1542 |
| 123 | No {m} mods match \"{query}\". Clear the search, or switch the loadout back to All. | UI | no | escaped quotes stay in the key; `{0}` is `"MP"`/`"SP"` (ruling 13); names the **All** segment (L3) | PARTIAL SWT:141-143 | MVM:1542; smoke-run.ps1:390 matches the query only |
| 126 | No mods match \"{query}\". | UI | no | whole | PARTIAL SWT:122 | same |
| 129 | None of your {totalRows} mods are marked {m}. Switch the loadout back to All to see them. | UI | no | **count with a fixed plural**: `totalRows` can be 1 ("None of your 1 mods are marked MP.", bug list). Ruling 3 | PARTIAL SWT:131-133 ("MP", "27", "All") | same |
| 133 | Nothing to show here. | UI | no | whole; "not reachable through the UI today" (comment 131-132) | PINNED SWT:156 | same |
| 180 | this framework | UI (fragment) | no | **noun phrase spliced** into Title (190) and both consequences (186-187) when the name is blank. Ruling 2 | PARTIAL SWT:272-273 | NEEDS dialog |
| 186 | This mod may need {name}. If it does, it will not load until {name} is installed. | UI | no | `{0}` twice; soft branch | PARTIAL SWT:243-244 | MW:1011 |
| 187 | Mods that need {name} will not load until it is installed. | UI | no | hard branch | PARTIAL SWT:230-231 | MW:1011 |
| 190 | ` is not installed` (after `name +`) | UI | no | spliced tail; a dialog **title** (no period) | PINNED SWT:281 ("UE4SS is not installed") | MW:1010 |
| 196 | I already have the file | UI | no | button label | PINNED SWT:219 | MW:1012 |
| 197 | Get it | UI | no | button label | PINNED SWT:220 | MW:1016 |

**`NoModLane` is a thrown sentence from outside the fence.** ModToggle.cs:101 `throw new InvalidOperationException(ModListEmptyState.NoModLane)` must become `throw new CoreInvalidOperationException("ModList_NoModLane", [])` in the same PR, or the error log and the agent audit get the localized text. NMLT:43 `ThrowsAsync<InvalidOperationException>` (exact) moves to `ThrowsAnyAsync<InvalidOperationException>`. Callers: the App through `ErrorRemedy` default arm, the agent through `WriteTools` (`catch (Exception)` -> `CoreTextLog.English`).

**App freeze hazard.** MW:2490 `private static readonly string NoModLaneDragCaption = ModListEmptyState.NoModLane.Split('.')[0] + ".";` reads the table once, at first touch of `MainWindow`'s type, and splits on an English full stop. Ruling 9.

Keys: `ModBrowse_InAppLabel`, `ModBrowse_BrowserLabel`, `ModBrowse_SignIn`, `ModBrowse_NeedsPlugin`, `ModBrowse_Available`; `ModList_NoModLane`, `ModList_NoGame`, `ModList_NoMods`, `ModList_NoMatchInMode`, `ModList_NoMatch`, `ModList_NoneMarked_one/_other` (ruling 3), `ModList_NothingToShow`; `FrameworkOffer_Title`, `FrameworkOffer_MayNeed`, `FrameworkOffer_Needs`, `FrameworkOffer_InstallLabel`, `FrameworkOffer_GetLabel`, plus the nameless branch per ruling 2 (`FrameworkOffer_TitleNameless`, `FrameworkOffer_MayNeedNameless`, `FrameworkOffer_NeedsNameless`). 20 names, 21 resx entries.

## LibraryCheck/LibraryChecker.cs (13: UI 7, UNREAD 4, UI fragment 2)

Display: `Problem` + `" "` + `Fix` on the review dialog's row label (LCD:119), only for **offered** findings (launch stale, moved, missing). `Problem` alone as LCS:128's error (a finding with no proposal). Quiet findings (store mismatch, manifest relink) are applied silently; their text is UNREAD (see the routes above). Not persisted; fingerprints hold no prose (see *What is persisted*).

`LibraryCopy.Possessive` (LibraryCopy.cs:7-8) builds an English possessive in code: `"ELDEN RING's"`, `"Monster Hunter Wilds'"`. The spec names it: "replaced by whole-sentence keys rather than ported". Ruling 1.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 81 | {game.GameName} is a Game Pass copy, but 626 has it down as a Steam game. | UNREAD | no | quiet tier | PINNED LCFT:54 | none (LVM:401 shows an App sentence) |
| 82 | Launch it through the Xbox app and drop the Steam id. | UNREAD | no | quiet fix | UNPINNED | none |
| 105 | {game.GameName} points at a game definition ({game.ManifestId}) that no longer exists. | UNREAD | no | quiet tier; `{1}` an id | UNPINNED | none (LVM:402) |
| 106 | Link it to {target.Name}, the definition that claims its store id. | UNREAD | no | quiet fix | UNPINNED | none |
| 121 | 626 found a different way to launch {game.GameName} than the one it has saved. | UI | no | whole | PINNED LCDKT:47 | LCD:119 |
| 122 | Use what's on disk now, the same as Re-scan. | UI | no | names the App's **Re-scan** (L3) | PINNED LCDKT:48 | LCD:119 |
| 152 | {Possessive(game.GameName)} folder is gone from {game.GameRoot}, but it is installed at {hit.InstallDir}. | UI | no | **English possessive** in code (ruling 1) | PINNED (inside the blocked line) REPT:527; unblocked form UNPINNED | LCD:119 |
| 157 | {problem} 626 can't point it there yet: {string.Join( | UI | no | segment 1 of 2: the problem sentence, then a second sentence that ends in a **list of blocker sentences** (from `RegistrationChange`, already keyed) joined with `" "` | PINNED REPT:527; RRTT:184 pins the **current, unkeyed** head | LCD:119 (fix is null) |
| 157 | , plan.Blockers)} | UI | no | segment 2 (after the nested `" "`) | same | same |
| 160 | Point it at {hit.InstallDir}. | UI | no | whole | PARTIAL LCDKT:92 (path) | LCD:119 |
| 162 | ` Its launcher data ({move.FileCount} {(move.FileCount == 1 ? ` | UI | no | optional second sentence; **plural** on `FileCount`, arms `"file"`/`"files"` invisible; no `N0`. Segment 1 of 2 | PARTIAL LCDKT:123-124 ("1 file", "moves with it") | same |
| 162 | )}) moves with it. | UI | no | segment 2 | same | same |
| 169 | 626 can't find {Possessive(game.GameName)} folder at {game.GameRoot}. | UI | no | possessive (ruling 1) | PINNED LCDKT:171 ("Hades II's"), LCCT:25 ("Monster Hunter Wilds'") | LCD:119, LCS:128 |

**A table test documents this PR's job.** RRTT:165-189 asserts, under `PseudoTable`, that LibraryChecker's own head stays **unbracketed** ("LibraryChecker's own head and join stay English until PR 8"). Converting 152/157 makes that test fail by design: the plan updates its expectation to the bracketed head (a `PseudoTable` expectation, not an English pin). REPT:527 stays green unchanged.

Keys: `LibraryCheck_StoreMismatch`, `LibraryCheck_StoreMismatchFix`, `LibraryCheck_Relink`, `LibraryCheck_RelinkFix`, `LibraryCheck_LaunchStale`, `LibraryCheck_LaunchStaleFix`, `LibraryCheck_Moved` + `LibraryCheck_MovedS` (name ends in s), `LibraryCheck_MovedBlocked` ("626 can't point it there yet: {0}"), `LibraryCheck_MovedFix` ("Point it at {0}."), `LibraryCheck_MovedData_one/_other` ("Its launcher data ({0} file) moves with it." / "... files ..."), `LibraryCheck_Missing` + `LibraryCheck_MissingS`. 13 names, 14 resx entries.

## LibraryCheck/LibraryCheckApply.cs (5: UI 2, UI-unreachable 1, UNREAD 2)

`LibraryCheckUndoOutcome.Message` -> LVM:477 -> `CheckUndoMessage` (the `LibraryCheckUndoMessage` `TextBlock`), joined with `" "` across refusals, **only when `Status != Ok`**. The home's Undo reaches only quiet fixes (`RecentQuiet` filters to store mismatch and relink), so the moved refusal cannot arrive through the App. Status is compared by enum, never by message. Not persisted.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 148 | 626 has no record of that fix, so there is nothing to undo. | UI | no | NotFound | UNPINNED (LCAT:144 status only) | LVM:477 |
| 150 | That fix moved the game's data on disk, so it can't be undone here. Game setup can point the game back. | UNREAD (unreachable) | no | names the App's **Game setup** (L3) | PARTIAL LCAT:159 ("Game setup") | none through the App |
| 156 | That game isn't in the library any more, so there is nothing to undo. | UI | no | NotFound | UNPINNED | LVM:477 |
| 162 | Someone changed {entry.GameName} after 626 fixed it, so 626 left it alone. | UI | no | Refused | PINNED LCAT:131 | LVM:477 |
| 169 | Put {entry.GameName} back the way it was. | UNREAD | no | Ok outcome, never shown | UNPINNED | none |

Hidden: `BackupPrefix` "games.json.bak-library-check-" and the `yyyyMMdd'T'HHmmss'Z'` format (invisible tokens, INTERNAL); the two `ArgumentException` throws (90, 92) are skipped by the fence and stay English (programmer errors).

Keys: `LibraryCheck_UndoNoRecord`, `LibraryCheck_UndoMovedRefused`, `LibraryCheck_UndoGameGone`, `LibraryCheck_UndoChangedSince`, `LibraryCheck_UndoDone`. 5 (ruling 4).

## FirstRunHints.cs (5: UI 5)

Display: `HintBar` (HB:35 sets `ItemType = "Hint.<id>"` from `Id`, the text from `Text`). Every sentence is **PINNED whole** (FRHT:18, 51, 60, 69, 76). Ids, guide pages and URLs are identity and stay as they are. Not agent-visible. `hintsSeen` stores ids only.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 44 | 626 found these games on your PC. Press Start managing on one to manage its mods. | UI | no | names the App's **Start managing** (L3) | PINNED FRHT:18 | `LibraryHint` |
| 56 | Modding this game for online play can get your account banned. 626 asks before turning mods on here. | UI | no | branch 1 of 2 (`BanRiskAsksFirst`), head repeated | PINNED FRHT:69 | `MainHint` |
| 57 | Modding this game for online play can get your account banned. Play offline, or use Play vanilla before you go online. | UI | no | branch 2; names **Play vanilla** (L3) | PINNED FRHT:76 | `MainHint` |
| 61 | {ctx.LoaderName} is the mod loader. Turning it off turns every mod for this game off at once. | UI | no | `{0}` the loader row's `DisplayName` | PINNED FRHT:51 | `MainHint` |
| 64 | Turned on. Turning it off sets it aside; nothing is deleted. | UI | no | whole | PINNED FRHT:60 | `MainHint` |

Keys: `Hint_LibraryFoundGames`, `Hint_BanRiskAsks`, `Hint_BanRiskOffline`, `Hint_Loader`, `Hint_FirstEnable`. 5. The `Hint_` prefix names the surface; the `HintIds` values stay the ids.

## ModOnlyFolders.cs (8: INTERNAL 8)

None of these reaches a person or the agent.
- `WhyModOnly` (55, 56, 64) is only ever compared with null in `src/` (RestorePointEngine.cs:198, RestorePointRemainder.cs:223). Tests read the text: SCAT:192 and SCR6:405 (`Equal("marked mod-only by the game's definition")`).
- `ModOnlyFlagProblem` (111, 115, 118, 120) is compared with null by ManifestValidator.cs:52. Its text is spliced into a sentence only by the miner's curator report (`tools/ManifestMiner/OverridesValidate.cs:107`), a tool that is never shipped. Tests: SCR6:346 (`NotNull`).
- Line 97 `"Data Files"` is a member of `BaseContentNames`, a folder name matched case-insensitively.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 55 | the launcher's UE4SS mods folder | INTERNAL | no | a reason nobody reads | UNPINNED | none |
| 56 | the {c.Game.Engine} mod folder | INTERNAL | no | same | UNPINNED | none |
| 64 | marked mod-only by the game's definition | INTERNAL | no | same | PINNED SCAT:192, SCR6:405 | none |
| 97 | Data Files | INTERNAL | no | folder name in a set | n/a | none |
| 111 | it names no modPath | INTERNAL | no | read by the miner only | UNPINNED | miner report |
| 115 | its modPath is the game root | INTERNAL | no | same | UNPINNED | same |
| 118 | its modPath '{modPath}' is a folder where games keep their own content | INTERNAL | no | same | UNPINNED | same |
| 120 | its modPath '{modPath}' is a Content/Paks folder, where the base paks live | INTERNAL | no | same | UNPINNED | same |

Markers: 8 segments on 8 lines (ruling 5). Keys: 0.

## CurseForgeClient.cs (1: UI-thrown 1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 52 | CurseForge request failed ({(int)res.StatusCode}) | UI (thrown) | HttpRequestException | no period (ER's `Sentence()` adds one); `{0}` an int | PARTIAL CFCT:79 (`Contains("403")`); `ThrowsAsync<HttpRequestException>` exact at CFCT:78 | ER default arm at MVM:3052 ("Refresh metadata"); swallowed elsewhere |

No keyed stand-in exists for `HttpRequestException`, and `ErrorRemedy` has no arm for it. No `catch (HttpRequestException)` sits on this path (the one at `PluginFeedSource.cs:230` is the plugin feed's own client). Not agent-visible. Ruling 6.

Keys: `CurseForge_RequestFailed`. 1 (or a marker).

## Hand-convert list (invisible to the fence)

| file:line | literal | why the fence misses it | action |
|---|---|---|---|
| ModTreesText.cs:43, 49, 60, 70, 108 | `", "` | no letters | list joins, stay in code (L6) |
| ModTreesText.cs:52, 80, 113 | `" "` | no letters | sentence joins, stay |
| ModTreesText.cs:110 | `"."` in `EndSentence` | punctuation | English full stop added in code: L6 carry (ruling 8) |
| ModListing.cs:219, 235 | `", "` | no letters | list joins, stay |
| ModListing.cs:97 | `"library"` | one token | `Mod.Class`, a chip key: INTERNAL |
| LooseRootListing.cs:136; DirectInjectListing.cs:85 | `"Detected: "` | one word | `ModRow_Detected` ("Detected: {0}"), both sites in the same PR |
| LooseRootListing.cs:116 | `"unrestorable"` | one token | `Mod.Class`: INTERNAL |
| LooseModScan.cs:29, 62 | `"plugin"`, `"shaders"`, `"loader"` | tokens | `Kind` / `Class` keys, persisted in meta: INTERNAL |
| SayWhatYouCanDo.cs:139-140 | `"MP"`, `"SP"` | one word | the segment labels the sentence names; passed as data. Must match the App's segment captions (L3 decides both together; ruling 13) |
| LibraryChecker.cs:162 | `"file"` / `"files"` | ternary arms | into `LibraryCheck_MovedData_one/_other` |
| LibraryChecker.cs:157 | `" "` joining `plan.Blockers` | no letters | joins whole blocker sentences, stays |
| LibraryChecker.cs:84, 108, 124-126, 153, 171 | `"|"`, `";"`, `">"` | no letters | fingerprint separators: INTERNAL |
| LibraryChecker.cs:59, 143 | `"steam"` | one token | store kind: INTERNAL |
| LibraryCopy.cs:8 | `"'"`, `"'s"` | no word | English possessive: removed by ruling 1 |
| LibraryCheckApply.cs:16, 33 | `BackupPrefix`, `"yyyyMMdd'T'HHmmss'Z'"` | tokens | backup file name: INTERNAL |
| FirstRunHints.cs:11-14, 44-64, 73-81 | hint ids, `"*.md"` pages, guide URLs | tokens | identity (`hintsSeen`, `ItemType`, guide links): INTERNAL |
| BaseGameFiles.cs:20-55 | `"Skyrim.esm"`, ... | one token each | base plugin names: INTERNAL |
| ModOnlyFolders.cs:30-37, 97-100 | regex shapes, `"Data"`, `"bin"`, ... | tokens | INTERNAL |
| CurseForgeClient.cs:44, 48 | `"Content-Type"`, `"application/json"` | tokens | HTTP: INTERNAL |

No multi-line verbatim string sits in any file in scope (`@"..."` appears only as regex shapes in ModOnlyFolders and BaseGameFiles).

App literals in the same flows, outside the Core fence (L3): MRVM:31-36 (switch names, including the base-file name `smoke-run.ps1:1569` matches), MRVM:150 ("No readme available."), MWX:219, 223 ("Find mods in browser", duplicating `BrowserLabel`), MW:1013 ("Not now"), MW:1052 ("Open settings"), MW:2490 (the drag caption), LCS:128-160 (apply errors, including `"{stored.GameName}'s folder is back where it was"` without `Possessive`), LVM:384-405 (notice, quiet sentences, "Your library matches the disk."), LCD:129-133 (row automation names, "Remove {GameName} from 626? ..."), MVM:1285 ("Detected N mods ...").

## Plan inputs

### 1. Recommended scope and the split

Files: the eleven in the spec, **97 segments**, matching the baseline. 10 become markers, 87 convert.

PR 7c (56) was the review grain. Recommend two PRs along display families, each a whole surface with its own `ReadsTheTable` test.

**8a. Mod rows (46 segments: 44 convert, 2 markers). Goes first.**
- Files: `ModTreesText` 24, `ModListing` 12, `LooseMods/LooseModScan` 4, `LooseMods/LooseRootListing` 3, `BaseGameFiles` 3, plus the `"Detected: "` hand-convert in `DirectInjectListing.cs:85`.
- One display family: everything a mod row says (the "also in" line and tooltip, the description line, the readme fallback) and the refusal a row's switch and uninstall give.
- About 30 key names, 33 resx entries. Thrown: 2 (`BaseGameFileException`, sealed, `ICoreText` in place). Markers: `" (ASI loader)"`, the Starfield regex.
- Why first: it is the best-pinned half. `ModTreesText` (24) and `BaseGameFiles` (2) are pinned whole already, so most of 8a needs only `PseudoTable` proofs. Its one structural change (a sealed exception made `ICoreText` in place) follows the `OlderBuildOriginalException` reference exactly. It needs two small rulings (3, 8). It also clears the shared row-description path before 8b's library home, which is unrelated code.

**8b. Browse offers, empty states, hints, library check (51 segments: 43 convert, 8 markers). Goes second.**
- Files: `SayWhatYouCanDo` 19, `LibraryCheck/LibraryChecker` 13, `ModOnlyFolders` 8 (all markers), `LibraryCheck/LibraryCheckApply` 5, `FirstRunHints` 5, `CurseForgeClient` 1.
- The surfaces around the list rather than in it: the browse door, the empty panel, the NEEDS dialog, the hint bar, the library home's check.
- About 44 key names, 46 resx entries. Thrown: `NoModLane` (`CoreInvalidOperationException` at ModToggle.cs:101, outside the fence) and the CurseForge failure (ruling 6).
- Why second: it carries most of the open rulings (1 possessive, 2 nameless framework, 4 unread text, 6 the HTTP stand-in, 9 the App's static caption). It needs the most new English pins (library check, browse details, empty states). It must also update the RRTT:184 expectation that says "until PR 8".

The seam holds because no key crosses it. `ModRow_Detected` and the `LoaderIdentity` reuse stay in 8a; the library check, hints and empty states share nothing with the row text. Both PRs lower their files' lines in `core-prose-baseline.txt` in the same commit.

### 2. English pins needed before anything moves

One `Pr8aEnglishPinsTests` / `Pr8bEnglishPinsTests` per PR (whole strings, invariant culture), then a `ModRowsReadTheTableTests` and a `LibraryHomeReadsTheTableTests` under `PseudoTable`, branch by branch.

8a:
- **ModTreesText**: already PINNED whole for every branch (MTTT, MTRT). Add only the `PseudoTable` run, including `WithHeldLeftover`'s joined line (`EndSentence` + `" "`) and both owned-folder plural forms.
- **ModListing.DescribeLibrary**, all four branches whole: in use by 1, in use by 2 (pins the list and the em-dash), idle with 1 and with 2 dependents, unknown. Today only two tails are PARTIAL. `DescribeLibrary` is private: pin through `ModListing.Resolve` on a fixture (LRST's fixtures already build all three states).
- **LooseModScan** evidence: the loose-extension phrase and the identified-loader phrase whole (the proxy phrase is PINNED); then `"Detected: " + evidence` whole on a loose row and on a direct-inject row.
- **LooseRootListing**: the unrestorable description whole, with the path.
- **BaseGameFiles**: PINNED already. Add, under `PseudoTable` with `de-DE`: `ErrorRemedy.DescribeEnglish` and `CoreTextLog.English` return English for both refusals; `UninstallRefusal.EnglishMessage` (ModUninstall.cs:92) returns English; the agent's `set_mod_enabled` and `uninstall_mod` details stay English (the `SharedSurfacesStayEnglishForTheAgentTests` model).
- **Markers stay English**: `" (ASI loader)"` in the row name under `PseudoTable` (LRTT:211's assertion, run under the table).

8b:
- **ModBrowseRules**: all three details whole (two are PARTIAL, one UNPINNED), both labels whole.
- **ModListEmptyState**: every branch whole, including `totalRows == 1` with a mode ("None of your 1 mods are marked MP. ..."), which pins the bug byte for byte. `NoModLane` is PINNED.
- **NoModLane thrown**: `ModToggle.SetEnabledAsync` on a no-lane game, the message whole and `CoreTextLog.English` under `PseudoTable`; the intake agent refusal's `detail` English under `PseudoTable` + `de-DE` (ITT:391 compares to the property, SELF).
- **FrameworkOfferRules**: soft and hard consequences whole, title whole, and the nameless offer whole (title, soft, hard).
- **LibraryChecker**: every `Problem` and `Fix` whole: store mismatch fix, relink both, launch stale (PINNED), moved unblocked with a name ending in s and one without, with `FileCount` 1 and 2 and with no data move, missing with both name shapes (PINNED). Then the RRTT:184 expectation update.
- **LibraryCheckApply.Undo**: all five messages whole (148, 156 and 169 are reachable by direct call; 150 too).
- **FirstRunHints**: PINNED whole. Add only the `PseudoTable` run, and assert `Id` and `GuidePage` do not change under the table.
- **CurseForgeClient**: the message whole for one status, then through `ErrorRemedy.Describe` once.
- **ModOnlyFolders markers**: `WhyModOnly` and `ModOnlyFlagProblem` return the same English under `PseudoTable` (SCAT:192 and SCR6:405 run under the table).
- Every converted literal gets its `conversion-ledger.txt` line. Two plural families cannot be ledgered because their singular has no `{0}`: `ModTrees_OwnedAll` and `ModTrees_OwnedSome` (pin both forms' English instead).

### 3. Riskiest conversions

1. **`BaseGameFileException` (8a).** Sealed, caught by name at three places (ER Body, ER BodyEnglish, WT:81), shared with the agent through two tools, and asserted whole in 7 test files (about 20 asserts). It must become `ICoreText` in place, or `CoreTextLog.English` keeps returning the localized `Message` to the error log and the agent audit. ModUninstall.cs:92 must pass the key and `[file]` to `UninstallRefusal`, or its `EnglishMessage` falls back to the localized text for the agent's uninstall audit. PRGT's exact `Throws<BaseGameFileException>` stays exact.
2. **`NoModLane` (8b).** One const with four readers of different kinds: a throw in a file outside the fence (ModToggle.cs:101), the agent's intake refusal and dry run, eight App status lines, and an App `static readonly` field that freezes the language and splits on `'.'`. Missing the ModToggle edit leaves a localized message in the error log and the agent audit.
3. **The possessive (8b).** `LibraryCopy.Possessive` decides grammar in code, and the spec says to replace it with whole-sentence keys. Byte-identical English needs two keys per sentence (ruling 1). LCCT's `Possessive` theory then pins a helper that no sentence uses.
4. **RRTT:184 must change (8b).** It pins LibraryChecker's head as unkeyed under `PseudoTable`. It is a documented placeholder, not an English pin, but a reviewer will see a pinned test edited.
5. **Const to property, nine times.** `ModTreesText` (6), `ModBrowseRules` (2), `ModListEmptyState` (1). Grep finds no `case`, attribute or default-parameter use, so the change compiles. The App's `static readonly` caption (MW:2490) is the one place a property read becomes a frozen value.
6. **Text with no reader.** Four LibraryChecker quiet sentences and two Undo messages (150, 169) are composed and never shown. Converting them is cheap, but their pins must call Core directly, and nothing in the App proves them.
7. **Spliced fragments.** `ModTreesText.Lead` (made whole by branch keys), `"Detected: " + evidence` (evidence phrases are lowercase noun phrases), `ModListing`'s head + tail (two real sentences), the blocker list after "626 can't point it there yet:". The last two are L6 carries, as in 7c.
8. **Fingerprints.** They hash no prose today. The one human-looking input, `LaunchTarget.Label`, is a marked English literal everywhere it is written. `LaunchScan.cs:51`'s `?? opt.Title` fallback is the latent hole: an `Internal` option with no `TargetLabel` would make the fingerprint and `SameTargets` depend on the UI language. Recommend a guard test in 8b that every `Internal` launch option has a `TargetLabel`.

### 4. Behavior bugs noticed (listed, not fixed)

- **"None of your 1 mods are marked MP."** SayWhatYouCanDo:129 has no singular, and `totalRows` can be 1.
- **"this framework is not installed".** A nameless framework's dialog title starts lowercase (SayWhatYouCanDo:180, 190).
- **`ModBrowseRules.BrowserLabel` has no App reader.** MWX:219 and 223 hardcode "Find mods in browser", so a translation of the Core label would never reach the button.
- **The no-lane drag caption** splits the sentence on `'.'` and is frozen in a `static readonly` field (MW:2490).
- **The library check's quiet sentences are never shown.** Store-mismatch and relink `Problem`/`Fix` are composed, then dropped: `LibraryCheckNotice.Sentence` is replaced with `""` by `RecentQuiet()`, and the home shows App sentences instead (LVM:400-405).
- **Two Undo messages have no reader.** "Put X back the way it was." (Ok is never shown) and the moved refusal (the home's Undo reaches only quiet fixes).
- **The App's possessive ignores `LibraryCopy`.** LCS:146 writes `"{stored.GameName}'s folder is back where it was"`, so "Monster Hunter Wilds's".
- **`ModOnlyFolders.WhyModOnly` returns a sentence nobody reads.** Every caller in `src/` tests it for null; a `bool` would say the same.
- **Two copies of the base-file refusal.** MRVM:31 has its own wording without the period, and the smoke script matches that copy.

### 5. Rulings the plan must make

1. **`LibraryCopy.Possessive`.** Recommend whole-sentence keys per branch, as the spec says: `LibraryCheck_Moved` / `LibraryCheck_MovedS` and `LibraryCheck_Missing` / `LibraryCheck_MissingS`, chosen by an `EndsInS(name)` predicate that replaces `Possessive`. English stays byte-identical; a translator gets whole sentences and may write both keys the same. LCCT's helper theory moves to the predicate. Alternative: pass `Possessive(name)` as `{0}`, which keeps English grammar in code and contradicts the spec.
2. **The nameless framework.** Recommend three branch keys (`FrameworkOffer_TitleNameless`, `_MayNeedNameless`, `_NeedsNameless`), per the rule against splicing a noun phrase. English stays byte-identical, lowercase "this framework" included (bug filed). Alternative: one `FrameworkOffer_ThisFramework` noun-phrase key passed as `{0}`, an L6 carry.
3. **Counts with a fixed plural.** `ModList_NoneMarked` ("None of your {0} mods ...", `totalRows` can be 1) and `ModListing_LibraryInUse` (count is always 2 or more). Recommend plural families whose English `_one` and `_other` are **both today's exact text** (for NoneMarked, "None of your 1 mods are marked MP. ..." stays as it is). English is byte-identical, L6 gets the plural slot, and the "1 mods" fix later is a one-line table edit with an explicit yes. Alternative: plain `Format` keys (7c's choice for "1 save files"), which leaves no slot for languages with more forms.
4. **Text with no reader** (LibraryChecker 81, 82, 105, 106; LibraryCheckApply 150, 169). Recommend keying them: they are written for a person, they sit on public records (`LibraryFinding.Problem`, `LibraryCheckUndoOutcome.Message`), and a future surface that shows them should not reopen L2 (7c ruling 4's precedent). Alternative: markers saying "never shown".
5. **`ModOnlyFolders` reasons.** Recommend markers on all 8: no person or agent reads them, and the only reader of `ModOnlyFlagProblem`'s text is the miner, a curator tool kept in English. Changing `WhyModOnly` to a `bool` is outside L2.
6. **CurseForge failure.** Recommend a small keyed stand-in, `CoreHttpRequestException : HttpRequestException, ICoreText` in `src/ModManager.Core/Text/`, so the type stays catchable and the error log stays English. The `Thrown` pattern in CoreTextKeyTests already matches `new Core\w*Exception("Key"`. CFCT:78 moves to `ThrowsAnyAsync<HttpRequestException>`. Alternative: a marker ("a status-code diagnostic"), accepting an English sentence in a localized status line when a CurseForge refresh fails.
7. **`" (ASI loader)"`.** Recommend a marker: the suffix is part of the row name, which is the holding folder, the meta record's `name` and the agent's handle.
8. **`EndSentence` and the `", "` joins in ModTreesText.** Recommend keeping both in code, recorded as L6 carries (a full stop and a list separator per language). Alternative: a "with period" key for each line that can be followed by another sentence, which doubles the line keys for one character.
9. **`NoModLane`.** Recommend: the const becomes a property; ModToggle.cs:101 throws `CoreInvalidOperationException("ModList_NoModLane", [])`; MW:2490 becomes an expression-bodied property (a one-line App edit, no behavior change), so it reads the table on each use. The `Split('.')` stays an L3 carry (a short key of its own is the L3 fix).
10. **`BaseGameFileException`.** Recommend `ICoreText` in place with a private `CoreTextParts` (the `OlderBuildOriginalException` reference), keeping the `(file, remove)` constructor and the `File` property. `TurnOffRefusal` / `RemoveRefusal` call `CoreText.Format` with the two keys, which `CoreTextKeyTests` counts as used. No `Thrown` pattern change is needed.
11. **`"Detected: "`.** Recommend one shared key, `ModRow_Detected`, converted at both sites in 8a (LooseRootListing:136 and DirectInjectListing:85), so the two lanes cannot drift.
12. **App surface names inside Core sentences.** "Play vanilla" (ModListing, FirstRunHints), "+ Game", "+ Add mods", "All" (empty states), "Settings" (browse), "Re-scan" (launch stale), "Game setup" (undo), "Start managing" (hints). Keep the English word in each key and add them to the L3 coupling list beside 7b's "Play" and 7c's "Profiles".
13. **`"MP"` / `"SP"`.** Recommend passing them as data and leaving the literals, since they must match the App's segment captions. L3 keys both sides together.
