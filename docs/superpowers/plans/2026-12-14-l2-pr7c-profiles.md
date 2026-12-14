# L2 PR 7c: Profiles and transport, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence that the profile report, the restore summary, the save bundle, the held backup, the personal-data
notice, the contrast warning, the bulk snapshot, the tool registry and the archive reader show a person comes from
`CoreStrings.resx`, with the English byte-identical. Tokens, names and agent-only reasons stay English.

**Architecture:** The PR 4 to 7b tools, unchanged: pins first, whole-sentence keys per branch, keyed stand-in exceptions
for thrown sentences (`ThrowsAny` moves), `CoreTextArg.MessageOf` for an embedded failure, `// not-prose` for
identity and for text nobody reads. Two things are specific to 7c. Three sentences carry two counts, and
`CoreText.Plural` takes one count. And `ToolRegistry` throws the sealed `InvalidDataException`, which the App catches
by name, so this PR makes one App edit.

**Tech Stack:** .NET 10, C#, xUnit 2.9. Core, plus one line in `MainViewModel.cs`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 7c).
**Inventory:** `docs/superpowers/research/2026-12-14-l2-pr7c-inventory.md`. It holds every row, class, pin and
display path, and this plan names rows by file and line from it. Read its first section (how text reaches a person)
and its *Plan inputs* before any task.

**Starting point:** the fence counts 56 segments in the 10 files: `Transport/ProfileReport.cs` 16,
`Transport/ProfileRestore.cs` 13, `Transport/SaveBundle.cs` 7, `Themes.cs` 6, `Transport/PendingRestore.cs` 4,
`Transport/PersonalDataScan.cs` 3, `ArchiveReader.cs` 2, `BulkSnapshot.cs` 2, `Tools/ToolRegistry.cs` 2,
`Transport/SafeExtractPath.cs` 1. The whole fence stands at 203 segments in 41 files. The end state is 147 segments in
31 files: all ten reach zero.

## Rulings already made (from the inventory's open questions)

- **One PR.** 48 conversion segments, about 43 key names (about 53 resx entries), 8 marker segments on 6 lines, and 11
  thrown sentences. 7c is larger than 7b because the profile sentences carry many plurals. The tasks split by display
  family, so each review stays small.
