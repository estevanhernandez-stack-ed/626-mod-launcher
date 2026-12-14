# L2 PR 8a: Mod rows, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence a mod row says comes from `CoreStrings.resx`, with the English byte-identical. That covers
the "also in" line and its tooltip, the leftover status line, a library row's description, a loose row's "Detected:"
line, and the unrestorable row. The refusal a row's switch and uninstall give for a game file comes from the table
too. Row names, tokens and the Starfield regex stay English.

**Architecture:** The PR 4 to 7c tools, unchanged: pins first, whole-sentence keys per branch, `// not-prose` for
identity. Two things are specific to 8a. `ModTreesText` builds two sentences from a spliced lead (`Lead()`), and they
become branch keys. `BaseGameFileException` is sealed and caught by name, so it becomes `ICoreText` in place, after the
`OlderBuildOriginalException` reference. No App edit.

**Tech Stack:** .NET 10, C#, xUnit 2.9. Core only.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 8).
**Inventory:** `docs/superpowers/research/2026-12-14-l2-pr8-inventory.md`. It holds every row, class, pin and display
path for both 8a and 8b. This plan names rows by file and line from it. Read its first section (how text reaches a
person), its *What is persisted*, and its *Plan inputs* before any task.

**Starting point:** the fence counts 46 segments in the 5 files: `ModTreesText.cs` 24, `ModListing.cs` 12,
`LooseMods/LooseModScan.cs` 4, `LooseMods/LooseRootListing.cs` 3, `BaseGameFiles.cs` 3. The whole fence stands at 147
segments in 31 files. The end state is 101 segments in 26 files: all five reach zero. `DirectInjectListing.cs` is
already at zero and takes one hand conversion (`"Detected: "`).

## Rulings already made (from the inventory's open questions)

- **PR 8 splits in two.** 8a (this plan) is the mod rows: 46 segments, 44 to convert, 2 markers, about 30 key names
  and 33 resx entries. 8b is the browse door, the empty states, the hints and the library check: 51 segments. No key
  crosses the seam. 8a goes first because it is the best-pinned half, and it has one structural change.
