# L2 PR 8b: Browse, empty states, hints, library check, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence the browse button, the empty mod list, the NEEDS dialog, the hint bar, the library check and
the CurseForge refresh show a person comes from `CoreStrings.resx`, with the English byte-identical. Hint ids, guide
pages, kind tokens, fingerprints and the mod-only reasons nobody reads stay English.

**Architecture:** The PR 4 to 8a tools, unchanged: pins first, whole-sentence keys per branch, keyed stand-in
exceptions for thrown sentences (`ThrowsAny` moves), `// not-prose` for identity and for text nobody reads. Four things
are specific to 8b. `LibraryCopy.Possessive` builds English grammar in code, and it becomes whole-sentence keys per
form. `NoModLane` is thrown from a file outside the fence (`ModToggle.cs:101`), and an App field freezes it. CurseForge
throws `HttpRequestException`, which has no keyed stand-in yet. And one test written in PR 7a says "until PR 8", so
this PR updates it.

**Tech Stack:** .NET 10, C#, xUnit 2.9. Core, plus one line in `MainWindow.xaml.cs`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 8).
**Inventory:** `docs/superpowers/research/2026-12-14-l2-pr8-inventory.md`. It holds every row, class, pin and display
path. This plan names rows by file and line from it. Read its first section (how text reaches a person), its *What is
persisted*, and its *Plan inputs* before any task.

**Starting point:** the fence counts 51 segments in the 6 files: `SayWhatYouCanDo.cs` 19,
`LibraryCheck/LibraryChecker.cs` 13, `ModOnlyFolders.cs` 8, `LibraryCheck/LibraryCheckApply.cs` 5,
`FirstRunHints.cs` 5, `CurseForgeClient.cs` 1. The whole fence stands at 101 segments in 26 files. The end state is 50
segments in 20 files: all six reach zero.

## Rulings already made (from the inventory's open questions)

- **The possessive becomes whole-sentence keys (inventory ruling 1).** `LibraryCopy.Possessive` goes. A predicate
  `LibraryCopy.EndsInS(string name)` (true when the name ends in `s` or `S`) picks the key:
  `LibraryCheck_Moved` ("{0}'s folder is gone from {1}, but it is installed at {2}.") or `LibraryCheck_MovedS`
  ("{0}' folder is gone ..."), and `LibraryCheck_Missing` / `LibraryCheck_MissingS` the same way. English stays
  byte-identical. A translator gets whole sentences and may write both keys the same. `LibraryCopyTests`' theory moves
  to `EndsInS` with the same names.
- **The nameless framework gets three branch keys (inventory ruling 2).** `FrameworkOffer_TitleNameless`,
  `FrameworkOffer_MayNeedNameless` and `FrameworkOffer_NeedsNameless` hold today's text with "this framework" written
  in, the lowercase title start included. The named branch takes `FrameworkOffer_Title` ("{0} is not installed"),
  `FrameworkOffer_MayNeed` (`{0}` used twice) and `FrameworkOffer_Needs`. No noun phrase is spliced.
- **"None of your N mods" keeps its bytes (inventory ruling 3).** `ModList_NoneMarked_one` / `_other`, `{0}` the count
  and `{1}` the segment label. Both forms hold today's exact text, so "None of your 1 mods are marked MP." stays as it
  is. The fix is a filed dashboard task, a one-line table edit later.
- **Text with no reader is keyed anyway (inventory ruling 4).** The library check's quiet store-mismatch and relink
  sentences, the Undo "moved" refusal and the Undo `Ok` message. They are written for a person and sit on public
  records. Their pins call Core directly.
- **`ModOnlyFolders` takes 8 markers (inventory ruling 5).** No person or agent reads them.
  - `WhyModOnly` (lines 55, 56, 64): `// not-prose: a reason callers only test for null (RestorePointEngine, RestorePointRemainder)`.
  - Line 97 `"Data Files"`: `// not-prose: a folder name matched by value`.
  - `ModOnlyFlagProblem` (lines 111, 115, 118, 120): `// not-prose: read only by the manifest miner's curator report, which never ships`.