- **Two counts in one sentence (ProfileReport:54, ProfileRestore:79-80):** a plural family on the first count, with
  the second count passed as `{1}`, the shared counted phrase `Transport_FileCount_one` / `_other`
  ("{0:N0} file" / "{0:N0} files"). `ProfileReport_Head_one` / `_other` ("{0} game, {1} ({2})." / "{0} games, {1}
  ({2}).") and `ProfileReport_HeadMade_one` / `_other` (the same plus ", backed up {3}" before the period).
  `ProfileRestore_Restored_one` / `_other` ("Restored {0} game — {1} ({2})." / "... games ..."). Record the result as
  an L6 carry: a counted phrase spliced into a sentence.
- **Here and waiting (ProfileReport:62-63):** two clause families joined with `" "` in code:
  `ProfileReport_SomeHere_one` / `_other` ("{0} of them is set up here;" / "{0} of them are set up here;") and
  `ProfileReport_SomeWaiting_one` / `_other` ("{0} is waiting on the game." / "{0} are waiting on the game."). L6
  carry: two clause keys for one sentence.
- **English bugs keep their bytes.** "1 save files" stays as one Format key, `ProfileReport_DetailSaves`
  ("{0:N0} save files ({1})"). The hardcoded "are" and "is" after `PendingRestore.Describe` stay too. Fixing either is a
  copy change outside L2, and both are filed as dashboard tasks.
- **`RestoreOutcome.Skipped` reasons are keyed lowercase fragments** (`ProfileRestore_SkipNotInBackup`,
  `_SkipGameRunning`, `_SkipNothingForParts`), resolved when the outcome is built. `ProfileRestore_SkippedItem`
  ("{0} — {1}") and `ProfileRestore_Skipped` ("{0} skipped: {1}.") hold the list. The `"; "` join stays in code. These
  reasons are never stored, and only tests compare them. Adding a kind enum is outside L2. L6 carry.
- **`PendingRestore.Hold`'s two throws are keyed** (`CoreInvalidOperationException`), though the only caller (SD:530)
  swallows them today. They are written for a person, and `Hold` is public.
- **The contrast ratio keeps its bytes.** `Themes.cs:213` pre-formats the ratio with
  `ToString("F1", CultureInfo.InvariantCulture)` in code and passes it as `{2}`. The resx value has no format item, so
  it reads "1.0:1" in every culture, as today.
- **`ArchiveReader`'s two messages are keyed:** `CoreFileNotFoundException` (pass `entryName` as `fileName`) and
  `CoreIOException`. When they fire, a person reads them raw (MVM:4827, Scanner:2190).
- **Markers, not keys:**
  - The theme reasons (`not theme JSON`, `missing required colors:`, Themes:244, 248) are read only by the agent
    (ruling D). Marker: `// not-prose: read only by the agent (list_themes, apply_theme), ruling D`.
  - SaveBundle:151's `NotSupportedException` is a programming guard. Marker:
    `// not-prose: programming guard, the panel never asks (see the comment above)`.
  - SaveBundle:154's `DirectoryNotFoundException` text is never read. Marker:
    `// not-prose: ErrorRemedy shows its own sentence for this type; the message is never read`.
  - `BulkSnapshot`'s "bulk change" (line 28) is part of a profile name on disk, and `IsAutomatic` matches it. Marker:
    `// not-prose: part of a profile name, written to disk and matched by IsAutomatic`.
  - ProfileReport:119 is a date format. Marker: `// not-prose: a date format`.
  - Themes:179 is a CSS value. Marker: `// not-prose: a CSS box-shadow value`.
- **The App edit:** MVM:1301 `catch (InvalidDataException)` becomes `catch (CoreInvalidDataException)` in the same
  commit as the `ToolRegistry` conversion. A source-scan test pins it: the `try` around `ToolRegistry.Load` in
  `MainViewModel.cs` catches `CoreInvalidDataException`. The App build is verified only when `ModManager.App` is not
  running.
- **Look-alike sentences stay apart.** Each gets its own key, byte-identical:
  - "Update, then try again" with an em-dash (ProfileRestore:131) and with a hyphen-minus (SaveBundle:275).
  - "Nothing was changed." (ProfileRestore:126) and "Nothing was held." (PendingRestore:66).
- **App surface names inside Core sentences stay English in the keys:** "Profiles" (`BulkSnapshot_Saved`) joins 7b's
  "Play" and "Stop" as an L3 coupling.
- **Smoke scripts match the English restore summary** (`smoke-real-restore.ps1:96, 98`, `smoke-profile-restore.ps1:108`,
  `smoke-held-backup.ps1:131`). Byte-identical English keeps them green. Their reliance on an English UI is an L3
  carry.
- **Bugs the inventory noticed and this PR leaves alone** go to the docs task's carry list. The ones a person sees are
  filed as dashboard tasks at planning time: "1 save files", the "are"/"is" agreement after the held-backup phrase,
  the double "try again", the skipped list naming ids, `Hold`'s unshown refusals, the unshown "Save folder not found",
  and ToolRegistry hiding the in-use case. The three spellings of "not a 626 backup" and the unreachable "bulk change"
  go to the carry list only.

## Global Constraints

- Branch `feat/l2-pr7c-profiles` off `master`. Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --artifacts-path dist/<name>`. `dist/` is gitignored. A
  `%TEMP%` artifacts path breaks the tests that walk the repo. Never kill `ModManager.Mcp` or `ModManager.App`. Never
  build the App while it runs.
- Release check per task: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path
  dist/<name>r --filter <filter>`. Leave out the tests that walk repo files: ledger, fence, golden, StoreSku,
  CoreTextKey, DesignLaw, `AdoptionReviewTextTests.Both_review_dialogs_read_the_one_spelling`, MasterShape,
  RegistryLock, and this PR's App source-scan test.
- The English a person sees and the agent reads is **byte-identical**. A pin that goes red is a conversion bug, never
  a reason to edit the pin. The em-dash and hyphen-minus differences are part of the bytes.
- Follow `.claude/rules/core-text.md`:
  - Keys are `<Surface>_<Thing>`. A value has no leading or trailing spaces.
  - Each branch gets a whole-sentence key, with the key literal inside the CoreText call (if/else around whole calls).
  - Separators joined in code stay in code (`"  ·  "`, `"; "`, `" "`, `", "`).
  - Plurals go through `CoreText.Plural`, count first, with the real count.
  - A thrown sentence uses the keyed stand-in, and exact-type asserts move to `ThrowsAny<Base>`
    (`ThrowsAny<CoreInvalidDataException>` for ToolRegistry).
  - One ledger header per key. Where a literal's hole is a code-side ternary, or a plural family's singular has no
    `{0}`, pin both forms instead of a ledger line.
- Surfaces: `ProfileReport_`, `ProfileRestore_`, `Transport_`, `SaveBundle_`, `PendingRestore_`, `PersonalData_`,
  `SafeExtract_`, `Themes_`, `BulkSnapshot_`, `ToolRegistry_`, `ArchiveReader_`.
- Pseudo assertions are whole-string `Assert.Equal`.
- Lower the prose baseline in the same commit as each change. Run that one command with `MMB_UPDATE_BASELINE=1`, then
  read the diff. Only the task's files move, and only down.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A malformed `tools.json` on reload.** The App's tool list must stay empty. It must not throw out of
   `ReloadModsAsync`. Expected: MVM:1301 catches `CoreInvalidDataException`. Pinned in Task 5 by the source-scan
   test, and by a Core test that `ToolRegistry.Load` on malformed JSON throws a `CoreInvalidDataException` whose inner
   exception is kept.
2. **The profile headline at 1 and 2 games, with 1 and 1,000 files, mixed here/waiting at 1/1, 1/2 and 2/1, with and
   without a backup date.** Expected: today's English exactly, "1,000" under invariant, and under pseudo each sentence
   bracketed whole with the counted phrase bracketed inside it. Pinned in Tasks 1 and 3.
3. **A thrown restore failure through `ErrorRemedy.Describe`.** A not-a-backup or newer-format failure. Expected:
   bracketed under pseudo on screen, English in `CoreTextLog.English` and the error log, and every existing `catch`
   still fires. Pinned in Tasks 1 and 4.
4. **The contrast warning on a German Windows.** Expected: "1.0:1", not "1,0:1", on screen and for the agent; the
   agent's `contrastWarnings` stay English with the table in place. Pinned in Tasks 1 and 5.
5. **A bulk snapshot under the pseudo table.** Expected: the profile name stays "Before bulk change ..." and
   `IsAutomatic` still matches it; the reassurance sentence reads bracketed with the English profile name unbracketed
   inside. Pinned in Tasks 1 and 5.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/TransportEnglishPinsTests.cs`; extend
`SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Whole-string `Assert.Equal` pins through the production entry points, one test per branch, for every row the
  inventory's *English pins needed* lists:
  - `ProfileReport.Headline` and `ProfileReportText.DetailFor`, every case it names, including "1 save files".
  - `RestoreResult.Summary`, every case it names.
  - Every thrown sentence it names, whole, and each once through `ErrorRemedy.Describe`.
  - `PersonalDataScan.MessageFor`.
  - `StateStrip_BackupDetail` composed with "1 mod file".
  - `Themes.ContrastReport`: one line, then the same line under a `de-DE` `CurrentCulture` (`1.0`).
  - `BulkSnapshot.Reassurance`.
- [ ] Markers stay English, under `PseudoTable` + `UiCultureScope("de-DE")`: `BulkSnapshot.NameFor` with an empty
  operation still returns "Before bulk change ..." and `IsAutomatic` matches it, and the `LoadUserThemes` reasons
  still read "not theme JSON".
- [ ] Agent pins, following the file's existing pattern (`PseudoTable` + `UiCultureScope("de-DE")` +
  `McpCulture.Pin()`, `[Collection("McpDataRoot")]`): `list_themes`' `contrastWarnings` are English.
