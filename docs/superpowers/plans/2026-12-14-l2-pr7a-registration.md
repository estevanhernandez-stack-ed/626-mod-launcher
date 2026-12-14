# L2 PR 7a: Registration and setup, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence the game setup preview, the repair-save outcome, the data-folder move, the interrupted-move
notice, the pasted game definition, the engine dropdown and the persistence refusals show a person comes from
`CoreStrings.resx`, with the English byte-identical and the agent still getting English.

**Architecture:** The PR 4 to 6 tools, unchanged: pins first, whole-sentence keys per branch, keyed stand-ins for
thrown types, `// not-prose` for identity and for text nobody reads, and static tables that resolve on read. Two
things are specific to this PR. Two clause splices (`DataDirMove.Verify`'s mismatch fragments and
`RegistrationRepairText.Clobbered`'s branches) become whole sentences per branch with the bytes unchanged. And
`EnginePresets` writes defaults into games.json beside the labels it shows, so the persisted half is marked and never
keyed.

**Tech Stack:** .NET 10, C#, xUnit 2.9. Core, plus one App line (Task 6).

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 7a).
**Inventory:** `docs/superpowers/research/2026-12-14-l2-pr7a-inventory.md`. Every row, class, pin and display path is
there; this plan names rows by file and line from it. Read its first section (four routes text takes to a person) and
its "Riskiest conversions" before any task.

**Starting point:** the fence counts 90 segments in the 9 files: `EnginePresets.cs` 23, `RegistrationRepairText.cs`
18, `RegistrationChange.cs` 13, `GameDefinitionImport.cs` 13, `DataDirMove.cs` 10, `DataDirMoveJournal.cs` 4,
`Persistence/RegistryStore.cs` 4, `Persistence/DamagedFiles.cs` 3, `AppSettingsFile.cs` 2. The whole fence stands at
334 segments in 59 files. The end state is 244 segments in 50 files: all nine reach zero.

## Rulings already made (from the inventory's open questions)

- **One PR, not 7a-i / 7a-ii.** About 67 conversions and 37 keys, with no sealed type, no `StoredText` and no plural.
  Smaller than PR 6.
- **Engine labels: nine marked, two keyed, resolved on read.** The nine product-noun labels get
  `// not-prose: engine product name, selected by key`. "Decima (loose-root)" and "Custom (set manually)" are keyed
  (`EnginePresets_Label_Decima`, `EnginePresets_Label_Custom`). `Presets` becomes
  `public static IReadOnlyDictionary<string, EnginePreset> Presets => Build();`, the `FrameworkDeps.Catalog` pattern,
  so the label resolves on each read and a language set after first touch still shows. The `EnginePreset` record
  keeps `string Label`. Eleven entries, rebuilt per read: the allocation is noise, and every reader
  (`TryGetValue`, `ContainsKey`, `.Keys`, indexers) compiles unchanged. `Dictionary` keeps insertion order, so the
  dropdown order and the "Allowed:" list are unchanged.
- **The dead `Hint` field is deleted**, with its eleven sentences and the record's fifth positional parameter. Nothing
  reads it (inventory, *Hint*); git keeps the text. `EnginePreset` is constructed only in `EnginePresets.cs`.
- **Persisted defaults are never keyed.** The `" Mod Launcher"` window-title suffix (`windowTitle` in games.json, also
  written by `register_game`), the `"Game"` name fallback and `Slugify`'s `"game"` id fallback stay English, each
  with a `// not-prose: persisted to games.json, never localized` marker (the two one-word ones are invisible to the
  fence; mark them anyway so a later reader knows).
- **`AppSettingsFile` Busy (line 136) is marked, not keyed.** The file is source-linked into the Core-free
  `tests/ModManager.App.NexusValidate.Tests`, so a `CoreText` call breaks that build. Its readers are the agent
  (`apply_theme`, English) and a rare restore path. Marker:
  `// not-prose: source-linked into the Core-free NexusValidate tests; read by the agent, carried to L6`. Line 185's
  `JsonException` is caught and never read: `// not-prose: caught two frames up, the message is never read`.
- **`RegistryStore` line 100's `JsonException` is marked** (`// not-prose: inner of a wrapped refusal, never shown`).
  Lines 104-105 and 113 become keyed `CoreIOException(key, [], inner)`: two keys, because "nothing" and "Nothing"
  start a clause and a sentence.
