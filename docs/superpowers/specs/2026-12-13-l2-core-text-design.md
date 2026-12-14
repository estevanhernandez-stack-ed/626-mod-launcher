# L2: Core's sentences go through a resource table

> Roadmap item L2 (`docs/roadmap.md`, "Now: localize the app's UI"). Written 2026-12-13 from a source survey of
> `src/ModManager.Core` (every prose literal read, every consumer grepped in the App and the agent tool), not from the
> roadmap's estimate. Builds on the L1 spike (`docs/superpowers/research/2026-12-13-l1-localization-spike.md`) and
> RoRoRo's Core string boundary (`ROROROblox/docs/superpowers/specs/2026-09-05-core-string-boundary-design.md`).
> Status: draft for Este's review.

## The problem

Core writes about 380 distinct English sentences a person reads, in 88 files. Core is the layer the App and the agent
tool share, so none of it can be translated where it is written today, and the App cannot translate what it receives:
by then it is a finished English sentence.

## What the survey found, and why it changes the roadmap's shape

The roadmap said "Core returns a kind and its data; one App-side catalog turns each kind into a resource key", which
is RoRoRo's move. Three facts from the survey argue against copying it whole:

1. **Every Core string the agent tool reads is also UI copy.** `ErrorRemedy.Describe` (81 App call sites, 4 in the
   agent tool), `KnownGoodChange.Describe`, `BrokenModLogs.Summary`, `GameShape.Notes`, `DropRouter`'s problems,
   `ModUninstall.Refusal` and `.Preview`, `SaveModFlow`'s verdicts. The agent tool references Core only, never the
   App, and stays English (ruling D). Kind-plus-data with an App catalog therefore needs a **second English renderer
   inside the agent tool** for every shared surface: two copies of the same sentences that drift apart.
2. **About 107 thrown exception messages are UI copy.** `throw new X("Couldn't turn ... off ...")` in DirectInject,
   SaveManager, FrameworkInstaller, Ue4ssLuaInstaller, ModUninstall, Scanner and others reach the person verbatim:
   `ErrorRemedy` passes `e.Message` through, and the App shows `ex.Message` directly in about 31 places. RoRoRo's
   "exception messages stay English" policy would leave English in the middle of a German UI. Kind-plus-data would
   mean a typed exception hierarchy across 31 files.
3. **Core can reach a resource table without losing purity.** RoRoRo's spec assumed Core "can never reach a resource
   system". That holds for WinUI's `.resw`, not for .NET's own `.resx` + `ResourceManager`, which is plain BCL, runs
   headless, and passes `CorePurityTests` untouched.

## The rule

**Core never puts an English literal in a sentence a person reads. It asks `CoreText` for it, by key, with the data
as arguments.** The English lives once, in `src/ModManager.Core/Text/CoreStrings.resx`; translations land later as
satellite files (`CoreStrings.de.resx`, …) in L6. Which language comes back is the process's `CurrentUICulture`:

- **The App** sets it from the language setting in `Program.Main` (L3), so Core's sentences arrive in the user's
  language, exceptions included, with no App-side catalog to keep in step.
- **The agent tool** pins `CultureInfo.InvariantCulture` at startup, so it gets the neutral `.resx`: English, the same
  English the UI shows, from the same file. Ruling D holds with one line of code and no second renderer.
- **Tests** pin the invariant culture in a module initializer, so every existing English pin keeps passing on any
  machine, whatever its language.

Kinds that already exist stay and keep their job (routing, ids, harness keys): `GameStateChip.Id`, `PatchDayAction`,
`UninstallBlock`, `LibraryCheckUndoStatus`, `LoadOrderMechanism`, `PatchDayShape`. L2 adds no new kind enums for the
sake of text.

## The pieces

### `CoreText`

`src/ModManager.Core/Text/CoreText.cs`, static, over the generated `CoreStrings` `ResourceManager`:

- `string Get(string key)` and `string Format(string key, params object?[] args)`, formatting with
  `CultureInfo.CurrentCulture` (ruling C: dates and numbers follow the UI language, which L3 sets both cultures to).