- [ ] Prove each group can fail: change one expected character, watch the test go red, then restore it. Commit
  `test(core-text): pin the profile and transport sentences`.

### Task 2: Mark the tokens, guards and agent-only reasons

**Files:** `Transport/ProfileReport.cs` (line 119 only), `Transport/SaveBundle.cs` (lines 151 and 154 only),
`Themes.cs` (lines 179, 244 and 248 only), `BulkSnapshot.cs` (line 28 only), and the baseline.

- [ ] Add the six markers from the rulings. Each is a real trailing comment.
- [ ] Lower the baseline for these files only: `ProfileReport.cs` to 15, `SaveBundle.cs` to 5, `Themes.cs` to 2,
  `BulkSnapshot.cs` to 1. Suite green. Commit `refactor(core-text): mark the transport tokens and agent-only reasons`.

### Task 3: The profile report and the personal-data notice

**Files:** `Transport/ProfileReport.cs`, `Transport/PersonalDataScan.cs`, resx, ledger, baseline. Tests: create
`tests/ModManager.Tests/Text/TransportReadsTheTableTests.cs`.

- [ ] Write the failing tests first, under `PseudoTable`, per branch:
  - Every `Headline` branch (Review Focus 2), with `Transport_FileCount` bracketed inside the bracketed head.
  - Every `DetailFor` item.
  - `MessageFor`.
  - Watch them fail.