- **CurseForge gets a keyed stand-in (inventory ruling 6).** A new
  `public class CoreHttpRequestException(string textKey, object?[] textArgs, Exception? inner = null, HttpStatusCode? statusCode = null)
  : HttpRequestException(CoreText.Format(textKey, textArgs), inner, statusCode), ICoreText` in
  `src/ModManager.Core/Text/CoreHttpRequestException.cs`, after `CoreIOException.cs`. `CurseForgeClient.cs:52` throws
  `new CoreHttpRequestException("CurseForge_RequestFailed", [(int)res.StatusCode], statusCode: res.StatusCode)`. Value:
  "CurseForge request failed ({0})", with no period, as today: `ErrorRemedy`'s default arm adds it. It is still an
  `HttpRequestException`, so every `catch { }` on that path behaves the same. `CurseForgeClientTests:78` moves to
  `ThrowsAnyAsync<HttpRequestException>`. `CoreTextKeyTests`' `Thrown` pattern already matches `new Core\w*Exception("Key"`.
- **`NoModLane` (inventory ruling 9).** The const becomes `public static string NoModLane => CoreText.Get("ModList_NoModLane");`.
  `ModToggle.cs:101` throws `new CoreInvalidOperationException("ModList_NoModLane", [])`. `NoModLaneTests:43`
  `ThrowsAsync<InvalidOperationException>` moves to `ThrowsAnyAsync<InvalidOperationException>`. The App field at
  `MainWindow.xaml.cs:2490` becomes an expression-bodied property, `private static string NoModLaneDragCaption => ...;`,
  with the same expression, so it reads the table at drag time. The `Split('.')` stays and is an L3 carry. Under pseudo
  the caption reads `[The launcher doesn't turn mods on or off for this game yet.` with no closing bracket: that is
  expected, not a bug.
- **The three `const` labels become properties:** `ModBrowseRules.InAppLabel`, `ModBrowseRules.BrowserLabel`,
  `ModListEmptyState.NoModLane`. Grep found no `case`, attribute or default-parameter use.
- **`"MP"` and `"SP"` are data (inventory ruling 13).** `ModeLabel` keeps them, and they pass as `{0}` / `{1}`. L3 keys
  them together with the App's segment captions.
- **App surface names inside Core sentences stay English in the keys (inventory ruling 12):** "+ Game", "+ Add mods",
  "All" (empty states), "Settings" (browse), "Re-scan" (launch stale), "Game setup" (undo), "Start managing" and "Play
  vanilla" (hints). These join 8a's "Play vanilla" as L3 couplings.