- `string Plural(string key, long n, params object?[] args)` picks `key_one`, `key_few`, `key_many` or `key_other` by
  the CLDR rule of the current UI culture, `n` passed as `{0}`. The rules port from RoRoRo's `Plurals.cs`
  (`ROROROblox.App/Localization/Plurals.cs`) into Core, where both Core and the App can reach them. English needs only
  `_one` and `_other`; the L3 fence requires every category a culture uses.
- A missing key throws in DEBUG and returns the key in RELEASE: a visible bug, never a crash in front of a user.

Keys are `<Surface>_<Thing>` in PascalCase (`StateStrip_BanRiskDetail`, `Uninstall_RefusedRunning`), so a translator
reading the file sees what surface a line belongs to.

### `CoreTextException`

Exceptions whose message a person reads carry the key and arguments alongside the localized `Message`:

```csharp
public class CoreTextException : Exception
{
    public string TextKey { get; }
    public object?[] TextArgs { get; }
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, TextArgs);
}
```

The user-facing exception types (`HeldCopyCollisionException`, `HeldFolderLeftException`, `PluginsTxtException`,
`BaseGameFileException`, `OlderBuildOriginalException`, `WorldAlreadyPresentException`, …) derive from it; bare
`InvalidOperationException("Couldn't …")` throws become a small `CoreUserException : CoreTextException`. The App's
error log (`app-errors.log`) writes `EnglishMessage` when an exception is a `CoreTextException`, so diagnostics stay
English and greppable whatever language the user runs. Programmer-error exceptions (`ArgumentException`, guard
clauses) keep plain English literals and never reach a person by design.

### Never persist a composed sentence

A sentence resolved in German and written to `games.json`, a restore-point manifest or the library-check log would
show German after the user switches back. Persisted records store kinds and data; text is composed when shown. Each
surface PR checks its records for stored prose and moves any it finds to data. One deliberate exception: the
off-boarding sheet (`OffBoardingSheet.Render`) is a document written into the game folder for a person to read later,
outside 626. It is written in the UI language at the time it is written, like any document saved in a language.

## What stays English, on purpose

- Log lines and programmer-error exception text.
- The LLM prompt templates (`GameDefinitionPrompt`, `ThemePrompt`): they are instructions to a model, copied to the
  clipboard, and their wording is tuned in English.
