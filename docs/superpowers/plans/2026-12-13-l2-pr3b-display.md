# L2 PR 3b: Safe Clear's display-only sentences, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence Safe Clear, restore, kind restore and prune show a person comes from `CoreStrings.resx`, the
English stays byte-identical, and the ten restore-point files leave the prose fence.

**Architecture:** 3a stored keys beside the English in every record. 3b's text is shown, not stored: pre-flight
refusals, Safe Clear warnings and summary, restore and kind-restore refusals and notes, prune notes, manifest
validation, replay and overlay reasons, the interrupted-restore journal message and the vanilla-launch failure. The
tools are the ones PR 2 built: whole-sentence keys per branch, `CoreText.Plural` with the real count,
`CoreTextArg.MessageOf(e)` for an embedded failure, keyed stand-ins (`CoreInvalidOperationException`,
`CoreIOException`) that keep their base type, and 3a's `StoredText.ShowOr` where a warning prints a stored reason.
Replay reasons that the App or the orchestrator splice after "is not back on: " stay clause keys, byte-identical, and
the splice goes on the L6 list, as PR 2b did for `EnableOutcome.Reason`.

**Tech Stack:** .NET 10, C#, xUnit 2.9, `System.Resources.ResourceManager`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 3b). **Inventory**:
`docs/superpowers/research/2026-12-13-l2-pr3-inventory.md`, the file sections for `RestorePointOrchestrator.cs`
(rows outside 359-423, which 3a took), `RestorePointEngine.cs` (UI, LOG and INTERNAL rows), `RestorePointOverlay.cs`,
`RestorePointRemainder.cs` (rows 336-485), `RestorePointManifestStore.cs`, `SafeClearSummary.cs`, `RestoreJournal.cs`,
`VanillaLaunch.cs`, *Strings the fence cannot see*, and *Answers* §3-§4. Line numbers are from `fc4f1ae7`, before 3a
moved code; find each line by its text.

**Starting point:** the fence counts 108 lines across these files after 3a: Orchestrator 44, Engine 28, Overlay 11,
Remainder 10, SafeClearSummary 6, RestoreJournal 5, ManifestStore 3, VanillaLaunch 1.

## Global Constraints

- Branch `feat/l2-pr3b-display` off `master` after PR #479 merges. Conventional commits, area `core-text`.
- Every commit ends with: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Mcp build:
  `dotnet build src/ModManager.Mcp/ModManager.Mcp.csproj -v q -nologo`. App build:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -v q -nologo`. Never build the App while it
  runs.
- **CI runs the suite in Release, where a missing key returns its name instead of throwing.** Before a task's commit,
  also run the task's test filter in Release:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path <scratch> --filter <filter>`.
  `--artifacts-path` keeps the build off the live agent tool's locked Release DLLs. Tests that find repo files by
  walking up from the output folder fail there by construction: leave them out of the filter.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`.
- The English a person sees is **byte-identical**. No copy edits ride along. A pin that goes red is a conversion bug,
  never a reason to edit the pin. Never edit `state-strip-english.golden.txt` or `offboarding-sheet-english.golden.txt`.
- Follow `.claude/rules/core-text.md`: keys `<Surface>_<Thing>`, plural families `_one` / `_other`, no leading or
  trailing spaces, the real count into `Plural`, whole-sentence keys per branch, one ledger header per key,
  `MessageOf(e)` for an embedded failure, never `e.Message`.
- Never change which type is thrown where the inventory's *Answers §3* lists a catch by type. `SafeMove` and
  `FileTally` throws stay `IOException`s (`CoreIOException`). A test that asserted an exact base type moves to
  `Assert.ThrowsAny<Base>`, and only where this plan names it.
- `public const` sentences become `public static string` properties reading the table. Every comparison against them
  (the inventory's *Answers §4*, const-identity tests) still compares the property to itself and stays green.
- Text nobody sees stays English and is marked `// not-prose: <why>`: the LOG throws that only reach `app-errors.log`,
  the `"mod engine 2"` location tags, the `Recovered` reason nothing reads, and the two refusals the App always replaces
  with its own sentence (Orch:547, 608). Do not delete them.
- `SafeClearSummary`'s date stays formatted `"yyyy-MM-dd HH:mm"` with `InvariantCulture`, byte-identical. A
  culture-aware date is a visible change, listed for L6.