- [ ] Add the keys from the inventory's ProfileReport and PersonalDataScan sections and the rulings: `Transport_FileCount`,
  `ProfileReport_NoGames`, `_Head`, `_HeadMade`, `_AllHere`, `_NoneHere`, `_SomeHere`, `_SomeWaiting`, `_DetailSaves`,
  `_DetailMods`, `_DetailSettings`, `_DetailNothing`, `_DetailNotHere`, `_DetailMissing`, and
  `PersonalData_SteamAccountId`. Use `CoreText.Plural` with count first and the real count.
- [ ] Keep the `"  ·  "`, `". "` → `" "` and `Human()` joins in code, with the bytes unchanged.
- [ ] Update the ledger, then the baseline: both files go to zero. Run the suite and the Release filter. Commit
  `refactor(core-text): the profile report reads the table`.

### Task 4: Restore, bundle, held backup, extract

**Files:** `Transport/ProfileRestore.cs`, `Transport/SaveBundle.cs`, `Transport/PendingRestore.cs`,
`Transport/SafeExtractPath.cs`, resx, ledger, baseline. Tests: extend `TransportReadsTheTableTests.cs`, and move the
exact-type asserts in `ProfileRestoreTests`, `SaveBundleTests`, `PendingRestoreTests` and `SafeExtractPathTests`.

- [ ] Write the failing tests first, under `PseudoTable`, per branch:
  - Every `Summary` branch, the skipped list included. The game id stays unbracketed and each reason is bracketed.
  - Each thrown sentence on `ex.Message`, then through `ErrorRemedy.Describe`, then `CoreTextLog.English(ex)` in
    English (Review Focus 3).
  - `PendingRestore.Describe` with each part.
  - Watch them fail.
- [ ] Convert the throws to `CoreInvalidOperationException`: ProfileRestore 2, SaveBundle 3, PendingRestore 2,
  SafeExtractPath 1. Move the 15 exact `Throws<InvalidOperationException>` to `ThrowsAny<InvalidOperationException>`.
  `ShareableBundleTests`' asserts stay exact, because the marker keeps `NotSupportedException`.
- [ ] Add the non-thrown keys from the inventory's sections: `ProfileRestore_*`, `PendingRestore_ModFiles`,
  `_SaveFiles`, `_Settings` (capitalised) and `_Both` ("{0} and {1}"). `ProfileRestore_Restored` takes
  `Transport_FileCount` from Task 3.
- [ ] Update the ledger, then the baseline: all four files go to zero. Run the suite and the Release filter. Commit
  `refactor(core-text): restore, bundle and held backup read the table`.

### Task 5: Themes, bulk snapshot, tool registry, archive reader

