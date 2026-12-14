# L2 PR 7a inventory: registration and setup

Source: scanner replica (a line-for-line Python port of `CoreProseScanner`: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the nine 7a files plus `GameRegistration.cs`, `RegistrationRefresh.cs` and `Persistence/FileLock.cs`. 90 counted segments in scope, and every file matches `core-prose-baseline.txt` exactly (RegistrationChange 13, RegistrationRepairText 18, EnginePresets 23, GameDefinitionImport 13, DataDirMove 10, DataDirMoveJournal 4, Persistence/RegistryStore 4, Persistence/DamagedFiles 3, AppSettingsFile 2). The three zero-baseline neighbours scan to 0 (`GameRegistration`, `RegistrationRefresh`, `FileLock`). A second pass for literals the fence cannot see is in *Hand-convert list*.
Class: UI = a person reads it in the App; AGENT = the MCP tool returns it (`+A` = the agent also reads it); LOG = thrown or logged but never read by a person; INTERNAL = matcher, token, identity, format string, fence false positive (gets a `// not-prose` marker); PERSISTED = written to disk; CATALOG = data in a catalog record (names, descriptions).
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing. A test that compares a function to itself is UNPINNED for the English and is marked SELF.

A segment is a regex capture, not a sentence. One sentence spread over `+`-joined lines is several segments (RegistrationChange 109-111 is one blocker, three segments), and a nested quote inside an interpolation hole splits one literal in two (GameDefinitionImport 62). The baseline lowers by segments, not sentences. The source has em-dash characters (shown as `-` here).

Abbreviations. MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, RRS `src/ModManager.App/Services/RegistrationRepairService.cs`, GSD `src/ModManager.App/GameSetupDialog.xaml.cs`, AGD `src/ModManager.App/AddGameDialog.xaml.cs`, MW `src/ModManager.App/MainWindow.xaml.cs`, LC `src/ModManager.Core/LibraryCheck/LibraryChecker.cs`, GWT `src/ModManager.Mcp/Tools/GameWriteTools.cs`, AST `src/ModManager.Mcp/Tools/AppStateTools.cs`. Tests under `tests/ModManager.Tests/`: RCT RegistrationChangeTests, RRT RegistrationRepairTextTests, GDIT GameDefinitionImportTests, DDMT DataDirMoveTests, DDJT DataDirMoveJournalTests, RLT RegistryLockTests, DFT Persistence/DamagedFilesTests, ASFT AppSettingsFileTests, EPT EnginePresetsTests, LCDK LibraryCheck/LibraryCheckDiskKindsTests.

## How text reaches a person on this surface (read this first)

Four different routes, and only one of them goes through `ErrorRemedy`.

- **Plain strings in records, no exception.** `RegistrationChangePlan.Blockers` / `Notes` (GSD:297-305 renders them; RRS:54 joins Blockers into the save refusal), `DataDirMovePlan.Refusal` (becomes a Blocker at `RegistrationChange.cs:192`), `DataDirMoveResult.Error`, `GameDefinitionImportResult.Errors`, and every `RegistrationRepairText` / `DataDirMoveJournal` message. Nothing is thrown, so no typed-exception work. The text travels as `string` and is composed at the moment it is returned, so the keyed form is a plain `CoreText.Format` at the same site.
- **`DataDirMove.Execute` swallows exceptions into `Error`.** `catch (Exception e) { Error = e.Message }` (DataDirMove.cs:182-185) shows the raw message to the person through RRS:83 (`result.Error ?? "The launcher data could not be moved."`), never through `ErrorRemedy`. The Core-authored `IOException("The copy did not match the original: ...")` (line 140) lands there, so it is the one thrown Core sentence on the surface. A keyed `CoreIOException` there is still an `IOException`, so the sharing-violation filter at line 173 (`HResult == HrSharingViolation`) is unaffected. Every other exception (a denied path, a long path) reaches the person as raw BCL text.
- **`ErrorRemedy`, type-switched, for the `IOException`s.** `RegistryStore` (Busy, unreadable games.json), `AppSettingsFile` (Busy) and `DamagedFiles.EnsureWritable` throw plain `IOException`s with no Win32 HResult and no "being used by another process" fragment, so they fall to the default arm: `Sentence(e.Message) + ErrorRemedy_TryAgainSuffix` (`ErrorRemedy.cs:~60`). Keyed as `CoreIOException` they take the same arm (the `Win32(io)` and `Mentions` guards read HResult and message, not type). In `BodyEnglish` the inner text is `CoreTextLog.English(e)`, so a record written to disk stays English.
- **App literals sit beside these in the same flow but are outside the Core fence.** RRS:83 `"The launcher data could not be moved."`, RRS:121 `"Couldn't save your settings, so nothing was changed"` (the `ErrorRemedy.Describe` action), MW:321 `"Couldn't check for an interrupted folder change"`, MW:330-334 dialog title and `OK`, MVM:5212 `"Moving launcher data: {n} of {m} files."`. They belong to the App surface, not 7a.

Agent reach (`src/ModManager.Mcp` grep for RegistrationChange, RegistrationRepairText, DataDirMove, DataDirMoveJournal, GameDefinitionImport: no hits). The agent reaches 7a through four doors only:
- `register_game` -> `GameRegistration.Add` (GWT:131) -> `EnginePresets.BuildGameEntry`: the default `WindowTitle` is persisted by the agent's add. Engine **keys** (not labels) appear in the agent-only refusal at GWT:58-60.
- `RegistryStore.Update` errors surface through `ErrorRemedy.Describe(e)` at GWT:134, 235 and `IntakeTools.cs:143` (redetect). `McpCulture.Pin()` makes that English.
- `DamagedFiles.EnsureWritable` surfaces through any agent write that saves a per-game state file (`set_mod_enabled`, `apply_loadout`, intake), again via `ErrorRemedy.Describe`.
- `AppSettingsFile.WriteKey`'s Busy surfaces through `apply_theme` (AST:101-105, `ErrorRemedy.Describe` -> `detail`, also written to the agent audit).

`RegistrationChange.Plan` is also called by the library check (LC:151). `plan.Blockers` is spliced into a finding: `$"{problem} 626 can't point it there yet: {string.Join(" ", plan.Blockers)}"` (LC:157, a PR 8 file). The DataDirMove "already launcher data" refusal is matched by LCDK:143 through that splice. So PR 7a's Blocker English must survive byte-for-byte and PR 8 inherits the splice.

## RegistrationChange.cs (13: UI 13)

Display: `Blockers` -> GSD:304 `BlockerText` (live preview) and RRS:54 (the save refuses, MVM:5214-5223 `AnswerStatus`), and LC:157. `Notes` -> GSD:297-300 `NotesText`. Pure, planned fresh on every preview (no static state). Not persisted, not agent-visible (the Plan is not reachable from Mcp).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 109-111 | A game's id cannot change once it is registered - it is how the launcher finds this game's disabled mods, profiles, and installed tools. Rename the game instead; the id stays as it is. | UI | no | one sentence, three segments, em-dash; no holes. One key | UNPINNED (RCT:87 `NotEmpty(Blockers)`) | GSD:304, RRS:54 |
| 134-135 | A game folder is required - the launcher keeps this game's disabled mods and installed tools next to it. | UI | no | two segments, one sentence, em-dash. One key | UNPINNED (RCT:133 `NotEmpty`) | GSD:304, RRS:54 |
| 137 | There is no folder at {proposed.GameRoot}. | UI | no | whole; path is data | UNPINNED (RCT:223, 240 `NotEmpty`) | GSD:304 |
| 150-151 | A mod folder can't be blank. Type the folder your mods go in, relative to the game folder - or "." if they sit in the game folder itself. | UI | no | two segments; `"."` is data embedded in the sentence (escaped quotes), keep it inside the key. One key | PARTIAL RCT:642 (`Contains("can't be blank")`) | GSD:304 |
| 172-174 | Changing the engine from '{stored.Engine}' to '{proposed.Engine}' changes which defaults this game is compared against, so it can change whether future definition updates reach it. | UI | no | three segments, one sentence; `stored.Engine` is nullable so an unset engine prints `''` (bug list). Engine keys are data | UNPINNED (RCT:148, 446 `NotEmpty`) | GSD:300 |
| 185-186 | Changing the game folder does not re-check how this game launches. Use Re-detect afterwards if the Launch button stops working. | UI | no | two segments. Names two App controls by their English label: `Re-detect` (MW menu item text is "Re-detect launchers & frameworks", MainWindow.xaml:104) and `Launch`. Translating the sentence while the App's menu stays English, or the reverse, leaves the instruction pointing at a word that is not on screen. Keep as whole sentence, note for L3 | PARTIAL RCT:332 (`Contains("Re-detect")`), :347 negative | GSD:300 |

Keys: 6. No plural, no ternary, no `e.Message`. `IsPresetDefaultPath`, `SameGrouping` and the rest are logic.

## RegistrationRepairText.cs (18: UI 18)

Display: RRS:111 (`Clobbered`), RRS:151 (`SaveFailedAfterMove`), RRS:164-165 (`SavedOldFolderRemains` / `Saved`) -> `RepairSaveOutcome.Message` -> MVM:5223 `AnswerStatus`. Not persisted, not agent-visible. The class doc calls these "the highest-stakes strings" in the feature: each says which copy was verified and never calls a leftover a spare. Pure statics, no table, so no static freeze, except `public const string Saved` (line 20), which is one word and invisible to the fence (hand-convert, see below).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 29-31 | Saved. The old launcher data folder at {movedFrom} could not be removed and may be partly deleted; this game now reads its data from {movedTo}, which was verified complete, so check the old folder before you remove it. | UI | no | three segments, whole sentence pair; two paths as args | PARTIAL RRT:44-46 (`StartsWith("Saved.")`, two `Contains`) | RRS:164 |
| 48-51 | Your settings could not be saved, so nothing about this game changed, and its launcher data is still at {movedFrom} where this game expects to find it. The copy at {movedTo} is the one that was verified complete, so compare the two before you remove either. | UI | no | four segments, ternary arm 1 (`sourceSurvived`): one whole key | PARTIAL RRT:32-36 (four `Contains`, one `DoesNotContain`) | RRS:151 |
| 52-53 | Your settings could not be saved, and the launcher data could not be moved back. It is at {movedTo}; this game still expects it at {movedFrom}. | UI | no | two segments, ternary arm 2: one whole key | PARTIAL RRT:19-21 | RRS:151 |
| 73-75 | Your settings were saved and then changed back by something else running at the same time. This game now reads as being at {Describe(writtenGameRoot)} with its launcher data at {Describe(writtenDataDir)}; you asked for {Describe(proposedGameRoot)} and {Describe(proposedDataDir)}. | UI | no | the shared head of `Clobbered`, three segments. The `" and "` joiner on line 76 is one word and uncounted. Each `{Describe(...)}` can be the fragment `not set` (line 86), spliced mid-sentence | PARTIAL RRT:72-73, 94-95 (`at not set`, `and not set`, `DoesNotContain("at  ")`) | RRS:111 |
| 78 | Nothing was moved. Open the setup again and re-apply the change. | UI | no | branch 1 (`movedTo is null`) | PARTIAL RRT:74, :86 negative | RRS:111 |
| 79-80 | This game's launcher data has already been moved to {movedTo}, so open the setup again and re-apply the change before using this game. | UI | no | branch 2, two segments | PARTIAL RRT:84-85, 105 | RRS:111 |
| 82-83 | The old folder at {movedFrom} could not be removed and may be partly deleted; the copy at {movedTo} is the one that was verified complete. | UI | no | branch 3, a tail appended to branch 2 (`sourceSurvived && movedFrom is not null`), leading space. Note `sourceSurvived` with a null `movedFrom` silently drops it | PARTIAL RRT:106-107, :115 negative | RRS:111 |
| 86 | not set | UI | no | a fragment: placeholder for a missing path, spliced into the `Clobbered` head. Passing `CoreText.Get("RegistrationRepair_NotSet")` as the arg keeps the head whole. Translators lose word order around it (L6 note) | PARTIAL RRT:72 | RRS:111 |

`Clobbered` has three whole-sentence branches, and the rule says one key per branch with the head repeated: `Clobbered_NothingMoved`, `Clobbered_Moved`, `Clobbered_MovedSourceRemains` (head + branch 1 / head + branch 2 / head + branch 2 + branch 3). The `DoesNotContain(spare, safe to delete, safe to remove, backup copy)` test (RRT:56-64) is a negative English match over four outputs: keep it, and run it under the invariant culture only. Keys: 8 (Saved, SavedOldFolderRemains, SaveFailedAfterMove x2, Clobbered x3, NotSet).

## EnginePresets.cs (23: 11 Label, 11 Hint, 1 title suffix)

### The static table

`Presets { get; } = new Dictionary<string, EnginePreset> { ... }` (line 12) is a static initializer holding 22 sentences-or-names (Label and Hint). A `CoreText.Get(...)` there freezes the culture at first touch (the PR 6 `FrameworkDeps.Catalog` risk), and the `PseudoTable` proof could not see it. The `EnginePreset` record (GameEntry.cs:226) is positional `(Label, FileExtensions, GroupingRule, ModPath, Hint)`; it is constructed only in this file (grep of src and tests: no other `new EnginePreset`), and read via `Presets.TryGetValue` / `.Presets.Select` in App, Core and Mcp for `ModPath`, `FileExtensions`, `GroupingRule`, `Label`. So changing its shape (a `LabelKey` plus a computed `Label`, or dropping `Hint`) touches one construction site.

### Label (11 segments)

Read at AGD:83 (`new EngineOption(kv.Key, kv.Value.Label)` -> the Add Game engine dropdown, bound by `DisplayMemberPath`), AGD:110 (`$"{g.Name}  ·  {label}"` on every Steam import row) and GSD:148-149 (the setup dialog's engine dropdown). Never read by the agent (GWT:58-60 prints keys). **No Label is matched by value anywhere**: selection and lookup are by `Key` (AGD:281, 337, 464, 484, 494; GSD:150 `o.Key`), and a grep of src, tests, scripts and docs for each label string finds only EnginePresets itself and old plan docs. **UNPINNED**: EPT:69 asserts only `IsNullOrEmpty(Label)` is false. No Label is persisted (games.json stores the key).

| line | Label | class | prose vs noun |
|---|---|---|---|
| 14 | Unreal Engine 4/5 (.pak) | CATALOG | product noun plus a file extension; `.pak` is a format name |
| 16 | Bethesda (Creation Engine) | CATALOG | two product nouns |
| 18 | Minecraft (Forge/Fabric) | CATALOG | product nouns |
| 20 | BepInEx (Unity) | CATALOG | product nouns |
| 22 | SMAPI (Stardew Valley) | CATALOG | product nouns |
| 24 | Source / Source 2 | CATALOG | product nouns; the fence counts it only because "Source" is twice |
| 26 | MelonLoader (Unity) | CATALOG | product nouns |
| 28 | FromSoftware (Mod Engine 2) | CATALOG | product nouns (`Mod Engine 2` is also matched by name elsewhere, PR 6) |
| 30 | Decima (loose-root) | CATALOG | "loose-root" is this app's own term for a mod layout: prose |
| 32 | Custom (set manually) | CATALOG | "Custom" and "(set manually)" are prose: the only real sentence-like label |
| 34 | Frostbite (EA) | CATALOG | product nouns |

Prose parts: two labels (30, 32) carry words a translator would change. The other nine are product nouns, which the spec leaves English.

### Hint (11 segments), dead

`EnginePreset.Hint` is read nowhere: grep of `src` (App, Mcp, Core) and `tests` for `.Hint` on a preset, `preset.Hint`, `p.Hint`, `Value.Hint` returns no hit, and `Scanner.cs:61` (the one non-App consumer of `EnginePreset`) reads only `FileExtensions` / `GroupingRule` / `ModPath`. The App's `EngineHint` control (AddGameDialog.xaml:144) is the "detected from the folder" message, unrelated. Lines 15, 17, 19, 21, 23, 25, 27, 29, 31, 33, 35: eleven English sentences nobody sees (e.g. "Mods are pak/ucas/utoc under <Project>/Content/Paks/~mods. Edit the path if your project folder differs ...", "Elden Ring / Dark Souls / Sekiro / Armored Core. Each mod is a folder under 'mod', loaded by Mod Engine 2."). UNPINNED. The file header says "Mirrors engine-presets.js", the Electron predecessor that showed them.

### Title suffix (1 segment): PERSISTED

| line | literal | class | throw | shape issues | pin | path |
|---|---|---|---|---|---|---|
| 86 | `" Mod Launcher"` in `WindowTitle = input.WindowTitle ?? (name + " Mod Launcher")` | PERSISTED (games.json `windowTitle`) + AGENT (`register_game`) | no | A product name concatenated to the game name and written to games.json. It is **not read back or compared**: `GameEntry.WindowTitle` (GameEntry.cs:51) has no reader in src (grep `WindowTitle`: AGD:245/555 set it from a draft, `GameDefinitionImport` carries it, EnginePresets:86 writes it, nothing reads it). So it is write-only data today. Never persist a localized default: keep English | UNPINNED (the only `WindowTitle` asserts are GDIT:150 and GameEntryCloneTests:24 with explicit values) | not displayed |

Also in `BuildGameEntry`, invisible to the fence and persisted: `name = ... ? "Game" : input.Name` (line 64) becomes `GameEntry.GameName`, and `Slugify`'s `"game"` fallback (line 47) becomes the entry **id**, half the data-dir key (`Scanner.DataDirForGame`). Neither may ever read the table. See *Hand-convert list*.

## GameDefinitionImport.cs (13: UI 13)

UI only (the agent never calls it): AGD:146-149 (`ShowProfileStatus(string.Join("  ", result.Errors), "ThemeDanger")`) for the pasted single profile, and AGD:205-224 (`SKIPPED  {name}` row + `Join("  ", r.Errors)`) for the batch. The user pastes JSON an LLM wrote (the prompt is `GameDefinitionPrompt.cs`, exempt, English by design), and the messages quote **JSON field names and engine keys**, which are data and must stay verbatim because the user pastes them back into the model's JSON. Errors are `string`s in a result record: no exception, no type. Not persisted, not agent-visible.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 40 | Expected a JSON array of profiles. | UI | no | whole | PARTIAL GDIT:107 (`Contains("array")`, case-insensitive) | AGD:205 |
| 46 | `"Not valid JSON: " + e.Message` | UI | no | **BCL `JsonException.Message` spliced** (line numbers, byte positions, "Expected depth to be zero ..."). It is not a keyed exception, so `CoreTextArg.MessageOf` does not apply; pass `e.Message` as a plain arg (it is a message from System.Text.Json, English on a non-localized runtime). Key `GameDefinition_NotValidJson` = "Not valid JSON: {0}" | UNPINNED (GDIT:114-116 `NotEmpty`) | AGD:205 |
| 55 | same `"Not valid JSON: " + e.Message` in `Load` | UI | no | duplicate of 46, one key | UNPINNED (GDIT:29-30 `NotEmpty`) | AGD:146 |
| 56 | Empty profile. | UI | no | whole | UNPINNED | AGD:146 |
| 59 | Missing required field: name. | UI | no | one key with 60, 63, 66: `Missing required field: {0}.`, arg = the JSON field name (data) | PARTIAL GDIT:62 (`Contains("name")`) | AGD:146 |
| 60 | Missing required field: engine. | UI | no | same key | PARTIAL GDIT:37 | AGD:146 |
| 62 (2 segs) | Unknown engine '{d.Engine}'. Allowed: {string.Join(", ", EnginePresets.Presets.Keys)}. | UI | no | counted twice (the nested `", "` splits the literal; the second segment is the tail `, EnginePresets.Presets.Keys)}.`). The list is joined in code with `", "` (L6 note, as `Frameworks` lists were); keys are engine ids, data. One key, args (value, list) | PARTIAL GDIT:37 | AGD:146 |
| 63 | Missing required field: saveRoot. | UI | no | same key | PARTIAL GDIT:44, 63 | AGD:146 |
| 65 | Unknown saveRoot '{d.SaveRoot}'. Allowed: {string.Join(", ", SaveRoots)}. | UI | no | one segment (the tail literal is not prose). Same shape as 62, separate key because the field name is in the sentence; or fold both into `Unknown {0} '{1}'. Allowed: {2}.` with the field name as data | PARTIAL GDIT:44 | AGD:146 |
| 66 | Missing required field: saveSubPath. | UI | no | same key | UNPINNED | AGD:146 |
| 70 | The {label} path must be relative (no absolute path, drive root, or '..'): {path} | UI | no | `label` is a JSON field name (`modPath`, `saveSubPath`, `requiredLauncher`, data); no trailing period (the sentence ends on the pasted value). Whole | PARTIAL GDIT:55 (`Contains("path")`) | AGD:146 |
| 73 | steamAppId must be digits only: {d.SteamAppId} | UI | no | starts with a field name, which is data: write the key as `{0} must be digits only: {1}` with arg `steamAppId`, or keep the name in the key. Whole | PARTIAL GDIT:69-70 (`Contains("steamAppId")`) | AGD:146 |

All GDIT asserts are case-insensitive `Contains` on one field word, so they would pass for almost any message that carries the field name. Whole-string pins first. Keys: 8 (ExpectedArray, NotValidJson, Empty, MissingField, UnknownEngine, UnknownSaveRoot, PathMustBeRelative, SteamAppIdDigits). Declared tokens `SaveRoots` (`DocumentsMyGames`, ...) and the `modPath`/`saveSubPath`/`requiredLauncher` labels are data, one word each, not counted.

## DataDirMove.cs (10: UI 10)

Display: `Plan.Refusal` -> `RegistrationChange.cs:192` Blocker -> GSD:304 / RRS:54 / LC:157. `Execute` -> `DataDirMoveResult.Error` -> RRS:83 -> `RepairSaveOutcome.Message` -> MVM:5223 `AnswerStatus`. Pure; no static table. Not persisted (the journal record holds ids, paths, the proposed entry and a timestamp, no sentence). Not agent-visible.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 67-68 | There is already launcher data in that location. Move or remove it first - merging two data folders would leave no way to tell the two games' files apart. | UI | no (`Refusal`) | two segments, one sentence, em-dash, possessive "games'" is inside the key | PARTIAL LCDK:143 (`Contains("There is already launcher data in that location")`, reaches it through LC:157), DDMT:42, 216 `NotNull` | GSD:304, LC:157 |
| 140 | `"The copy did not match the original: " + mismatch` | UI | `IOException` (caught at 182, `Error = e.Message`) | the only thrown Core sentence here. A head plus a spliced `mismatch` clause from `Verify` (below). Not caught by type anywhere except the generic catch | UNPINNED (DDMT:283, 453 `NotNull(Error)` reach other failures) | RRS:83 |
| 178-179 | One of these files is in use, so nothing was moved. Close the game and any tool that has its folder open, then try again. | UI | no (`Error`) | two segments, whole | PARTIAL DDMT:383-385 (`Contains("in use")`, `Contains("Close the game")`, `DoesNotContain("locked.txt")`, `EndsWith(".")`) | RRS:83 |
| 245 | `rel + " is missing."` | UI | feeds 140 | fragment: a path glued to a verb | UNPINNED | RRS:83 via 140 |
| 246 | `rel + " is a different size."` | UI | feeds 140 | fragment, same | UNPINNED | same |
| 248 | `"the copy has extra files."` | UI | feeds 140 | fragment with a **lowercase** start (it follows `: `, the other two start with a path). A clause splice | UNPINNED | same |
| 314-315 | Moving {Mb(payloadBytes)} to {space.VolumeRoot} needs {Mb(space.RequiredBytes)} free, and there is {Mb(space.AvailableBytes)}. Free up some space and try again. | UI | no (`Refusal`) | two segments. `Mb()` = `"{n:N0} MB"` (line 318): culture-dependent separators and a unit literal that is one word (uncounted). Pass the formatted string as the arg | PARTIAL DDMT:99-102 (four `Contains`), :114 `NotNull` | GSD:304, RRS:54 |

That is 7 rows for 10 segments: 67-68 is two, 178-179 is two, 314-315 is two. Real structure: 1 + 1 (140 with three clause arms) + 1 + 1 = 4 sentences plus 3 clause fragments. **Recommend** replacing the splice by three whole-sentence keys (`...Missing` "The copy did not match the original: {0} is missing.", `...DifferentSize`, `...ExtraFiles` "The copy did not match the original: the copy has extra files.") with `Verify` returning a kind plus the relative path, and throwing `CoreIOException(key, [rel])`. Byte output is unchanged. Keys: 6.

## DataDirMoveJournal.cs (4: UI 4)

Display: `NeedsYouMessage` (126-128) and `FinishedMessage` (132) -> RRS:195, 202 -> `RecoverInterruptedMoves` returns the joined note -> MW:319-333, a ContentDialog titled "An interrupted folder change" (App literal). Pure statics.

**Persistence check, answered: nothing a person reads is written into the journal.** `DataDirMoveRecord(GameId, From, To, Proposed, StartedUtc)` is the record (`pending-moves/<id>.json`, camelCase via `AtomicJson`). `Proposed` is a whole `GameEntry` (so it carries `windowTitle`, which is English because of EnginePresets:86), but no composed sentence is stored. The two messages are composed at read time from the record plus the game's name, so they follow the UI language of the launcher that **reads** the record, not the one that wrote it. Nothing on disk is matched against them. `Pending` skips an unreadable record, `Assess` is pure on paths. Not agent-visible.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 126-128 | A change to {gameName}'s folders was interrupted, and its launcher data is in both {r.From} and {r.To}. The game still uses {r.From}. Nothing was moved or deleted; if {r.To} is the copy you want, open the game's setup and point it there. | UI | no | three segments, one message; **possessive built in code** (`{gameName}'s`: spec L6 note, same family as `LibraryCopy.Possessive` in PR 8). Whole sentence, no plural | PARTIAL DDJT:133-138 (`Contains(From)`, `Contains(To)`, `Contains("Nothing was moved or deleted")`, `Contains($"still uses {From}")`) | RRS:202 -> MW:329 |
| 132 | Finished an interrupted change to {gameName}: its launcher data is in {r.To}. | UI | no | whole | PARTIAL DDJT:132 (`Contains(To)`) | RRS:195 -> MW:329 |

Keys: 2.

## Persistence/RegistryStore.cs (4: UI/AGENT+A 3, LOG 1)

All reach a person through `ErrorRemedy` on an `IOException` (default arm, sentence + try-again suffix). App: `LauncherService.UpdateRegistry` (LauncherService.cs:32, 35) callers catch and `Describe`. Agent: GWT:131-134, 235 (`register_game`), `IntakeTools.cs:143`, and the library check's apply. `FileLock.Acquire` takes `Func<Exception?, IOException> busy` (this file's `Busy`), so the factory is where the key goes.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 100 | `throw new JsonException("games.json is empty.")` | LOG | `JsonException`, caught on the next line and replaced by the IOException below; the inner message is never read (`ErrorRemedy` uses `e.Message`, not the inner) | INTERNAL: a control-flow exception. `// not-prose: inner of a wrapped refusal, never shown` | UNPINNED | not shown |
| 104-105 | Couldn't read the game list (games.json), so nothing was changed. If you edited it by hand, check it is valid JSON. | UI +A | `IOException(msg, inner)` | two segments, whole; file name is a product literal inside the sentence | PARTIAL RLT:102 (`Contains("nothing was changed")`, lowercase) , RLT:100 `Throws<IOException>` exact | GSD/MVM via `Describe`; GWT:134 |
| 113 | Another launcher window is saving its game list. Nothing was changed; try again. | UI +A | `IOException(msg, inner)` via `Busy` | whole. Ends with "try again." and `ErrorRemedy` appends its own try-again suffix (bug list). `WithLock` also throws `Busy(null)` on the in-process gate | PARTIAL RLT:61 (`Contains("Nothing was changed")`, capital N), RLT:59, 126 `Throws<IOException>` exact | `ErrorRemedy.Describe` (GWT:134, 235) |

Typed form: `CoreIOException(key, args, inner)`; it **is** an `IOException`, but RLT:59, 100, 126 use `Assert.Throws<IOException>`, which is exact-type and fails on a subclass: move to `ThrowsAny`. Note the lowercase/uppercase `nothing/Nothing was changed` split between the two sentences is real (a clause after "so" versus a sentence start), so they are two keys.

## Persistence/DamagedFiles.cs (3: UI 3, one also LOG, one also AGENT)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 63 | 626 couldn't read {Path.GetFileName(path)}, so it won't save over it until it can. | UI +A (and LOG via the notice's twin) | `IOException` from `EnsureWritable` | same sentence as 80 (the held-file notice): **one key serves both**. Throw side reaches the agent through any write that saves a per-game state file, via `ErrorRemedy.Describe`. Callers: Scanner.cs:1544, 1555, `InstalledPluginsStore.cs:29`, `LibraryCheckLog.cs:68`, `DirectInjectConfigOverrides.cs:40` | UNPINNED (DFT:126 `Throws<IOException>` exact, :159 `ThrowsAsync<IOException>` exact) | status via Describe; GWT:134 |
| 79 | 626 found a damaged {name} and set it aside as {aside}. It starts fresh; the old copy is kept. | UI | no (`Sentence`) | whole, two clauses; names are data | PINNED DFT:179-180 (whole) | MVM:951 `AnswerStatus` |
| 80 | 626 couldn't read {name}, so it won't save over it until it can. | UI | no (`Sentence`) | same text as 63 | PINNED DFT:183 (whole) | MVM:951 |

`Sentence(n)` is also written to the **error log**: MVM:950 `AppDiagnostics.Log("damaged-file", $"{Sentence(n)} ({n.AsidePath ?? n.Path})")`. After conversion that line writes a localized sentence to disk, against the rule. Fix at the call site with an English overload (`SentenceEnglish`, via `CoreText.FormatInvariant`) or by logging `CoreTextLog`-style English. The static `Held`, `Reported` and `Pending` sets hold paths, not sentences (no freeze). `Throws<IOException>` exact at DFT:126, 159 moves to `ThrowsAny`.

## AppSettingsFile.cs (2: UI/AGENT 1, INTERNAL 1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 136 | Another launcher window is saving its settings. Nothing was changed; try again. | AGENT +A (and UI only through restore) | `IOException(msg, inner)` via `Busy` | whole. **Source-linked file** (see below). The App swallows it (`AppSettingsService.cs:105, 199`: `catch { return; }`), so a person sees it only if a restore point restore propagates it (`RestorePointOrchestrator.cs:858` `UnderFileLock`); the agent sees it through `apply_theme` (AST:101-105, `Describe` and the audit entry `detail`) | UNPINNED (ASFT:231 `Throws<IOException>` exact, no text) | AST:101-105 |
| 185 | `throw new JsonException("app-settings.json is not a JSON object.")` | LOG | `JsonException`, caught at line 151 (`catch (JsonException) { root = new JsonObject(); startedOver = true; }`), message never read | INTERNAL. `// not-prose: caught two frames up, the message is never read` | UNPINNED | not shown |

**Constraint that decides line 136:** `AppSettingsFile.cs` and `Persistence/FileLock.cs` are source-linked (`<Compile Include ... Link>`) into `tests/ModManager.App.NexusValidate.Tests`, a project that references **neither WinUI nor ModManager.Core** (its csproj comment says so on purpose, so it avoids the bare-build hang). `CoreText`, `CoreIOException` and `CoreStrings.resx` are Core files, so a keyed `Busy` stops that project compiling. Options: (a) mark line 136 `// not-prose: source-linked into the Core-free NexusValidate test project; shown only to the agent, which is English` and note for L6; (b) also link `Text/CoreText.cs` and the resx into that project (heavy, and it drags the culture machinery in); (c) keep `AppSettingsFile` text-free by having callers pass the busy factory. Recommend (a): exposure is the agent plus a rare restore path, both English-first today.

## Hand-convert list (invisible to the fence)

| file:line | literal | why the fence misses it | action |
|---|---|---|---|
| RegistrationRepairText.cs:20 | `public const string Saved = "Saved."` | one word | UI sentence in `RepairSaveOutcome.Message`. A `const` cannot read the table: becomes a property (as `SaveWritePolicy` did in PR 5). Only consumer RRS:165 (no `case` label, no test reads the constant). Key `RegistrationRepair_Saved` |
| RegistrationRepairText.cs:76 | `" and "` joiner between two `{Describe(...)}` | one word | inside the head sentence of `Clobbered`: goes into the three whole-sentence keys, not a code join |
| EnginePresets.cs:64 | `"Game"` fallback for a blank name | one word | PERSISTED as `GameName`. A default name written to games.json must not follow the UI language. Keep English; comment it |
| EnginePresets.cs:47 | `"game"` fallback in `Slugify` | one word | PERSISTED as the entry **id**, half the data-dir key (`Scanner.DataDirForGame`). Never key. Note: also the id for a name with no ASCII letters |
| EnginePresets.cs:62, 65, 71, 78 | `"custom"`, `"ue-pak"`, `"mods"` | tokens | engine ids and folder names: identity, never keyed |
| DataDirMove.cs:318 | `"{bytes / 1024.0 / 1024.0:N0} MB"` | one word | unit string, culture-formatted number; pass through as an arg. L6 (unit, grouping) |
| DataDirMove.cs:134 | `".moving-"` | token | staging folder suffix, matched by a test glob (`*.moving-*`, DDMT:388): INTERNAL, not prose |
| DamagedFiles.cs:46 | `".corrupt-"` | token | on-disk side-file name, matched by `AsideCopies` in tests and by users: INTERNAL |
| AppSettingsFile.cs:39-47, 198 | `"missing"`, `"ok"`, `"unreadable"` | one word | `AppSettingsSnapshot.FileState`, compared in code (`ThemeChangedOnDisk`) and returned to the agent by `get_app_settings`: tokens |
| AppSettingsFile.cs:68-84 | `"mica"`, `"acrylic"`, `"solid"`, key names (`themeId`, `closeToTray`, ...) | one word | on-disk JSON keys and enum tokens: INTERNAL |
| GameDefinitionImport.cs:26, 68 | `DocumentsMyGames`, `AppData`, ..., `modPath`, `saveSubPath`, `requiredLauncher` | one word | JSON tokens the LLM must reproduce verbatim: data, passed as args |
| RegistrationChange.cs:276 | `"mods"` | one word | default location name, identity (keys per-location disable metadata) |
| RegistryStore.cs:14, 87; DataDirMoveJournal.cs:36, 47, 66 | `games.json`, `.lock`, `pending-moves`, `.json` | tokens | file names, INTERNAL |

No Registration*/GameRegistration/Persistence/* file outside the nine has a counted or hidden sentence (`GameRegistration.cs`, `RegistrationRefresh.cs`, `FileLock.cs` hold no prose literals). `RegistrationRefresh.cs` has none because its text lives in comments.

## Plan inputs

### 1. Recommended 7a scope and counts

Files: all nine, 90 segments, matching the baseline. **67 real conversion segments** and **23 markers**:
- Conversions (segments): RegistrationChange 13 (6 sentences), RegistrationRepairText 18 (+1 hand-converted `Saved.`), EnginePresets 2 (labels 30 and 32, only if the ruling below keys them), GameDefinitionImport 13 (8 keys), DataDirMove 10 (6 keys), DataDirMoveJournal 4 (2 keys), RegistryStore 3 (2 keys), DamagedFiles 3 (2 keys, line 63 and 80 share one), AppSettingsFile 1 (only if ruling 3 picks keying; else 0).
- Markers: EnginePresets 21 (9 product-noun labels, 11 Hints if kept rather than deleted, the title suffix), RegistryStore 1 (line 100), AppSettingsFile 1 (185; plus 136 if option (a)).
- About **37 new keys** (6 + 8 + 2 + 8 + 6 + 2 + 2 + 2 + 1), against PR 6's 69 conversions and ~55 keys. **7a fits one PR**: there is no sealed type, no `ICoreText` retrofit, no catalog record reshape beyond `EnginePreset`, and no sentence-by-ternary plural. The spec's "~90" holds as segment count. If review budget says split: **7a-i** RegistrationChange + RegistrationRepairText + DataDirMove + DataDirMoveJournal (45 segments, one feature: the repair flow, all UI); **7a-ii** EnginePresets + GameDefinitionImport + RegistryStore + DamagedFiles + AppSettingsFile (45 segments, the setup and persistence edges). Do not cut in the middle of RegistrationChange / DataDirMove, since the Blockers cross them.

### 2. English pins needed before anything moves

Write one `Pr7aEnglishPinsTests` (whole strings, `SavesEnglishPinsTests` style, invariant culture first, then `PseudoTable`), plus a reads-the-table test:
- **RegistrationChange (all UNPINNED whole):** the six texts: id change, blank root, missing folder, blank mod path, engine change with a null `stored.Engine` (documents the `''`), the game-folder note. Existing RCT only has `NotEmpty` and two fragments.
- **RegistrationRepairText (PARTIAL only):** whole `SavedOldFolderRemains`, `SaveFailedAfterMove` both arms, `Clobbered` x3 branches including a null root ("not set"), the `sourceSurvived` true with `movedFrom` null edge, `Saved`.
- **GameDefinitionImport (PARTIAL, one word):** all eight texts whole, including `Not valid JSON: ` with a fixed `JsonException` message passed in, both Allowed lists, the relative-path and digits messages.
- **DataDirMove:** the already-launcher-data refusal whole, the three verify mismatch texts (force each by editing a copy mid-move or call the extracted helper), the space refusal whole, the in-use text whole (DDMT:383-385 is four fragments).
- **DataDirMoveJournal:** both messages whole.
- **RegistryStore / AppSettingsFile / DamagedFiles:** `Busy` x2, the unreadable-games.json text, `EnsureWritable` text. (`Sentence` is already PINNED, DFT:179-183.)
- **EnginePresets:** the default `WindowTitle` (`"<name> Mod Launcher"`) and the `"Game"` fallback in `BuildGameEntry` (UNPINNED today), and that `register_game` persists the same title under `McpCulture.Pin()` and under `PseudoTable` in the app process (it must not follow the table).
- **Agent side:** `register_game` and `apply_theme` error `detail` stay English under `McpCulture.Pin()` with the table in place (the `SharedSurfacesStayEnglishForTheAgentTests` model), and a keyed `CoreIOException` through `ErrorRemedy.DescribeEnglish` stays English.
- **The cross-file splice:** keep LCDK:143 passing byte-for-byte (the "already launcher data" refusal inside `LibraryCheck`'s `Moved` finding) and add a pin for LC:157's join.
- If Labels 30 and 32 are keyed: `Presets["custom"].Label` and `["decima"].Label` whole, plus a read-time culture proof.

### 3. Riskiest conversions

1. **`EnginePresets.Presets` static table** (line 12): labels would freeze at first touch; needs a `LabelKey` + computed `Label`, or leave data. Record shape (`EnginePreset`) is constructed in one place. Persisted neighbour in the same method (the `" Mod Launcher"` title and the `"Game"` / `"game"` fallbacks: **never keyed**).
2. **`AppSettingsFile.cs` is source-linked into a Core-free test project** (`tests/ModManager.App.NexusValidate.Tests`, with `FileLock.cs`). A `CoreText` call there breaks that project's build. Decide before touching line 136.
3. **Exact-type `Assert.Throws<IOException>` at RLT:59, 100, 126, ASFT:231, DFT:126 and `ThrowsAsync` at DFT:159.** A `CoreIOException` is an `IOException` subclass, so every one moves to `ThrowsAny`. No `catch (IOException)` by type is affected (the subtype still matches). `ErrorRemedy`'s Win32/`Mentions` guards read HResult and message, so the keyed ones still fall to the default arm.
4. **Matched strings (tests only; no code matches any of this English).** RCT:332/347 (`Re-detect`), RCT:642 (`can't be blank`), LCDK:143 through LC:157, RLT:61/102 (the Nothing/nothing pair), DDMT:383-385, DFT:179-183, RRT `DoesNotContain` words. All need the pins above, run first.
5. **Clause splices that need restructuring:** `DataDirMove.Verify`'s three fragments spliced after a head (`"original: " + rel + " is missing."`), and `RegistrationRepairText.Clobbered` (three branches plus the `not set` fragment). Both are whole-sentence-per-branch work, byte output unchanged. `Clobbered`'s `Describe()` fallback must pass `CoreText.Get("RegistrationRepair_NotSet")` so the PseudoTable proof sees it.
6. **Persisted / written text:** `DamagedFiles.Sentence` is written to the app error log (MVM:950) and would go localized; the `windowTitle` default is persisted by both the app and the agent. `DataDirMoveJournal` itself persists no sentence (verified). No `StoredText` needed anywhere in 7a.
7. **`DataDirMove.Execute` shows `e.Message` raw** (line 184). After the keyed `CoreIOException` it composes a localized message while every other failure is still raw .NET text. Wrap with `CoreTextArg.MessageOf(e)`-style handling only where a sentence embeds it (none does today); not required for 7a, but note the inconsistency.
8. **`LC:157` splices `plan.Blockers`**, so PR 8's library check inherits the sentence shape (blockers joined by `" "` after `"626 can't point it there yet: "`).

### 4. Behavior bugs noticed (listed, not fixed)

- `RegistryStore` and `AppSettingsFile` `Busy` messages end "try again." and `ErrorRemedy`'s default arm appends its own "try again after a Refresh" suffix, so the person reads two try-agains. The suffix cannot help either way (a retry later is the fix).
- `DataDirMove.Execute` returns `e.Message` raw (line 184) for any exception that is not a sharing violation: a denied path or a too-long path reaches the person as .NET text, bypassing `ErrorRemedy`. `RRS:83` only falls back to its own sentence when `Error` is null.
- `RegistrationChange.cs:172` prints `''` for an unset engine (`'{stored.Engine}'` with null), reading "from '' to 'ue-pak'".
- `DataDirMove.Mb()` rounds with `N0`: a payload under 0.5 MB reads "Moving 0 MB", and the grouping separator follows the current culture (L6).
- `Clobbered` drops the "old folder could not be removed" tail when `sourceSurvived` is true but `movedFrom` is null (a defensive guard, but it silently loses the warning).
- `EnginePreset.Hint` (11 sentences) is read nowhere; `GameEntry.WindowTitle` is written by `BuildGameEntry` / `register_game` and read nowhere. Both are dead.
- `DamagedFiles.Sentence` writes a localized sentence to the error log after conversion (see risk 6).
- `RegistrationChange.cs:185` instructs "Use Re-detect afterwards if the Launch button stops working": the App's menu item is "Re-detect launchers & frameworks" and the button is "Play" in places. The English is already loosely coupled to the UI copy.
- `DataDirMove.Verify`'s lowercase fragment `the copy has extra files.` makes the sentence read "... original: the copy has extra files." (a lowercase start after a colon, inconsistent with the other two).
- The fence counts line 62's tail `, EnginePresets.Presets.Keys)}.` as its own segment but not line 65's equivalent `, SaveRoots)}.`, so the two sibling sentences contribute 2 and 1 segments. The baseline for `GameDefinitionImport.cs` lowers by segments (13), not sentences (8).

### 5. Rulings the plan must make

1. **EnginePresets labels.** Recommend: nine labels are product nouns, mark each `// not-prose: engine product names (a catalog label, matched by key not by text)`; key only the two with prose, "Decima (loose-root)" and "Custom (set manually)", through a `LabelKey` on `EnginePreset` and a computed `Label` that resolves at read time (so the table is not frozen). Alternative: mark all eleven as catalog data like PR 5's save-type labels and spend no keys. The first costs 2 keys and a record-shape edit in one file; the second is simpler but leaves two English phrases inside a localized dropdown. Either way no label is persisted or matched.
2. **Dead Hints.** Recommend deleting the `Hint` field and its eleven sentences (and the fifth constructor argument): nothing reads them, the fence stops counting them, and git keeps the text. Fallback: mark the eleven lines `// not-prose: unread`, which keeps a dead field. Do not key them.
3. **`AppSettingsFile` Busy** (source-linked, Core-free project): marker (a) recommended, or key and link CoreText into that project. Needs a ruling because it decides a csproj change.
4. **The `" Mod Launcher"` suffix and the `"Game"` / `"game"` fallbacks:** confirm "never localized, never keyed" (persisted, write-only today). The title is a candidate for deletion with its dead field, which is out of scope for L2.
5. **`GameDefinitionImport`'s embedded field names.** Confirm field names and engine ids are data args (the user pastes them back into an LLM), and that `JsonException.Message` goes in as a plain English-by-runtime arg, not `MessageOf`.
6. **`DataDirMove` verify fragments:** three whole-sentence keys (recommended) versus one key with a `{0}` clause arg. The rule says whole sentences; the cost is one more key and a small `Verify` signature change.
7. **`DamagedFiles.Sentence` in the error log:** add an English overload, or move the log call to English at MVM:950 (an App edit). Also whether `RegistrationRepairService` / `MainWindow` App literals (RRS:83, 121; MW:321, 330-334) wait for the App pass or ride 7a (recommend wait, as the spec scopes Core).
8. **`Re-detect` inside a note.** Keep the whole sentence English-worded as-is and record the dependency for L3, or key it with the menu label as an arg (`{0}`) so it cannot drift from the App. The second is cleaner but moves a UI label into Core's call.