- **The moved finding is two sentences.** The problem key, then `" "`, then `LibraryCheck_MovedBlocked` ("626 can't
  point it there yet: {0}"), with `{0}` the blocker sentences joined with `" "` in code. The fix is
  `LibraryCheck_MovedFix` ("Point it at {0}."), then `" "`, then `LibraryCheck_MovedData_one` / `_other` ("Its launcher
  data ({0} file) moves with it." / "... files ..."). The count stays `{0}` with no `N0`, as today. Record the blocker
  list and the two joins as L6 carries.
- **`RegistrationReadsTheTableTests.The_blocker_survives_inside_the_library_checks_English_head` changes by design.**
  It pins the head as unkeyed "until PR 8". Rename it `The_blocker_survives_inside_the_library_checks_head`. Its
  expectation becomes the bracketed head, then `" "`, then the bracketed `MovedBlocked` sentence holding the bracketed
  blocker. This is a pseudo expectation, not an English pin. `RegistrationEnglishPinsTests:527` stays green unchanged.
- **Hint ids, guide pages and URLs are identity** (`hintsSeen`, `AutomationProperties.ItemType`, `GuideLinks`). They do
  not change. Keys use the `Hint_` prefix.
- **Not taken: the `LaunchScan` label guard.** The inventory recommended a test that every internal launch option has
  a `TargetLabel`. `LaunchOptions` keeps its catalog in a private switch with no list to walk, so the guard would be a
  source scan for a hole that no option opens today. It goes to a dashboard task and the carry list.
- **Bugs the inventory noticed** were filed as dashboard tasks when 8a was planned: "1 mods", the lowercase nameless
  title, `BrowserLabel` with no App reader, and the App's "Wilds's". 8b keeps their bytes. The rest go to the docs
  task's carry list.

## Global Constraints

- Branch `feat/l2-pr8b-library-check` off `master` (`13d3a96e`). Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --artifacts-path dist/<name>`. `dist/` is gitignored. A
  `%TEMP%` artifacts path breaks the tests that walk the repo. Never kill `ModManager.Mcp` or `ModManager.App`. Never
  build the App while it runs.
- Release check per task: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path
  dist/<name>r --filter <filter>`. Leave out the tests that walk repo files: ledger, fence, golden, StoreSku,
  CoreTextKey, DesignLaw, `AdoptionReviewTextTests.Both_review_dialogs_read_the_one_spelling`, MasterShape,
  RegistryLock, `AppCatchesTheKeyedToolRegistryExceptionTests`, and this PR's App source-scan test.
- The English a person sees and the agent reads is **byte-identical**. A pin that goes red is a conversion bug, never
  a reason to edit the pin. The one pseudo expectation this PR edits by design is named in the rulings. Em-dashes are
  U+2014 (`SayWhatYouCanDo.cs:76`).
- Pins written before a conversion assert the English, and the exception type only as its base (`IsAssignableFrom`,
  `ThrowsAny`). A new key form gets an English pin proven against the old code: swap the old file in with
  `git show 13d3a96e:<file> > <file>`, run the pin, then `git checkout <file>`.
- Follow `.claude/rules/core-text.md`:
  - Keys are `<Surface>_<Thing>`. A value has no leading or trailing spaces.
  - Each branch gets a whole-sentence key, with the key literal inside the CoreText call (if/else around whole calls).
  - Separators joined in code stay in code (`" "`).
  - Plurals go through `CoreText.Plural`, count first, with the real count.
  - A thrown sentence uses the keyed stand-in, and exact-type asserts move to `ThrowsAny<Base>`.
  - One ledger header per key, the bare file name (`# SayWhatYouCanDo.cs`), as the file already does. Where a sentence
    is spliced in code, or a plural family's singular has no `{0}`, pin both forms instead of a ledger line.
- Surfaces: `ModBrowse_`, `ModList_`, `FrameworkOffer_`, `Hint_`, `CurseForge_`, `LibraryCheck_`.
- A `const string` that becomes keyed becomes `public static string X => CoreText.Get("Key");`.
- Pseudo assertions are whole-string `Assert.Equal`.
- Lower the prose baseline in the same commit as each change. Run that one command with `MMB_UPDATE_BASELINE=1`, then
  read the diff. Only the task's files move, and only down.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A toggle, a drop and an agent intake on a game with no mod lane, on a German Windows.** Expected: the status line
   and the empty panel are bracketed under pseudo. `CoreTextLog.English` of the toggle's throw is English. The agent's
   intake refusal `detail` and dry-run `blocked` are English. Every existing `catch (InvalidOperationException)` still
   fires. The drag caption reads the table when the drag happens, not when `MainWindow` first loads. Pinned in Tasks 1
   and 3.
2. **A moved game, with a name ending in s and one without, with 0, 1 and 2 data files, and blocked.** Expected:
   today's English exactly ("ELDEN RING's", "Monster Hunter Wilds'", "1 file", "2 files"). Under pseudo, each sentence
   is bracketed whole, and the blocker is bracketed inside the blocked sentence. Pinned in Tasks 1 and 5.
3. **The empty list filtered to MP with 1 mod, and with 27.** Expected: "None of your 1 mods are marked MP. Switch the
   loadout back to All to see them." byte for byte (the bug is kept), and the 27 form. Pinned in Tasks 1 and 3.
4. **The NEEDS dialog for a framework with a blank name, soft and hard.** Expected: "this framework is not installed"
   with its lowercase start, and both consequences with "this framework" in place. Each bracketed whole under pseudo.
   Pinned in Tasks 1 and 3.
5. **A CurseForge refresh that gets a 403.** Expected: `ErrorRemedy.Describe` is bracketed under pseudo and holds
   "403". `ErrorRemedy.DescribeEnglish` and `CoreTextLog.English` are English. The exception is still an
   `HttpRequestException`. Pinned in Tasks 1 and 4.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/LibraryHomeEnglishPinsTests.cs`; extend
`tests/ModManager.Tests/Text/SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Whole-string `Assert.Equal` pins through the production entry points, one test per branch, for every row in the
  inventory's *English pins needed* for 8b:
  - `ModBrowseRules.For`: all three details and both labels.
  - `ModListEmptyState.MessageFor`: every branch, including MP with `totalRows` 1 and 27, SP, a search with a mode, and
    a search alone (Review Focus 3).
  - `ModToggle.SetEnabledAsync` on a no-lane game (the `NoModLaneTests` fixture): the message whole, with the type
    asserted as `InvalidOperationException` through `ThrowsAnyAsync`.
  - `FrameworkOfferRules.For`: soft and hard, named and nameless, with and without a URL. Assert the title,
    consequence and both labels (Review Focus 4).
  - `LibraryChecker.Find`: every `Problem` and `Fix`. That covers the store mismatch, the relink, a stale launch, and a
    move with an s-name and without, with `FileCount` 0, 1 and 2, and blocked. It also covers missing with both name
    shapes. Reuse the fixtures in `LibraryCheckFindTests`, `LibraryCheckDiskKindsTests` and
    `RegistrationReadsTheTableTests` (Review Focus 2).
  - `LibraryCheckApply.Undo`: all five messages, by direct call (the `LibraryCheckApplyTests` fixtures).
  - `CurseForgeClient`: the message whole for a 403, and once through `ErrorRemedy.Describe` (Review Focus 5).
- [ ] Stays-English pins under `PseudoTable` + `UiCultureScope("de-DE")`, which pass before and after:
  - `ModOnlyFolders.WhyModOnly`'s three reasons and `ModOnlyFlagProblem`'s four, through the fixtures in
    `SafeClearAllowlistTests:192` and `SafeClearRound6Tests:346, 405`.
  - `FirstRunHints`: each hint's `Id` and `GuidePage` are unchanged.
- [ ] Agent pins, following the file's pattern (`PseudoTable` + `UiCultureScope("de-DE")` + `McpCulture.Pin()`,
  `[Collection("McpDataRoot")]`): the intake refusal `detail` and the dry run's `blocked` on a no-lane game are the
  English sentence. Reuse the `IntakeToolsTests:391` fixture.
- [ ] Prove each group can fail: change one expected character, watch the test go red, then restore it. Commit
  `test(core-text): pin the browse, empty state, hint and library check sentences`.

### Task 2: Mark the mod-only reasons

**Files:** `ModOnlyFolders.cs` (lines 55, 56, 64, 97, 111, 115, 118, 120 only), and the baseline.

- [ ] Add the eight markers from the rulings. Each is a real trailing comment on the literal's line.
- [ ] Lower the baseline: `ModOnlyFolders.cs` goes to zero. Suite green. Commit
  `refactor(core-text): mark the mod-only reasons nobody reads`.

### Task 3: The browse door, the empty list and the NEEDS dialog

**Files:** `SayWhatYouCanDo.cs`, `ModToggle.cs` (line 101 only), `src/ModManager.App/MainWindow.xaml.cs` (line 2490
only), resx, ledger, baseline. Tests: create `tests/ModManager.Tests/Text/LibraryHomeReadsTheTableTests.cs`; move
`NoModLaneTests:43`; add the source-scan test.

- [ ] Write the failing tests first, under `PseudoTable`, per branch:
  - Every `ModBrowseRules.For` branch and both labels.
  - Every `MessageFor` branch, `NoModLane` included. MP and SP stay unbracketed inside.
  - Every `FrameworkOfferRules.For` branch, named and nameless.
  - The toggle throw on a no-lane game: `Message` bracketed, `CoreTextLog.English` English, `TextKey` is
    `ModList_NoModLane` (Review Focus 1).
  - The source-scan test `AppReadsTheNoModLaneCaptionWhenShown`: in `src/ModManager.App/MainWindow.xaml.cs`,
    `NoModLaneDragCaption` is declared with `=>` and is not a `static readonly` field.
  - Watch them fail.
- [ ] Add the keys from the inventory's SayWhatYouCanDo section and the rulings: `ModBrowse_InAppLabel`,
  `_BrowserLabel`, `_SignIn`, `_NeedsPlugin`, `_Available`; `ModList_NoModLane`, `_NoGame`, `_NoMods`,
  `_NoMatchInMode`, `_NoMatch`, `_NoneMarked_one`/`_other`, `_NothingToShow`; `FrameworkOffer_Title`, `_MayNeed`,
  `_Needs`, `_TitleNameless`, `_MayNeedNameless`, `_NeedsNameless`, `_InstallLabel`, `_GetLabel`.
- [ ] Make the throw edit at `ModToggle.cs:101`, the App edit at `MainWindow.xaml.cs:2490`, and the
  `NoModLaneTests:43` move.
- [ ] If `ModManager.App` is not running, build it: `dotnet build src/ModManager.App/ModManager.App.csproj
  -p:Platform=x64 --artifacts-path dist/l2app`. If it is running, do not build. Report that instead.
- [ ] Update the ledger, then the baseline: `SayWhatYouCanDo.cs` goes to zero. Run the suite and the Release filter.
  Commit `refactor(core-text): the browse door, empty list and NEEDS dialog read the table`.

### Task 4: Hints and the CurseForge failure

**Files:** `FirstRunHints.cs`, `CurseForgeClient.cs`, create `src/ModManager.Core/Text/CoreHttpRequestException.cs`,
resx, ledger, baseline. Tests: extend `LibraryHomeReadsTheTableTests.cs`; move `CurseForgeClientTests:78`.

- [ ] Write the failing tests first, under `PseudoTable`:
  - Every hint, bracketed, with the loader name unbracketed. `Id` and `GuidePage` are unchanged.
  - The CurseForge 403: `Message` bracketed with "403" inside, `TextKey` `CurseForge_RequestFailed`, `StatusCode`
    403, `ErrorRemedy.Describe` bracketed, `ErrorRemedy.DescribeEnglish` and `CoreTextLog.English` English, and
    assignable to `HttpRequestException` (Review Focus 5).
  - Watch them fail.
- [ ] Add `Hint_LibraryFoundGames`, `Hint_BanRiskAsks`, `Hint_BanRiskOffline`, `Hint_Loader`, `Hint_FirstEnable` and
  `CurseForge_RequestFailed`. Add `CoreHttpRequestException` per the ruling, and throw it at `CurseForgeClient.cs:52`.
  `CurseForgeClientTests:78` moves to `ThrowsAnyAsync<HttpRequestException>`.
- [ ] `FirstRunHintsTests` stays green unchanged.
- [ ] Update the ledger, then the baseline: `FirstRunHints.cs` and `CurseForgeClient.cs` go to zero. Run the suite and
  the Release filter. Commit `refactor(core-text): hints and the CurseForge failure read the table`.

### Task 5: The library check

**Files:** `LibraryCheck/LibraryChecker.cs`, `LibraryCheck/LibraryCheckApply.cs`, `LibraryCheck/LibraryCopy.cs`, resx,
ledger, baseline. Tests: extend `LibraryHomeReadsTheTableTests.cs`; move `LibraryCopyTests` to `EndsInS`; update
`RegistrationReadsTheTableTests` per the ruling.

- [ ] Write the failing tests first, under `PseudoTable`, per branch:
  - Every `Problem` and `Fix` from Task 1's library-check list. Game names, paths and ids stay unbracketed. In the
    blocked move, the blocker sits bracketed inside the bracketed `MovedBlocked` sentence (Review Focus 2).
  - All five Undo messages.
  - `LibraryCopy.EndsInS` with the theory's names.
  - The renamed `RegistrationReadsTheTableTests` test with its new expectation.
  - Watch them fail.
- [ ] Add the keys: `LibraryCheck_StoreMismatch`, `_StoreMismatchFix`, `_Relink`, `_RelinkFix`, `_LaunchStale`,
  `_LaunchStaleFix`, `_Moved`, `_MovedS`, `_MovedBlocked`, `_MovedFix`, `_MovedData_one`/`_other`, `_Missing`,
  `_MissingS`; `LibraryCheck_UndoNoRecord`, `_UndoMovedRefused`, `_UndoGameGone`, `_UndoChangedSince`, `_UndoDone`.
  Replace `Possessive` with `EndsInS`.
- [ ] Fingerprints, kind tokens and `BackupPrefix` do not change. Assert in one test that a finding's `Fingerprint` is
  the same under `PseudoTable` as under the invariant table.
- [ ] `LibraryCheckFindTests`, `LibraryCheckDiskKindsTests`, `LibraryCheckApplyTests` and
  `RegistrationEnglishPinsTests` stay green unchanged.
- [ ] Update the ledger, then the baseline: `LibraryChecker.cs` and `LibraryCheckApply.cs` go to zero. Report the fence
  total (expected 50 segments in 20 files). Run the suite and the Release filter. Commit
  `refactor(core-text): the library check reads the table`.

### Task 6: Docs

- [ ] In the spec's *Order of work*, under item 8 after the 8a entry, mark 8b done with the fence count (50 in 20).
  Item 8 is then done; what remains of the baseline is the closing sweep.
- [ ] Carry these to L6: the blocker sentences joined after "626 can't point it there yet:", the moved problem and fix
  joined with `" "`, the two possessive keys per sentence chosen by `EndsInS`, and the unreachable "1 mods" form.
- [ ] Carry these to L3: the App names inside Core keys ("+ Game", "+ Add mods", "All", "Settings", "Re-scan", "Game
  setup", "Start managing", "Play vanilla"); `"MP"` / `"SP"`, to key with the App's segment captions; the drag
  caption's `Split('.')`; and `BrowserLabel`, which has no App reader.
- [ ] Add the inventory's 8b bug list to the carry list, naming which are dashboard tasks, and add the `LaunchScan`
  `?? opt.Title` fallback with its dashboard task.
- [ ] Add a PR 8b line to `docs/roadmap.md` with the fence count.
- [ ] In `.claude/rules/core-text.md`, add `CoreHttpRequestException` to the list of keyed stand-ins, and add this PR's
  App source-scan test to the Release exclusion list wherever the rule or the spec names that list.
- [ ] Suite green. Commit `docs(core-text): browse, hints and library check done`.

## Not taken

- App literals beside these flows (MWX:219, 223; MW:1013, 1052; LCS:128-160; LVM:384-405; LCD:129-133; MVM:1285): L3.
- Fixing "1 mods", the lowercase nameless title, the App's possessive or `BrowserLabel`'s missing reader: copy or App
  changes, filed as dashboard tasks.
- Turning `WhyModOnly` into a `bool`: outside L2.
- The `LaunchScan` label guard: see the rulings.
- The closing sweep (50 segments in 20 files after this PR): its own PR.