**Files:** `Themes.cs`, `BulkSnapshot.cs`, `Tools/ToolRegistry.cs`, `ArchiveReader.cs`,
`src/ModManager.App/ViewModels/MainViewModel.cs` (line 1301 only), resx, ledger, baseline. Tests: extend
`TransportReadsTheTableTests.cs`, move `ToolRegistryTests:77`, and add the source-scan test.

- [ ] Write the failing tests first:
  - `Themes_ContrastBelowFloor` bracketed under pseudo, with `1.0` under `de-DE` `CurrentCulture` (Review Focus 4).
  - `BulkSnapshot_Saved` bracketed, with the profile name unbracketed (Review Focus 5).
  - Both `ToolRegistry` throws under pseudo. The inner message goes through `CoreTextArg.MessageOf`, and
    `CoreTextLog.English` stays English.
  - Both `ArchiveReader` throws: the type is kept (`FileNotFoundException`, `IOException`), and `FileName` is set.
  - The source-scan test: in `src/ModManager.App/ViewModels/MainViewModel.cs`, the `catch` after `ToolRegistry.Load`
    is `catch (CoreInvalidDataException)`. Add the test to the Release exclusion list in this plan's docs task.
  - Watch them fail.
- [ ] Convert the sentences to keys: `Themes_ContrastBelowFloor` (with the ratio pre-formatted invariant),
  `BulkSnapshot_Saved`, `ToolRegistry_ReadFailed` and `_Malformed` (`CoreInvalidDataException`), and
  `ArchiveReader_EntryNotFound` and `_DestExists`.
- [ ] Make the App edit at MVM:1301. `ToolRegistryTests:77` moves to `ThrowsAny<CoreInvalidDataException>`.
- [ ] If `ModManager.App` is not running, build it: `dotnet build src/ModManager.App/ModManager.App.csproj
  -p:Platform=x64 --artifacts-path dist/l2app`. If it is running, do not build. Report that instead.
- [ ] Update the ledger, then the baseline: all four files go to zero. Run the suite and the Release filter. Commit
  `refactor(core-text): themes, snapshots, tools and archives read the table`.

### Task 6: Docs

- [ ] In the spec's *Order of work*, mark item 7c done with the fence count (147 in 31).
- [ ] Carry these to L6: the counted phrase `Transport_FileCount` spliced into two heads; the two clause keys for here
  and waiting; the keyed `Skipped` fragments and the `"; "` join; `PendingRestore.Describe` as a noun phrase finished
  by `StateStrip_BackupDetail` and by App sentences; the `ContrastReport` line after an App lead-in; `Human()`'s units;
  and the `"  ·  "` separator.
- [ ] Carry these to L3: "Profiles" inside `BulkSnapshot_Saved`, and the smoke scripts' English match.
- [ ] Add the inventory's bug list to the carry list, naming which are dashboard tasks.
- [ ] Add a PR 7c line to `docs/roadmap.md` with the fence count.
- [ ] In `.claude/rules/core-text.md`, add one line: "A sentence with two counts takes a plural family on the first
  and the second as a counted-phrase key (`Transport_FileCount`); record it as an L6 carry." Add this PR's App
  source-scan test to the Release exclusion list wherever the rule or the spec names that list.
- [ ] In `.claude/rules/camelcase-json-on-disk.md`, list the three persisted shapes it omits: `bundle.json`
  (`SaveBundleManifest`), the profile archive manifest (`ProfileArchiveManifest`) and `held.json`. Each line names
  its round-trip test, or says it has none.
- [ ] Suite green. Commit `docs(core-text): profiles and transport done`.

## Not taken

- App literals beside these flows (SD:150-158, 186, 189, 222, 300-302, 308-371, 396-538, 604-619; SVD:832-842, 952,
  1097-1100; MW:1993-2003, 2046; NTD:50-51; MVM:822-827): L3.
- Rewording to one count per sentence, fixing "1 save files" or the "are"/"is" agreement, or merging the three "not a
  626 backup" spellings: these are copy changes outside L2.
- A kind enum for `RestoreOutcome.Skipped`: outside L2.
- Built-in theme names ("Forge", "Obsidian"): L6 decides whether they translate.