- Lower the prose baseline in the same commit as each conversion: `MMB_UPDATE_BASELINE=1` for that one command only,
  then read the diff. Only the task's files may move, and only down.
- No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A restore where several mods don't come back for the same reason.** The orchestrator groups by reason value
   (Orch:571) and writes one line per group, with "is"/"are" and the names joined in code. Expected: the same groups
   and the same English for 1, 2 and 6+ names ("and N more"), and the plural form chosen from the real count. Pinned
   in Tasks 1 and 3.
2. **An overlay that refuses partway** (a framework file escapes the game folder, Overlay:108, nested into Orch:622 or
   646). Expected: the person reads one localized sentence with the inner failure localized inside it, and the error
   log is wholly English. Pinned in Task 4.
3. **The constants that became properties** (`AlreadyOnDifferentCopy`, `DifferentCopy`, `BanRiskLeftOff`,
   `FrameworksKeptForBanRisk`, `RemainderKeptForBanRisk`, `InterruptedNewerMessage`, `InterruptedNewerAcknowledge`,
   `RestoreJournal`'s acknowledge note). Expected: every comparison and display path that used the constant gets the
   same English. Pinned in Tasks 3 and 4.
4. **A Safe Clear warning that prints a reason stored in the manifest** (Orch:183 still-active, 292 stayed files).
   Expected: the stored English when there is no key, the localized sentence when there is, and the English unchanged
   under invariant. Pinned in Task 2.
5. **Switching to vanilla fails** (`VanillaLaunch`, 126). Expected: the same English, the failure's message embedded
   through `MessageOf`, and the App's "Couldn't switch to vanilla: " splice unchanged. Pinned in Task 5.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/RestoreEnglishPinsTests.cs`. Tests only.

- [ ] Pin with `Equal` on the whole string, using the inventory to find each branch: every Safe Clear pre-flight
  refusal and warning (Orch:61-292), the summary in each shape (`SafeClearSummary`: complete, restored with a few
  things, no restore point, saved with a date, saved without), every restore and kind-restore refusal and note
  (Orch:558-650), both prune notes for 1 and 2 snapshots (699-703), the interrupted-newer message and acknowledgment,
  manifest validation's three refusals, `RestoreJournal`'s message and acknowledge note, every replay reason as it
  reads after "is not back on: " (Engine 577-959, 1097-1126), the overlay notes (Overlay 15-149) and the restore
  remainder issues (Remainder 422-485), and `VanillaLaunch`'s failure.
- [ ] For the grouped lines (Orch:565-574), pin 1, 2, 5 and 6 names.
- [ ] Where a branch embeds an OS message, throw a plain `IOException` with a fixed message. Where a branch can't be
  reached without a `src` change, list it in the report instead.
- [ ] Prove each group of pins can fail (change one expected character, watch it go red, restore). Commit
  `test(core-text): pin restore and Safe Clear's shown sentences`.

### Task 2: Safe Clear's pre-flight, warnings and summary

**Files:** `RestorePointOrchestrator.cs` (rows 61-292, 14), `SafeClearSummary.cs` (6, plus "Note: " and the "- "
bullet by hand), resx, ledger, baseline. Test: `tests/ModManager.Tests/Text/SafeClearReadsTheTableTests.cs`.

- The `{Game}'s drive` possessive moves into the value whole: `"{0}'s drive is unavailable…"`.
- 194+195 and 220+221 are two sentences each, joined with `" "`: two keys, the shared second sentence one key.
- 183 prints `s.Text?.ShowOr(s.Reason) ?? s.Reason` for the stored still-active reason. 292's "file(s)" literal and
  its "e.g. {Path} ({Reason})." tail become one plural family with the example as arguments, its reason printed through
  `ShowOr`.
- The GB figures keep today's formatting (`Gb()`, current culture, "0.0").
- [ ] Pseudo test per branch, Release filter run, convert, ledger, baseline. Commit
  `refactor(core-text): Safe Clear's warnings read the table`.

### Task 3: Restore, kind restore, prune and manifest validation

**Files:** `RestorePointOrchestrator.cs` (rows 558-703 and 785-791), `RestorePointManifestStore.cs` (3), resx,
ledger, baseline. Test: `tests/ModManager.Tests/Text/RestoreReadsTheTableTests.cs`.

- Grouped lines 565-574: one plural family per line shape, count = the real number of names, names list and "and N
  more" tail as arguments. "and N more" is its own plural family. The names list stays joined in code, on the L6
  list. The reason after "not back on: " is the clause key from Task 4 or a stored reason, passed as an argument.
- 622, 626, 637, 646: the nested failure goes in through `MessageOf(e)`. 626 nests a whole capture refusal: pass the
  refusal's display text (`RefusedReason`) and list the nesting for L6.
- 699-703 prune: one plural family per sentence, real count, the stuck list as an argument.
- `InterruptedNewerMessage` and `InterruptedNewerAcknowledge` become properties.
- Orch:547 and 608 stay English, `// not-prose: the App always replaces it with its own sentence (MainWindow, restore
  with conflicts)`.
- [ ] Pseudo test per branch including the grouped lines at 1, 2 and 6 names, Release filter run, convert, ledger,
  baseline. Commit `refactor(core-text): restore and prune read the table`.

### Task 4: Replay, overlay and remainder reasons

**Files:** `RestorePointEngine.cs` (UI rows 521-959 and 1097-1126), `RestorePointOverlay.cs` (11),
`RestorePointRemainder.cs` (422-485), resx, ledger, baseline. Test:
`tests/ModManager.Tests/Text/ReplayReasonsReadTheTableTests.cs`.

- The lowercase reason fragments that read after "is not back on: " or inside "({e.Message})" become clause keys,
  byte-identical, each named `<Surface>_Reason_<Thing>`. The splice is listed for L6.
- `AlreadyOnDifferentCopy`, `DifferentCopy`, `BanRiskLeftOff`, `FrameworksKeptForBanRisk`, `RemainderKeptForBanRisk`
  become properties.
- Engine:817 `"{n} file(s) no mod claims"` (a `ClearSkip` name) becomes a plural family, real count.
- Overlay:108 and 226 throw keyed (`CoreInvalidOperationException`, `CoreIOException`, matching today's base type),
  so Orch:622 and 646 embed them through `MessageOf`. Add an `EnglishOnDiskTests`-style test: an overlay refusal under
  `PseudoTable` + de-DE shows the wrapped sentence, and `CoreTextLog.Describe` of the restore's failure is English.
- The Plugins.txt reasons keep their "Plugins.txt: " prefix inside each value.
- The LOG throws (Engine 751, 763, 769, 787, 795, 976) stay English, `// not-prose: escapes RestoreAsync to
  app-errors.log; no person reads it`. Their exact-type tests (`SafeClearReviewRegressionTests` 249, 266) are not
  touched. The `"mod engine 2"` tags and Engine:957 get `// not-prose` with their reasons.
- [ ] Pseudo tests, Release filter run, convert, ledger, baseline. Commit
  `refactor(core-text): replay and overlay reasons read the table`.

### Task 5: The journal and vanilla launch

**Files:** `RestoreJournal.cs` (5), `VanillaLaunch.cs` (1), resx, ledger, baseline. Test: extend
`RestoreReadsTheTableTests.cs`.

- `RestoreJournal.Message`: one key, the possessive inside the value, the date as today (`CurrentCulture` "g"). The
  acknowledge note const becomes a property.
- `VanillaLaunch`:126 leads with the failure's message and then a list joined in code: one key with the message
  through `MessageOf(ex)` and the list as an argument. The App's "Couldn't switch to vanilla: " splice is L3's.
- [ ] After this task the baseline has no line for any of the ten restore-point files or `VanillaLaunch.cs`. Assert it
  in the commit's baseline diff. Pseudo tests, Release filter run. Commit
  `refactor(core-text): the restore journal and vanilla launch read the table`.

### Task 6: Docs

- [ ] The spec's *Order of work*: mark 3b done, and carry to L6 what 3b leaves: the "is not back on: " splices of
  clause keys, names lists joined in code, the nested capture refusal in Orch:626, and the Safe Clear summary's
  invariant date.
- [ ] `docs/roadmap.md`: a 3b line with the fence count.
- [ ] `.claude/rules/core-text.md`: add the Release-run line from this plan's constraints (a missing key returns its
  name in Release, so check `CoreText.Has` instead of catching `KeyNotFoundException`). `git add -f`.
- [ ] Suite green. Commit `docs(core-text): Safe Clear and restore points done`.