- **`ModTreesText.Lead()` goes (inventory ruling 1 for 8a's shape).** "Files in X" and "Some files in X" become
  branch keys: `ModTrees_CantTellAll` / `ModTrees_CantTellSome`, and the plural families `ModTrees_OwnedAll` /
  `ModTrees_OwnedSome` (`_one` "... manages that folder.", `_other` "... manages those folders."). The plural takes
  the real folder count as `{0}`, which the text never shows, and the list as `{1}`. These four keys cannot be
  ledgered, because the source sentence is spliced. MTTT and MTRT already pin every form whole in English.
- **`EndSentence` and the `", "` and `" "` joins stay in code (inventory ruling 8).** Record them as L6 carries: a
  full stop added in code, and a list separator. Under `PseudoTable`, the held-plus-still-on line reads
  `[Also turned off in X]. [Files in Y are still on.]`. That is the expected pseudo text, not a bug.
- **A library row's head and tail are two whole sentences**, joined with `" "` in code: `ModListing_LibraryHead`, then
  one tail key per branch. This is legitimate (two sentences, not a fragment).
- **The in-use count with a fixed plural (inventory ruling 3).** `ModListing_LibraryInUse_one` / `_other`, `{0}` the
  count, `{1}` the list. Both forms hold today's exact text. The count is always 2 or more there, because 1 is its own
  branch (`ModListing_LibraryInUseOne`). So `_one` is unreachable in English, and L6 gets the slot.
- **`" (ASI loader)"` is a marker (inventory ruling 7).** The suffix is part of the row name. The name is the row key,
  the holding folder, the `__626mod.json` `name`, and the agent's `modName`. Marker:
  `// not-prose: part of the row name, persisted as the holding folder and matched by the agent`.
- **The Starfield regex (BaseGameFiles:46) is a marker:** `// not-prose: a regex`.
- **`"Detected: "` is one shared key (inventory ruling 11).** `ModRow_Detected` ("Detected: {0}") replaces both sites,
  `LooseRootListing.cs:136` and `DirectInjectListing.cs:85`, so the two lanes cannot drift. The evidence is a
  lowercase noun phrase spliced into it. Record that as an L6 carry. Nothing matches the "Detected:" prefix:
  `Metadata.cs:70` keeps the description when no meta entry exists, and it never reads the text.
- **`BaseGameFileException` becomes `ICoreText` in place (inventory ruling 10).** A private `CoreTextParts`, after
  `OlderBuildOriginalException.cs`. The `(string file, bool remove)` constructor and the `File` property stay. It stays
  sealed, and stays an `InvalidOperationException`. `TurnOffRefusal` and `RemoveRefusal` return
  `CoreText.Format(...)` with the two keys. `PaksRootGuardTests`' exact `Throws<BaseGameFileException>` stays exact: a
  sealed type caught by its own name keeps its type. The rule's `Thrown` pattern needs no change, because the helpers
  call `CoreText.Format` with the key literal.
- **`ModUninstall.cs:92` passes the key.** `new(UninstallBlock.GameFile, BaseGameFiles.RemoveRefusal(file),
  "BaseGameFiles_RemoveRefused", [file])`, so `UninstallRefusal.EnglishMessage` stays English for the agent's
  uninstall audit (GWT:197).
- **The agent's `set_mod_enabled` refusal (WT:81) keeps `e.Message`** while the Task 1 agent pin stays green.
  `McpCulture.Pin` keeps the agent invariant. If that pin goes red after Task 5, change WT:81 to `e.EnglishMessage`,
  ledger the ruling, and say so in the report.
- **App surface names inside Core sentences stay English in the keys:** "Play vanilla" (`ModListing_LibraryInUseOne`,
  `_LibraryInUse`, `_LibraryUnknown`). This joins 7b's "Play" and 7c's "Profiles" as an L3 coupling.
- **Two copies of the base-file refusal.** `ModRowViewModel.cs:31` has its own App sentence without the period, and
  `scripts/smoke-run.ps1:1569` matches that App copy. 8a does not touch it. L3 keys MRVM:31 as a name.
- **Bugs the inventory noticed** are filed as dashboard tasks at planning time, or go to the docs task's carry list.
  8a leaves them alone.

## Global Constraints

- Branch `feat/l2-pr8-mod-rows` off `master` (`9a6fd14e`). Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --artifacts-path dist/<name>`. `dist/` is gitignored. A
  `%TEMP%` artifacts path breaks the tests that walk the repo. Never kill `ModManager.Mcp` or `ModManager.App`.
- Release check per task: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path
  dist/<name>r --filter <filter>`. Leave out the tests that walk repo files: ledger, fence, golden, StoreSku,
  CoreTextKey, DesignLaw, `AdoptionReviewTextTests.Both_review_dialogs_read_the_one_spelling`, MasterShape,
  RegistryLock, and `AppCatchesTheKeyedToolRegistryExceptionTests`.
- The English a person sees and the agent reads is **byte-identical**. A pin that goes red is a conversion bug, never
  a reason to edit the pin. The em-dash and hyphen-minus differences are part of the bytes: every em-dash in
  `ModListing.cs`, `LooseModScan.cs:59` and `LooseRootListing.cs:119` is U+2014.
- Pins written before a conversion assert the English, and the exception type only as its base (`IsAssignableFrom`,
  `ThrowsAny`). A new key form gets an English pin proven against the old code: swap the old file in with
  `git show 9a6fd14e:<file> > <file>`, run the pin, then `git checkout <file>`.
- Follow `.claude/rules/core-text.md`:
  - Keys are `<Surface>_<Thing>`. A value has no leading or trailing spaces.
  - Each branch gets a whole-sentence key, with the key literal inside the CoreText call (if/else around whole calls).
  - Separators joined in code stay in code (`", "`, `" "`, the `"."` in `EndSentence`).
  - Plurals go through `CoreText.Plural`, count first, with the real count.
  - One ledger header per key. Where a sentence is spliced in code, or a plural family's singular has no `{0}`, pin
    both forms instead of a ledger line.
- Surfaces: `ModTrees_`, `ModListing_`, `LooseScan_`, `LooseRoot_`, `ModRow_`, `BaseGameFiles_`.
- A `const string` that becomes keyed becomes `public static string X => CoreText.Get("Key");`. The six
  `ModTreesText` tooltip consts have no reader outside their file (checked at `9a6fd14e`).
- Pseudo assertions are whole-string `Assert.Equal`.
- Lower the prose baseline in the same commit as each change. Run that one command with `MMB_UPDATE_BASELINE=1`, then
  read the diff. Only the task's files move, and only down.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A game-file refusal on a German Windows.** Turning off or uninstalling `Skyrim.esm`. Expected: the sentence is
   bracketed under pseudo on screen (`ErrorRemedy.Describe`). It is English in `ErrorRemedy.DescribeEnglish`,
   `CoreTextLog.English`, `UninstallRefusal.EnglishMessage`, the agent's `set_mod_enabled` `detail`, and the agent's
   `uninstall_mod` refusal. Pinned in Tasks 1 and 5.
2. **A row with files held off and files still on.** Expected: today's English exactly, and under pseudo
   `[Also turned off in X]. [Files in Y are still on.]` with the tooltip's two sentences bracketed apart. The same goes
   for `WithHeldLeftover` after a line. Pinned in Task 3.
3. **Folders another tool owns, 1 and 2 of them, with and without a moving tree.** Expected: "that folder" at 1,
   "those folders" at 2, and "Some files in" only when a named tree also moves. Each bracketed whole under pseudo.
   Pinned in Task 3.
4. **A library row with 1 and with 3 mods on, idle with 1 and with 2 dependents, and unknown.** Expected: today's
   English whole, the list in the mods' order with `", "`. Under pseudo, `[head] [tail]`, with the mod names
   unbracketed. Pinned in Tasks 1 and 4.
5. **A loose root with `version.dll` identified as a loader.** Expected: the row name stays `version (ASI loader)`
   under pseudo, so the agent's `list_mods` finds it by that name. The description reads
   `[Detected: [<loader label> — a loader in the game root]]`. Pinned in Tasks 1, 2 and 4.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/ModRowsEnglishPinsTests.cs`; extend
`tests/ModManager.Tests/Text/SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Whole-string `Assert.Equal` pins through the production entry points, one test per branch, for every row in the
  inventory's *English pins needed* for 8a:
  - `ModListing.Resolve` on the `LibraryRowStateTests` fixtures (copy their setup): a library row in use by 1 mod,
    in use by 3, idle with 1 dependent, idle with 2, and unknown. Each asserts the whole `Description`.
  - `LooseModScan`: a loose-extension row's evidence, and an identified loader's evidence (the proxy phrase is
    already pinned at LRTT:231).
  - The whole `Description` ("Detected: ...") on a loose root row, and on a direct-inject row.
  - The unrestorable row's whole `Description`, with the holding folder path.
- [ ] Stays-English pins under `PseudoTable` + `UiCultureScope("de-DE")`. These pass before and after the conversion:
  - The ASI loader row's `Name` is `"version (ASI loader)"` (LRTT:211's fixture).
  - `CoreTextLog.English` and `ErrorRemedy.DescribeEnglish` of a `BaseGameFileException` constructed **inside** the
    scope, both `remove` values, return the English sentence. `PatchDayErrorStaysEnglishTests` builds its exceptions
    outside any scope, so it does not prove this.
  - `ModUninstall.Refusal(...)` for a base row: `EnglishMessage` is the English sentence.