- Agent-only text (`AgentWriteRules`, `DataRootProbe`, `AgentToolInstall`'s `.cmd` shim): ruling D.
- Product and proper nouns inside sentences (Nexus, Steam, UE4SS, ModEngine2, Seamless Co-op) stay English in every
  translation; the L3 fence enforces it.
- Grammar helpers that do not translate (`LibraryCopy`'s English possessive, `SaveCharacter.Headline`'s separators)
  are replaced by whole-sentence keys rather than ported.

## The fence, first

`CoreProseFenceTests` lands in the first PR, before any surface moves. RoRoRo's fence banned a member **name**
(`string Message`) and seven composers slipped past it, so this one bans prose by **shape**:

- It scans every `.cs` under `src/ModManager.Core` for string literals and interpolated strings that look like prose:
  a letter first, at least two words of two or more letters, outside comments (PR 1 built it at two; one-word labels
  and multi-line verbatim strings stay invisible to it and are converted by hand).
- It ignores literals inside log calls, `nameof`, attribute arguments, and programmer-error throws
  (`ArgumentException` and its subclasses, `ArgumentNullException.ThrowIfNull`).
- Exempt files are listed by path with the reason beside each (the prompt templates, agent-only files).
- The rest is a ratchet: the test holds a per-file count baseline and asserts the found counts are **equal** to it
  (RoRoRo's `AccessibleNamingFenceTests` idiom). A new sentence in Core fails the suite the day it is written; each
  surface PR lowers its file's count in the same commit. The exit is a baseline of zero outside the exempt list, and
  the fence stays forever.
- **Vacuity floor:** the test asserts it scanned at least 100 Core files and found at least one literal in a planted
  fixture string, so a broken scanner cannot pass by finding nothing.

A second, smaller test asserts every `CoreText.Get/Format/Plural` key used in Core exists in `CoreStrings.resx`
(source scan against the file), so a typo is a red test, not a key shown on screen.

## Order of work

Each PR is a behavior-preserving refactor: the English the person sees is byte-identical. Surfaces with weak pins get
their English pinned in a test **before** their strings move (Restore, Registration and Launch are mostly unpinned).

1. **Foundation + state strip.** `CoreText`, `CoreStrings.resx`, the plurals port, `CoreTextException`, the test
   module initializer, the agent tool's invariant-culture line, the two fences with today's baseline, and
   `GameStateStrip` + `PatchDay` + `KnownGood` + `BrokenModLogs` converted (~35 strings, 9 of 13 already pinned, two
   shared with the agent: the best proof the agent's English does not move).
2. **Intake and refusals**, split in two because the exception work outgrew one review.
   - **2a. Refusals** (plan `docs/superpowers/plans/2026-12-13-l2-pr2a-refusals.md`): `ICoreText` so typed
     exceptions keep their base type, the conversion ledger, then `ErrorRemedy`, `AntiCheat`, `HoldingName`,
     `SafeMove`, `MissingGameFile`, `EditedGameFile`, `ModToggle`, `ModUninstall`, `FrameworkInstaller`,
     `Ue4ssLuaInstaller`, `SaveModFlow`, `SaveModInstaller`, and English on disk (`CoreTextLog.English` for the
     restore-point remainder, the turn-off skip record and the agent audit).
   - **2b. Intake** (done): `DirectInject`, `Scanner`'s messages and `DropRouter`. The `SkippedItem.Reason` tokens
     became named `SkipReasons` constants (`GameContext.cs`, `// not-prose`), not a separate code field: the reason
     stays the agent-facing token, and `IntakeTools.cs:224` and the tests compare by name. `DirectInject.LoaderName`
     stays English as an identity. Embedded failures pass `CoreTextArg.MessageOf(e)`, which renders English when
     `CoreText.FormatInvariant` writes the persisted copy, so a keyed inner never reaches disk translated. Branching
     sentences are one whole-sentence key per branch; thrown plurals use the `Plural` factories. `Scanner.cs` left
     the fence entirely; it stands at 875 lines in 105 files. Carried to PR 3: `RestorePointEngine.cs:950-952` copies a
     reason and `e.Message` into a `ClearSkip` (display only). Carried to L6: sentences spliced in `MainViewModel.cs`
     (1690, 2307, 4798) and `LoadOrderSupport.cs` (85, 136, 171), the noun-phrase key `LoadOrder_AnotherTool` (spliced in `LoadOrderSupport` and in Scanner's
     `LoadOrder_MirrorManaged`), `Scanner_ProfileApplyFailed` (`Scanner.cs:1955-1977`: raw `e.Message` arguments and a
     "change(s)" built in code; no production caller yet), lists
     joined in code, two-count sentences whose second count picks its form in code, and a check that a translated
     value keeps its holes (or falls back to English on a `FormatException`).
3. **Safe Clear and restore points** (~95, about 41 of them the off-boarding sheet; the PR 3 inventory,
   `docs/superpowers/research/2026-12-13-l2-pr3-inventory.md`, counted 236 fence segments). Split in two:
   - **3a. Persisted** (done, `docs/superpowers/plans/2026-12-13-l2-pr3a-persisted.md`): the manifest's `leftInPlace`
     and `turnOffSkipped` reasons and Patch Day's `restorePointError` store a `StoredText` key beside their English,
     the off-boarding hydrator and sheet read the table, and the capture refusals moved. Old manifests classify by
     today's English matchers, kept frozen; a key this build doesn't know shows the stored English.
     `OffBoardingHydrator.cs` and `OffBoardingSheet.cs` left the fence. Carried to L6: the phrase "the game folder
     itself" stored in a path field, the strip's trim of a final ASCII period on the stored Patch Day error, the
     summary's moved-file count whose one-or-many form is picked in code, a translated sheet that still prints an old
     manifest's English reasons, and `Remainder_CantTellFolder_one` reading "1 files" (kept byte-identical), `Sheet_Saves_Backups_one`'s
     "1 save backup … are preserved" (kept byte-identical), Patch Day's App catch path storing English with no key (the
     strip shows English on a translated UI), the not-enough-space refusal's stored GB figures (English decimals when
     shown translated), and `RestorePoint_CouldntSave`, `Remainder_CouldntBeRead` and `Remainder_CouldntBeMoved` holding
     an inner message stored as English inside a translated sentence.
   - **3b. Display-only refusals** (done, `docs/superpowers/plans/2026-12-13-l2-pr3b-display.md`): Safe Clear
     pre-flight and summary, restore, kind restore, prune, manifest validation, replay and overlay reasons,
     `RestoreJournal`, `VanillaLaunch`, and the LOG and INTERNAL leftovers (the inventory's §6 rows 6, 8, 9 and 10).
     The fence stands at 639 lines in 95 files. Carried to L6: the "is not back on: " and "not back on: {reason}"
     splices of a clause into a sentence (`RestorePoint_Kind_NoteLine` "{0}: {1}" included), names lists joined in
     code in the grouped lines, `SafeClear_FilesStayed` and `Engine_Reason_FilesNoModClaims` whose `_one` and
     `_other` both read "file(s)" (kept byte-identical), the capture refusal nested inside "Couldn't save your
     current setup first" (`RefusedReason`, Orch:626), `VanillaLaunch`'s `RestoreAsync` paths (~147, ~170) embedding
     `ex.Message` in a list joined in code, `TurnBackOn` passing `e.Message` / `o.Reason` as an opaque clause, and
     the Safe Clear summary's date, still `yyyy-MM-dd HH:mm` in the invariant culture. The six `ReplayGame` throws that were marked LOG
     were keyed in PR 5, which made the failed undo-reset restore return and show its failure.
4. **Discovery, identify, adoption, game shape** (done, `docs/superpowers/plans/2026-12-13-l2-pr4-discovery.md`):
   `GameShape`, `StaleLoaders`, `AdoptionReviewText`, `DiscoveryNameSearch`, `DiscoverySweep` and `IdentifyRunReport`
   read the table and left the fence, which stands at 573 lines in 89 files. The inline `n == 1 ? "" : "s"` plurals
   became `CoreText.Plural` families on their real counts; the drift line is one whole sentence per lane, and the
   name-match and covered-by details are whole keys with and without the author or evidence. The agent's
   `get_game_shape` notes stay English, pinned under `McpCulture.Pin`. Carried to L6: Identify's pass clauses joined
   by `Identify_Did_Two` / `_Three` with the capital and final period added in code, the loader names and the name
   search's disagreeing titles joined in code, the separator spaces joined in code before the name-search lines and
   between note parts, and `Shape_Drift_*` and `Shape_AllDisabled` keeping "file(s)" and "mod(s)" byte-identical.
5. **Saves and save editor** (done, `docs/superpowers/plans/2026-12-13-l2-pr5-saves.md`, inventory
   `docs/superpowers/research/2026-12-13-l2-pr5-inventory.md`): `SaveManager`, `SaveWritePolicy` (its constants became
   properties; the agent stays English), `PalworldWorldName`, `SaveFolderSummary`, the save-listing empty states,
   `Bnd4Reader`, `EldenRingSave` (a new `CoreInvalidDataException`, an `IOException` because `InvalidDataException` is
   sealed) and `CyberpunkCharacters` read the table, and the save editor's App wrappers embed `CoreTextArg.MessageOf`.
   Cyberpunk now carries an `Incomplete` flag instead of matching its displayed word, which also counts a level-less
   orphaned save as incomplete. The same PR fixed the Safe Clear undo restore: a failure returns
   `RestorePoint_Restore_FinishFailed` and is shown from Settings and from the startup recovery (which can no longer skip
   loading the library), and a successful recovery removes the `safe-clear.lock` that names it. The fence stands at
   486 lines in 79 files. Carried to L6: the save-type catalog labels kept as data like the feed's, the save editor's
   diagnostics keyed as written ("Bisect against a real save"), the Elden Ring stat abbreviations passed untranslated,
   "an empty save folder" spliced into an App sentence, the size units, `Palworld_NameTooLong_one` reading "1 bytes"
   (kept byte-identical), the separators joined in code, and `ErrorRemedy`'s English-text match on an `IOException`
   message that can now carry a save's own entry names. `Transport/SaveBundle.cs` moves to PR 7. Follow-up outside L2:
   putting back a file that fails its checksum during replay.
6. **Frameworks, UE4SS, load order** (done, `docs/superpowers/plans/2026-12-14-l2-pr6-frameworks.md`, inventory
   `docs/superpowers/research/2026-12-14-l2-pr6-inventory.md`): `FrameworkDeps`, `FrameworkRegistry`, `FrameworkUsage`,
   `LoaderIdentity`, `ProxyLoaderRows`, the UE4SS built-in descriptions, `BepInExPlugins`, `LoadOrderSupport`,
   `PluginOrderRules` and the Plugins.txt refusals read the table. Static tables (`FrameworkDeps.Catalog`,
   `Ue4ssBuiltins`, `LoaderIdentity.Known`) resolve their text on read, so a language chosen after first touch applies.
   `PluginsTxtException` stays sealed and became `ICoreText`; `LoadOrderSupport`'s reasons became properties. Names
   that code matches by value (Mod Engine 2, Elden Mod Loader, the UE4SS built-in titles, the Bethesda AppData folder
   names, the loader matchers) are marked, not keyed. The same PR marked the two files no PR owned: `MpCompat`'s
   phrases are matched against authors' English readmes, and `ManifestValidator`'s reasons reach only the manifest
   miner. The fence stands at 334 lines in 59 files. Carried to L6: the load-order clause and list joins (`{list}`,
   `({WhyLeft})`, the trimmed final period, the left-alone lead plus its list), the eleven UE4SS descriptions each
   keyed with its own "Ships with UE4SS." tail, `UnsafeNameMessage` saying "plain English letters and numbers" where the
   rule accepts any printable ASCII, the `" — "` and `", "` joins in `FrameworkDeps.Describe`, and its component names
   ("runtime", "loader") left English inside the keyed present/missing sentences because `StaleLoaders` matches them.
7. **Registration, setup, launch, profiles, transport**, re-cut in three after the PR 6 inventory counted 186
   segments where this line once estimated ~65 (the per-file table is in that inventory, *Every other file in the
   baseline*):
   - **7a. Registration and setup** (done, `docs/superpowers/plans/2026-12-14-l2-pr7a-registration.md`): registration
     changes and the repair-save outcome, the engine labels, pasted game definitions, the data-folder move and its
     journal, the persistence refusals and the damaged-file notice read the table. The window-title suffix is persisted,
     so it is marked, not keyed, and `AppSettingsFile`'s Busy stays marked. The fence stands at 244 lines in 50 files.
     Carried to L6: the `DataDirMoveJournal` possessive, the `" and "` and "not set" inside Clobbered, `Mb()`'s unit and
     separators, the `", "` allowed lists, and `AppSettingsFile`'s marked Busy. Carried to L3: the "Re-detect" menu
     label named inside a Core sentence. Bugs found and left alone, each a behavior or copy change outside L2: the
     double "try again", raw `e.Message` on a failed data-folder move, `''` for an unset engine, the dropped Clobbered
     tail, the lowercase extra-files fragment, and the write-only `WindowTitle`. All but `WindowTitle` are filed as dashboard
     tasks, with `Mb()`'s rounding. `RegistryLockTests` also walks repo files, so it belongs with the tests left out of a Release
     `--artifacts-path` run.
   - **7b. Launch** (done, `docs/superpowers/plans/2026-12-14-l2-pr7b-launch.md`): the Launch options dialog, the
     launch status line, the launch check's summary and the busy-operation refusal read the table. Launch-target labels
     are persisted in games.json and compared by value, so they are marked, never keyed; AC8's option carries its label
     in a marked `TargetLabel` apart from its keyed `Title`. `HomePlayVerdict.Reason`, the debug `Forced` detail and
     `ReforgedLaunch`'s regex are marked. The fence stands at 203 lines in 41 files. Carried to L6: the English label
     inside `LaunchStatus`'s Through keys, "This loader" as a sentence subject, and the stale-log date, kept as
     "d MMMM" in the Windows culture (Este, 2026-12-14). Carried to L3: "Play", "Play vanilla" and "Stop" named inside
     Core sentences, and the App's long-operation holder names inside `LongOperation_Running`. Bugs found and left
     alone, each a behavior or copy change outside L2: "Play this" starting AC8 without its `Env`, the status line
     showing the saved label instead of how the game started, the Xbox target's mechanism name, the unread
     `HomePlayVerdict.Reason`, MW:1784's promised label, and the unreachable fallbacks and never-shown Ran/Unknown
     details. The first five are filed as dashboard tasks.
   - **7c. Profiles and transport** (done, `docs/superpowers/plans/2026-12-14-l2-pr7c-profiles.md`): the profile
     report, the restore summary, save bundles, the held backup, the personal-data notice, the contrast warning, the
     bulk snapshot, the tool registry and the archive reader read the table. 11 thrown sentences use keyed stand-ins.
     `ToolRegistry`'s `CoreInvalidDataException` changed one App `catch` (MVM:1301), pinned by
     `AppCatchesTheKeyedToolRegistryExceptionTests`, which also walks repo files and so belongs with the tests left
     out of a Release `--artifacts-path` run. `ErrorRemedy` sends every `CoreInvalidDataException` to its default arm,
     as the sealed `InvalidDataException` it replaced always went: as an `IOException` stand-in, a message quoting
     "being used by another process" could take the in-use arm. The theme reasons, the bulk-snapshot profile name, a
     programming guard, an unread `DirectoryNotFoundException`, a date format and a CSS value are marked. The contrast
     ratio stays invariant "1.0". The fence stands at 147 lines in 31 files. Carried to L6: the counted phrase
     `Transport_FileCount` spliced into two heads (a sentence with two counts), the two clause keys for here and
     waiting, the keyed lowercase skip reasons and the `"; "` join, `PendingRestore.Describe` as a noun phrase that
     `StateStrip_BackupDetail` and App sentences finish, the contrast line after an App lead-in, `Human()`'s units, and
     the `"  ·  "` separator. Carried to L3: "Profiles" inside `BulkSnapshot_Saved`, and smoke scripts that match the
     English restore summary. Bugs found and left alone, each a behavior or copy change outside L2: "1 save files", the
     "are"/"is" agreement after the held-backup phrase, the double "try again", the skipped list naming ids, `Hold`'s
     unshown refusals, the unshown "Save folder not found", `ToolRegistry` hiding the in-use case, three spellings of
     "not a 626 backup", and the unreachable "bulk change". All but the last two are filed as dashboard tasks.
8. **Mod rows, tree text, browse offers, empty states, hints, library check** (~97, against the ~50 first estimated):
   `ModTreesText`, `SayWhatYouCanDo`, `ModListing`, `ModOnlyFolders`, `LibraryCheck/*`, `FirstRunHints`,
   `LooseMods/LooseModScan`, `LooseRootListing`, `BaseGameFiles`, `CurseForgeClient`. The rest of the baseline
   (about 50 segments in one- and few-segment files: URLs, regexes, file names, catalog identities, an external form's
   option strings) needs only a marker, given by whichever PR touches the file or by a closing sweep.
   - **8a. Mod rows** (done, `docs/superpowers/plans/2026-12-14-l2-pr8a-mod-rows.md`): `ModTreesText`, `ModListing`,
     `LooseModScan`, `LooseRootListing`, the direct-inject "Detected" line and `BaseGameFiles` read the table. The
     fence stands at 101 lines in 26 files. `ModTreesText.Lead()` is gone: "Files in X" and "Some files in X" are branch
     keys, and the owned-folder sentences are plural families on the real folder count. `BaseGameFileException` is
     `ICoreText` in place, still sealed, and `ModUninstall` passes the key so the agent's refusal stays English. The
     ASI-loader row-name suffix and the Starfield regex are marked. The identified-loader label stays unbracketed under
     pseudo, because it is data with no prose. Carried to L6: `EndSentence`'s full stop and the `", "` list joins in
     `ModTreesText`, the library row's head and tail joined with `" "`, the evidence noun phrase spliced into
     `ModRow_Detected`, the unreachable `ModListing_LibraryInUse_one`, and `LoaderIdentity.Label`, which joins
     "{name} — {product} {version}" in code (`LoaderIdentity.cs:49`). Carried to L3: "Play vanilla" inside the
     library-row keys, and the App's own base-file sentence at `ModRowViewModel.cs:31`, which `scripts/smoke-run.ps1:1569`
     matches. Bugs found and left alone, each a behavior or copy change outside L2: two copies of the base-file refusal
     (the Core sentence and the App's at `ModRowViewModel.cs:31`). Four more belong to 8b's surfaces and are filed
     dashboard tasks: "None of your 1 mods are marked MP.", the lowercase nameless-framework title, the "Find mods in
     browser" button ignoring `BrowserLabel`, and the App's "Wilds's" possessive. 8b follows: the browse door, the
     empty states, the hints and the library check.
   - **8b. Browse, empty states, hints, library check** (done, `docs/superpowers/plans/2026-12-14-l2-pr8b-library-check.md`):
     the browse door, the empty mod list, the needs-a-framework dialog, the first-run hints, the CurseForge failure and
     the library check read the table. Item 8 is done. The fence stands at 50 lines in 20 files; what remains is the
     closing sweep, which marks the one- and few-segment files. `CoreHttpRequestException` is a new keyed stand-in: it
     is still an `HttpRequestException`, so every `catch` on the CurseForge path fires as before. `LibraryCopy.Possessive`
     is gone: `LibraryCopy.EndsInS` picks `LibraryCheck_Moved` or `_MovedS`, and `LibraryCheck_Missing` or `_MissingS`.
     The nameless framework has three branch keys. `ModListEmptyState.NoModLane` and the two browse labels are
     properties that read the table when asked. The App's no-lane drag caption is a property too, so it reads the table
     when the drag happens; `AppReadsTheNoModLaneCaptionWhenShown` walks repo files and so belongs with the tests left
     out of a Release `--artifacts-path` run. Store-mismatch, relink and Undo sentences have no reader today and are
     keyed anyway. Carried to L6: the blocker sentences joined after "626 can't point it there yet:", the moved problem
     and the moved fix, each joined from two keys with `" "`, the two possessive keys per sentence that `EndsInS`
     chooses between, and the unreachable "1 mods" form. Carried to L3: the App names inside Core keys ("+ Game", "+ Add
     mods", "All", "Settings", "Re-scan", "Game setup", "Start managing", "Play vanilla"); `"MP"` and `"SP"`, to key
     with the App's segment captions; the drag caption's `Split('.')`; and `BrowserLabel`, which has no App reader. Bugs
     found and left alone, each a behavior or copy change outside L2: "None of your 1 mods are marked MP.", the
     lowercase nameless-framework title, `BrowserLabel` with no reader and the App's "Wilds's" (filed as dashboard
     tasks when 8a was planned); the library check's quiet sentences, which are composed and then dropped; the Undo
     "Ok" and moved messages, which no screen shows; `WhyModOnly`, which returns a sentence that callers only test for
     null. Latent risk carried (dashboard task `task-1797283909809-598z6mo6k`): `LaunchScan.cs:51` falls back to `opt.TargetLabel ?? opt.Title`. An `Internal` launch
     option without a `TargetLabel` would put a localized title into games.json and into the fingerprint, so a language
     switch would raise a launch-stale finding. No option does this today. A guard test was not taken: `LaunchOptions`
     keeps its catalog in a private switch with no list to walk.
   - **Closing sweep** (done, `docs/superpowers/plans/2026-12-14-l2-closing-sweep.md`, inventory
     `docs/superpowers/research/2026-12-14-l2-closing-sweep-inventory.md`): the fence stands at 0 lines in 0 files, and
     the exit criterion is met. All 50 last segments were data: URLs, regexes, file names, Steam product names, catalog
     identities and the game-request form's options. Each got a marker, and no key was added. Catalog display names stay
     marked literals, never resolvers: `KnownDirectInjectMod` names are saved as `DisabledMeta.Name` and `ToolCatalog`
     names in the tool registry, both matched by value, so a translated name would orphan a disabled mod.
     `FolderNames` moved its two path prefixes to consts, because a marker is ignored on a line with an odd number of
     unescaped quotes. The fence test lost its "found some prose" assert, which fails at zero; a planted sentence still
     fails the fence. Carried to L6: catalog names that are also identity (an id/label split), `JoinAnd`'s English
     `" and "`, and the unread `Author` placeholders ("(unknown)", "(varies)", "(community)"). Latent risks, each a
     dashboard task: `GameRequestUrl` drifting from the form in `626-game-manifest`
     (`task-1797286040451-65enr6h1v`), and the two "DLL mod loader" literals with no test that they match
     (`task-1797286040451-sss9xasze`).

Next's `S` items interleave between these (ruling E). Order after PR 1 can bend to whatever L3 needs first.

## Testing

- Every surface's existing English pins stay green unchanged: that is the byte-identical proof.
- New pins for unpinned surfaces land in the PR before their strings move.
- `CoreText` unit tests: format, plural selection for en / de / ru / zh-Hans categories (rules only, no translations),
  missing-key behavior.
- One culture test per PR from 1 on. `CoreText` reads through an internal `ITextTable`, defaulting to the
  `ResourceManager`, which tests can swap (via `InternalsVisibleTo`) for a pseudo table that wraps every English value
  in brackets for any non-invariant culture. A satellite `.resx` can't do this job from the test project, because
  satellites belong to the assembly that owns the resources. Under the pseudo table, the converted surface comes back
  wrapped, proving it reads the table and not a literal. The same pseudo table, run in the app later, gives L7 its
  first layout signal.
- The agent tool: a test that its startup pins the invariant culture, and that a shared surface (`ErrorRemedy`) returns
  plain English under the pseudo table while the calling thread's UI culture is set to `de-DE`.

## Not in L2

- Any translation. L2 ships zero non-English words; translations are L6.
- The App's own strings, XAML and `x:Uid` (L3, L4, L5).
- The language setting and the culture bootstrap in `Program.Main` (L3, from the L1 spike). Until L3, the App runs on
  the default UI culture and gets the neutral English, exactly as today. L3 must first turn `InvariantGlobalization`
  off for the App (found in PR 1: `Directory.Build.props` sets it for every project, and under it a named culture
  throws). The test project already overrides it.

## The alternative, recorded

**RoRoRo's kind-plus-data**: Core returns an enum kind and fields, and the App's catalog renders each kind. It keeps
Core free of any text at all, and live switching re-renders from kinds without re-running Core. Its costs here: a
second English renderer in the agent tool for every shared surface, a typed exception hierarchy across about 31 files,
and about 380 sites restructured instead of rekeyed. The resource-table shape gets the same separation where it
matters (no English literal in a sentence, one place per language), and live switching (L8a) re-runs the composers on
refresh, which the strip and the lists already do. If a surface later needs structured data for its own reasons
(sorting, a harness), it can grow a kind then.

## Exit criteria

- `CoreProseFenceTests` baseline is zero outside the exempt list, and asserted. Met by the closing sweep.
- `CoreStrings.resx` holds every user-facing Core sentence; every key Core uses exists in it.
- The English a person sees is byte-identical to before L2 (every pin green, none edited to match).
- The agent tool returns the same English as before, pinned by test, while the App could run in any language.
- Suite green, `CorePurityTests` included.