- **`DataDirMove.Verify` returns a kind, not a clause.** Three whole keys (`DataDirMove_Mismatch_Missing`,
  `_DifferentSize`, `_ExtraFiles`), each the full sentence with "The copy did not match the original: " inside, and
  `Execute` throws `CoreIOException(key, [rel])`. The lowercase "the copy has extra files." stays byte-identical.
- **`RegistrationRepairText.Clobbered` is three whole keys** (`_NothingMoved`, `_Moved`, `_MovedSourceRemains`), the
  shared head repeated in each and its `" and "` inside the value. The "not set" fragment is its own key
  (`RegistrationRepair_NotSet`), passed as an argument, the way a path is. `public const string Saved` becomes a
  property (`RegistrationRepair_Saved`); its one reader (RRS:165) compiles unchanged.
- **`DamagedFiles` lines 63 and 80 share one key** (`DamagedFiles_CouldNotRead`). `EnsureWritable` throws
  `CoreIOException`. The error log gets English: add `DamagedFiles.SentenceEnglish(n)` (through
  `CoreText.FormatInvariant`) and switch MVM:950's log line to it. MVM:951's status line keeps `Sentence`. That one
  line is the PR's only App edit.
- **`GameDefinitionImport`: field names, engine ids and the allowed lists are data.** `Missing required field: {0}.`
  is one key with the field name as the argument (the user pastes it back into the model's JSON).
  `Unknown engine` and `Unknown saveRoot` stay two keys. `JsonException.Message` goes in as a plain argument, not
  `CoreTextArg.MessageOf`: it is not a keyed exception. `{0} must be digits only: {1}` takes `steamAppId` as data.
- **`RegistrationChange`'s "Re-detect" note stays one whole sentence**, the App's menu label inside it. The dependency
  goes to L3 in the docs task.
- **The cross-file splices keep their bytes.** `LibraryChecker.cs:157` (PR 8) joins `plan.Blockers` after its own
  head; `LibraryCheckDiskKindsTests:143` matches "There is already launcher data in that location" through it and must
  stay green untouched.
- **Exact-type asserts move to `ThrowsAny<IOException>`:** RLT:59, 100, 126, DFT:126 and DFT:159 (`ThrowsAnyAsync`).
  ASFT:231 stays exact: that Busy is marked and is still a plain `IOException`. No `catch (IOException)` changes
  behavior: the subclass still matches, and `ErrorRemedy`'s guards read HResult and message.
- **Bugs the inventory noticed and this PR leaves alone:** the double "try again" (Busy plus `ErrorRemedy`'s suffix),
  `DataDirMove.Execute`'s raw `e.Message` for other failures, `''` for an unset engine, the dropped Clobbered tail when
  `movedFrom` is null, `Mb()`'s rounding and culture separators, the lowercase extra-files fragment, the write-only
  `WindowTitle`. Each goes to the docs task's carry list.

## Global Constraints

- Branch `feat/l2-pr7a-registration` off `master`. Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Never kill `ModManager.Mcp` or `ModManager.App`. The
  only App edit is MVM:950 (Task 6); building the App needs it closed: check `Get-Process ModManager.App` first, and if
  it runs, stop and report instead of building.
- `tests/ModManager.App.NexusValidate.Tests` must still build: `AppSettingsFile.cs` and `FileLock.cs` stay free of
  Core-only types. Task 6 builds that project.
- Release check per task: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path
  <scratch> --filter <filter>`. Leave out the tests that walk to repo files: ledger, fence, golden, StoreSku,
  CoreTextKey, DesignLaw, `AdoptionReviewTextTests.Both_review_dialogs_read_the_one_spelling` and MasterShape.
- The English a person sees and the agent reads is **byte-identical**. A pin that goes red is a conversion bug, never a
  reason to edit the pin.
- Follow `.claude/rules/core-text.md`:
  - Keys are `<Surface>_<Thing>`. A value has no leading or trailing spaces.
  - Each branch gets a whole-sentence key; the key literal sits inside the CoreText call (if/else around whole calls).
  - A static table resolves on read.
  - A separator joined in code stays in code.
  - One ledger header per key. A literal whose hole is a code-side ternary is pinned in both forms instead of ledgered.
- Surfaces: `RegistrationChange_`, `RegistrationRepair_`, `EnginePresets_`, `GameDefinition_`, `DataDirMove_`,
  `DataDirMoveJournal_`, `RegistryStore_`, `DamagedFiles_`.
- Pseudo assertions are whole-string `Assert.Equal`.
- Lower the prose baseline in the same commit as each change: run that one command with `MMB_UPDATE_BASELINE=1`, then
  read the diff. Only the task's files move, and only down.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **The engine dropdown after a language change.** Read `EnginePresets.Presets["custom"].Label` under invariant, then
   under `PseudoTable` + `UiCultureScope("de-DE")`. Expected: the second read is bracketed, and the nine product
   labels are unchanged under both. Pinned in Task 5.
2. **A game added on a German Windows, by the App and by the agent.** Expected: `BuildGameEntry` writes
   `windowTitle` "<name> Mod Launcher", `gameName` "Game" for a blank name and id "game" for a name with no ASCII
   letters, identical under `PseudoTable`; `register_game` under `McpCulture.Pin()` writes the same. Pinned in Tasks 1
   and 5.
3. **A save that something else clobbers, each branch, with an unset path.** Expected: all three Clobbered forms read
   exactly as today, "not set" in place of a missing path, and the `sourceSurvived`-with-null-`movedFrom` edge drops
   the tail as today. Pinned in Tasks 1 and 4.
4. **A data-folder move whose copy doesn't match.** Expected: each of the three mismatch kinds reaches
   `DataDirMoveResult.Error` byte-identical, and the sharing-violation path still returns its own in-use sentence.
   Pinned in Tasks 1 and 3.
5. **games.json busy or unreadable, seen by the agent.** Expected: `register_game`'s `ErrorRemedy.Describe` detail is
   English under `McpCulture.Pin()` with the pseudo table in place, while the App reads the table; a damaged-file
   notice logs English and shows the table's text. Pinned in Tasks 1 and 6.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/RegistrationEnglishPinsTests.cs`; extend
`SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Whole-string `Assert.Equal` pins through the production entry points, one test per branch, for every row the
  inventory marks UNPINNED or PARTIAL (its *English pins needed* list):
  - `RegistrationChange.Plan`: the id-change blocker, the blank-root blocker, the missing-folder blocker, the blank
    mod-path blocker, the engine-change note with a null stored engine (documents the `''`), the game-folder note.
  - `RegistrationRepairText`: `Saved`, `SavedOldFolderRemains`, `SaveFailedAfterMove` both arms, `Clobbered` all
    three branches, once with a null root ("not set"), and the `sourceSurvived` true with `movedFrom` null edge.
  - `GameDefinitionImport`: all eight texts whole. For "Not valid JSON: ", feed a fixed malformed input and pin the
    whole result (the `JsonException` text is the runtime's; if it is unstable across runs, assert the prefix plus
    the exact message `JsonException` gives in the same test).
  - `DataDirMove`: the already-launcher-data refusal, the space refusal (fixed byte counts), the in-use sentence, and
    the three mismatch sentences. A mismatch that no public entry point can force without a src change goes in the
    report; Task 3 pins it at the extracted helper.
  - `DataDirMoveJournal`: both messages whole.
  - `RegistryStore`: Busy and the unreadable-games.json text, through `ThrowsAny<IOException>` matching `Message`.
  - `DamagedFiles.EnsureWritable`'s text (`Sentence` is already pinned at DFT:179-183).
  - `EnginePresets.BuildGameEntry`: the default `WindowTitle`, the `"Game"` fallback, and the `"game"` id for a name
    with no ASCII letters.
  - `LibraryChecker`'s moved-game finding with a blocker: the whole joined line (LC:157).
- [ ] Agent pins (the file's existing pattern: `PseudoTable` + `UiCultureScope("de-DE")` + `McpCulture.Pin()`):
  - a `RegistryStore` Busy through `ErrorRemedy.Describe` is plain English;
  - an `EnsureWritable` refusal through `ErrorRemedy.Describe` is plain English;
  - `register_game` persists `windowTitle` "<name> Mod Launcher".
- [ ] Prove each group can fail: change one expected character, watch it go red, restore. Commit
  `test(core-text): pin the registration and setup sentences`.

### Task 2: Mark what is identity or unread, and delete the dead Hints

**Files:** `EnginePresets.cs`, `GameEntry.cs` (the `EnginePreset` record), `AppSettingsFile.cs`,
`Persistence/RegistryStore.cs` (line 100 only), baseline.

- [ ] Delete `EnginePreset.Hint` (the record's fifth parameter) and the eleven Hint arguments. Grep `src` and `tests`
  for `Hint` on a preset first; the inventory found none.
- [ ] Mark the nine product-noun labels `// not-prose: engine product name, selected by key`. Where a label shares a
  line with other arguments, keep the label on its own line so the marker covers it alone. Leave the Decima and Custom
  labels unmarked: Task 5 keys them.
- [ ] Mark the `" Mod Launcher"` suffix, the `"Game"` fallback and the `"game"` slug fallback
  `// not-prose: persisted to games.json, never localized`.
- [ ] `AppSettingsFile.cs` lines 136 and 185, `RegistryStore.cs` line 100: the markers from the rulings.
- [ ] Baseline down for these files only: `AppSettingsFile.cs` reaches zero, `EnginePresets.cs` drops to 2,
  `RegistryStore.cs` to 3. Suite green, and `dotnet build tests/ModManager.App.NexusValidate.Tests` green. Commit
  `refactor(core-text): mark the setup surface's names and drop the unread engine hints`.

### Task 3: The setup preview and the data-folder move

**Files:** `RegistrationChange.cs`, `DataDirMove.cs`, `DataDirMoveJournal.cs`, resx, ledger, baseline. Tests: create
`tests/ModManager.Tests/Text/RegistrationReadsTheTableTests.cs`. These three go together because the move's refusal is
a Blocker of the plan.

- [ ] Failing pseudo tests per branch first, including Review Focus 4 (each mismatch kind, and the in-use path) and the
  LC:157 joined line under `PseudoTable` (the blocker bracketed inside LibraryChecker's English head). Watch them fail.
- [ ] `RegistrationChange`: six whole keys (`RegistrationChange_IdCannotChange`, `_GameRootRequired`,
  `_NoFolderAt`, `_ModPathBlank`, `_EngineChange`, `_GameRootNote`). The engine change keeps
  `'{0}'`/`'{1}'` with the raw (possibly null) engine values, so the `''` stays.
- [ ] `DataDirMove`: `DataDirMove_AlreadyLauncherData`, `DataDirMove_InUse`, `DataDirMove_NotEnoughSpace`
  (`{0}`..`{3}` = the four formatted values; `Mb()` stays in code). `Verify` returns
  `(MismatchKind Kind, string? Rel)?` (a private enum `Missing`, `DifferentSize`, `ExtraFiles`), and `Execute` throws
  `new CoreIOException(key, [rel])` chosen by a switch around whole calls. The three keys are whole sentences. The
  sharing-violation filter (`HResult == HrSharingViolation`) is unchanged.
- [ ] `DataDirMoveJournal`: `DataDirMoveJournal_NeedsYou` (the possessive stays inside the value, carried to L6) and
  `DataDirMoveJournal_Finished`.
- [ ] Ledger, baseline (all three files to zero), suite, Release filter. LCDK:143 stays green untouched. Commit
  `refactor(core-text): the setup preview and the data-folder move read the table`.

### Task 4: The repair-save outcome

**Files:** `RegistrationRepairText.cs`, resx, ledger, baseline. Tests: extend `RegistrationReadsTheTableTests.cs`.

- [ ] Failing pseudo tests first: each method's branches, `Saved`, and Review Focus 3 (the three Clobbered forms with
  a null root, the "not set" fragment bracketed inside the bracketed sentence). The `DoesNotContain(spare, safe to
  delete, …)` test (RRT:56-64) stays as is: it runs under the invariant culture.
- [ ] `Saved` becomes `public static string Saved => CoreText.Get("RegistrationRepair_Saved");`. Grep for a `case`
  label or attribute use first.
- [ ] `SavedOldFolderRemains`: one key. `SaveFailedAfterMove`: two keys chosen by if/else on `sourceSurvived`.
- [ ] `Clobbered`: `RegistrationRepair_Clobbered_NothingMoved`, `_Moved`, `_MovedSourceRemains`, each the head plus
  its branch, `{0}`..`{3}` the four described paths and `{4}`/`{5}` `movedTo`/`movedFrom` where present. `Describe`
  returns `CoreText.Get("RegistrationRepair_NotSet")` for a missing path. The branch choice keeps today's condition,
  including the null-`movedFrom` edge.
- [ ] Ledger (the three Clobbered keys reproduce today's head + branch concatenation; ledger each as its joined
  literal, or pin both forms where the source has no single literal), baseline to zero, suite, Release filter. Commit
  `refactor(core-text): the repair-save outcome reads the table`.

### Task 5: Engine labels and pasted game definitions

**Files:** `EnginePresets.cs`, `GameDefinitionImport.cs`, resx, ledger, baseline. Tests: extend
`RegistrationReadsTheTableTests.cs`.

- [ ] Failing tests first: Review Focus 1 (read `Presets["custom"].Label` and `["decima"].Label` under invariant, then
  pseudo, the second bracketed; a product label identical under both) and Review Focus 2 (`BuildGameEntry` under
  `PseudoTable` writes the English title, name and id). Each `GameDefinitionImport` branch under pseudo.
- [ ] `Presets` becomes `=> Build()`; `Build()` creates the eleven entries, the two keyed labels through
  `CoreText.Get`.
- [ ] `GameDefinitionImport`: `GameDefinition_ExpectedArray`, `_NotValidJson` (both sites), `_Empty`,
  `_MissingField` (four sites, the field name as `{0}`), `_UnknownEngine` and `_UnknownSaveRoot` (value, joined list),
  `_PathMustBeRelative` (label, path), `_SteamAppIdDigits` (`{0}` = `steamAppId`, `{1}` the value). The `", "` list
  joins stay in code.
- [ ] Ledger, baseline (both files to zero), suite, Release filter. Commit
  `refactor(core-text): engine labels and pasted game definitions read the table`.

### Task 6: Persistence refusals and the damaged-file notice

**Files:** `Persistence/RegistryStore.cs`, `Persistence/DamagedFiles.cs`, `src/ModManager.App/ViewModels/
MainViewModel.cs` (line 950 only), resx, ledger, baseline. Tests: extend `RegistrationReadsTheTableTests.cs`; RLT:59,
100, 126; DFT:126, 159.

- [ ] Failing tests first: `RegistryStore` Busy and unreadable under pseudo (bracketed `Message`, English
  `CoreTextLog.English`), `EnsureWritable` likewise, `Sentence` both branches bracketed, `SentenceEnglish` both
  branches English under pseudo, and Review Focus 5's agent pins from Task 1 still green.
- [ ] `RegistryStore`: `CoreIOException("RegistryStore_Unreadable", [], inner)` and the Busy factory returns
  `CoreIOException("RegistryStore_Busy", [], inner)`. RLT:59, 100, 126 move to `ThrowsAny<IOException>`.
- [ ] `DamagedFiles`: `DamagedFiles_SetAside` and `DamagedFiles_CouldNotRead` (lines 63 and 80). `EnsureWritable`
  throws `CoreIOException("DamagedFiles_CouldNotRead", [name])`. Add
  `public static string SentenceEnglish(DamagedFileNotice n)` through `CoreText.FormatInvariant`. DFT:126 and DFT:159
  move to `ThrowsAny` / `ThrowsAnyAsync<IOException>`.
- [ ] MVM:950 logs `DamagedFiles.SentenceEnglish(n)`; MVM:951 keeps `Sentence`. Check `ModManager.App` is not running,
  then `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`. If it runs, stop and report.
- [ ] `dotnet build tests/ModManager.App.NexusValidate.Tests/ModManager.App.NexusValidate.Tests.csproj` stays green.
- [ ] Ledger, baseline (both files to zero), suite, Release filter. Commit
  `refactor(core-text): persistence refusals and the damaged-file notice read the table`.

### Task 7: Docs

- [ ] Spec *Order of work*: mark item 7a done with the fence count (244 in 50), and carry to L6/L3: the
  `DataDirMoveJournal` possessive, the `" and "` and "not set" inside Clobbered, `Mb()`'s unit and separators, the
  `", "` allowed lists, the "Re-detect" menu label inside a Core sentence (L3), `AppSettingsFile`'s marked Busy (L6),
  and the inventory's bug list (double try-again, raw `e.Message`, `''` engine, dropped tail, lowercase fragment,
  write-only `WindowTitle`).
- [ ] `docs/roadmap.md`: a PR 7a line with the fence count.
- [ ] `.claude/rules/camelcase-json-on-disk.md` needs nothing (no new shape). `.claude/rules/core-text.md`: one line,
  "A default written to disk (a window title, a fallback name or id) is never keyed: mark it, even when the fence
  can't see it."
- [ ] Suite green. Commit `docs(core-text): registration and setup done`.

## Not taken

- The App literals beside this flow (RRS:83, 121; MW:321, 330-334; MVM:5212): L3.
- `LibraryChecker.cs:157`'s head and join: PR 8.
- Fixing any bug on the carry list: each is a behavior or copy change outside L2.
- Deleting the write-only `WindowTitle`: a schema change, not text.