- [ ] Agent pins, following the file's existing pattern (`PseudoTable` + `UiCultureScope("de-DE")` +
  `McpCulture.Pin()`, `[Collection("McpDataRoot")]`): `set_mod_enabled` turning off a base file returns the English
  `detail`, and `uninstall_mod` on a base file returns the English refusal. Reuse the fixtures in
  `BaseGameFilesToggleTests` (BGTT:333) and `BaseGameFilesTests` (BGFT:270).
- [ ] Prove each group can fail: change one expected character, watch the test go red, then restore it. Commit
  `test(core-text): pin the mod row sentences`.

### Task 2: Mark the row name and the regex

**Files:** `LooseMods/LooseModScan.cs` (line 61 only), `BaseGameFiles.cs` (line 46 only), and the baseline.

- [ ] Add the two markers from the rulings. Each is a real trailing comment on the literal's line.
- [ ] Lower the baseline for these files only: `LooseModScan.cs` to 3, `BaseGameFiles.cs` to 2. Suite green. Commit
  `refactor(core-text): mark the loader row name and the Starfield regex`.

### Task 3: The "also in" line, its tooltip and the leftover status

**Files:** `ModTreesText.cs`, `src/ModManager.Core/Text/CoreStrings.resx`, ledger, baseline. Tests: create
`tests/ModManager.Tests/Text/ModRowsReadTheTableTests.cs`.

- [ ] Write the failing tests first, under `PseudoTable`, per branch. Call `ModTreesText.For`, `WithHeldLeftover` and
  `LeftoverStatus` with the inputs MTTT and MTRT already use:
  - Every line branch: also off, also has, held in, couldn't read, still on, and held plus still on (Review Focus 2).
  - Every tooltip: the six former consts, the still-on detail, can't-tell all and some, owned all and some at 1 and at
    2 folders (Review Focus 3).
  - `WithHeldLeftover` on an empty line and after a line.
  - Both `LeftoverStatus` branches, with the mod name and the path unbracketed.
  - Watch them fail.
- [ ] Add the 18 key names (20 resx entries) from the inventory's ModTreesText section: `ModTrees_MovingTip`,
  `_OffTip`, `_RowNotMovedTip`, `_StillOnTip`, `_UnknownHeldTip`, `_UnreadableHeldTip`, `_AlsoOff`, `_AlsoHas`,
  `_HeldIn` (used at lines 44 and 78), `_CouldntRead`, `_StillOnLine`, `_StillOnDetail`, `_LeftoverHeld`,
  `_LeftoverUnreadable`, `_CantTellAll`, `_CantTellSome`, `_OwnedAll_one`/`_other`, `_OwnedSome_one`/`_other`. The
  six consts become properties. `Lead()` goes. `EndSentence` and the joins stay.
- [ ] MTTT, MTRT and NATT:577 stay green unchanged.
- [ ] Update the ledger for every key whose English is one literal in the source. Then lower the baseline:
  `ModTreesText.cs` goes to zero. Run the suite and the Release filter. Commit
  `refactor(core-text): the also-in line and its tooltip read the table`.

### Task 4: Library rows, loose rows, "Detected:"

**Files:** `ModListing.cs`, `LooseMods/LooseModScan.cs`, `LooseMods/LooseRootListing.cs`, `DirectInjectListing.cs`
(line 85 only), resx, ledger, baseline. Tests: extend `ModRowsReadTheTableTests.cs`.

- [ ] Write the failing tests first, under `PseudoTable`, per branch:
  - The five library-row cases from Task 1 (Review Focus 4): `[head] [tail]`, mod names unbracketed.
  - Each evidence phrase inside `ModRow_Detected`, on a loose row and on a direct-inject row (Review Focus 5).
  - The unrestorable description, the path unbracketed.
  - Watch them fail.
- [ ] Add the keys: `ModListing_LibraryHead`, `_LibraryInUseOne`, `_LibraryInUse_one`/`_other` (both today's text),
  `_LibraryIdle`, `_LibraryUnknown`; `LooseScan_EvidenceLoose`, `_EvidenceIdentified`, `_EvidenceProxy`;
  `LooseRoot_Unrestorable`; `ModRow_Detected`. The `", "` joins and `Names()` stay in code. `"library"` and
  `"unrestorable"` are `Mod.Class` tokens and stay as they are.
- [ ] Update the ledger, then the baseline: `ModListing.cs`, `LooseModScan.cs` and `LooseRootListing.cs` go to zero.
  Run the suite and the Release filter. Commit `refactor(core-text): library and loose rows read the table`.

### Task 5: The game-file refusal

**Files:** `BaseGameFiles.cs`, `ModUninstall.cs` (line 92 only), resx, ledger, baseline. Tests: extend
`ModRowsReadTheTableTests.cs`.

- [ ] Write the failing tests first, under `PseudoTable` + `UiCultureScope("de-DE")`, for both `remove` values:
  - `TurnOffRefusal` / `RemoveRefusal` are bracketed.
  - A `BaseGameFileException` built in the scope: `Message` bracketed, `TextKey` is the key, `EnglishMessage` English,
    `ErrorRemedy.Describe` bracketed, `ErrorRemedy.DescribeEnglish` English.
  - `ModUninstall.Refusal` on a base row: `Message` bracketed, `EnglishMessage` English, `TextKey` is
    `BaseGameFiles_RemoveRefused`.
  - Watch them fail.
- [ ] Add `BaseGameFiles_TurnOffRefused` and `BaseGameFiles_RemoveRefused`. Make `BaseGameFileException` `ICoreText`
  in place, per the ruling. Pass the key and `[file]` at `ModUninstall.cs:92`.
- [ ] Task 1's pins stay green, the agent pins included (see the WT:81 ruling). `PaksRootGuardTests`' exact asserts
  stay exact.
- [ ] Update the ledger, then the baseline: `BaseGameFiles.cs` goes to zero. Run the suite and the Release filter.
  Commit `refactor(core-text): the game-file refusal reads the table`.

### Task 6: Docs

- [ ] In the spec's *Order of work*, mark item 8a done with the fence count (101 in 26). Note that 8b follows.
- [ ] Carry these to L6: `EndSentence`'s full stop and the `", "` list joins in `ModTreesText`; the library row's
  head and tail joined with `" "`; the evidence noun phrase spliced into `ModRow_Detected`; and the unreachable
  `ModListing_LibraryInUse_one`.
- [ ] Carry these to L3: "Play vanilla" inside the library-row keys, and the App's own base-file sentence at MRVM:31
  that `smoke-run.ps1:1569` matches.
- [ ] Add the inventory's 8a bug list to the carry list, naming which are dashboard tasks.
- [ ] Add a PR 8a line to `docs/roadmap.md` with the fence count.
- [ ] Suite green. Commit `docs(core-text): mod rows done`.

## Not taken

- 8b's files: `SayWhatYouCanDo.cs`, `LibraryCheck/LibraryChecker.cs`, `LibraryCheck/LibraryCheckApply.cs`,
  `FirstRunHints.cs`, `ModOnlyFolders.cs`, `CurseForgeClient.cs`. Its rulings (the possessive, the nameless framework,
  text with no reader, the CurseForge stand-in, the `NoModLane` throw and the App's static caption, the `LaunchScan`
  label guard) wait for the 8b plan.
- App literals beside these flows (MRVM:31-36, MRVM:150, MVM:1285): L3.
- A key with a period for each line that can be followed by another sentence: one character, doubled keys. L6.
- Fixing the App's base-file copy or the smoke script's match: L3.
