# L2 PR 3a: Safe Clear's persisted sentences, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence Safe Clear writes into a record (the restore-point manifest's `leftInPlace` and
`turnOffSkipped` reasons, and Patch Day's `restorePointError` in `games.json`) is stored as a key with its data beside
the English it stores today. The off-boarding sheet and the hydrator that builds it read the table, and the English
stays byte-identical. A manifest from an older build still renders the same sheet, and a manifest from this build
still reads correctly in an older one.

**Architecture:** The spec says persisted records store kinds and data, and text is composed when shown. Today
`OffBoardingHydrator` decides each mod's state by matching English sentences sealed into every manifest on disk
(`LeftAlonePrefix`, `ReplacedGameFileNote`, `BasePakRowNote`, `BaseFileRowNote`, `UnprovenGameFileSuffix`,
`CantTellRowPrefix`). So the English cannot simply be translated. PR 3a adds one shape, `StoredText` (a key, string
arguments, an optional count), and an optional `text` field beside each stored reason. The `reason` field keeps the
English, written through `CoreText.FormatInvariant`, so older builds and the English matchers keep working. The key
is the kind: the hydrator classifies by key when `text` is present and falls back to today's English matchers when it
isn't. Display shows `text` in the UI language, or the stored English when there is no `text` or its key is unknown to
this build. Patch Day gets the same pair: `restorePointError` stays English (the agent reads it), and
`restorePointErrorText` carries the key.

**Tech Stack:** .NET 10, C#, xUnit 2.9, `System.Resources.ResourceManager`, System.Text.Json.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Never persist a composed sentence*, *Order of
work* item 3). **Inventory**, the per-line map: `docs/superpowers/research/2026-12-13-l2-pr3-inventory.md`. Its line
numbers are from `fc4f1ae7`; find each line by its text if it has moved.

**Scope.** The inventory's 236 segments split in two. 3a (this plan) takes everything persisted or rendered from a
record: the 49 MIXED manifest reasons in `RestorePointRemainder` and `RestorePointEngine`, `OffBoardingHydrator` (22),
`OffBoardingSheet` (44), and the 13 capture-only refusals that reach `games.json`. 3b, planned after 3a merges, takes
the display-only refusals: Safe Clear pre-flight and summary, restore, kind restore, prune, manifest validation, replay
and overlay reasons, `RestoreJournal`, `VanillaLaunch`, and the LOG and INTERNAL leftovers.

## Global Constraints

- Branch `feat/l2-pr3a-persisted` off `master`. Conventional commits, area `core-text`.
- Every commit ends with: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Mcp build:
  `dotnet build src/ModManager.Mcp/ModManager.Mcp.csproj -v q -nologo`. App build:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -v q -nologo`. Never build the App while it
  runs.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`.
- The English a person sees is **byte-identical**, and so is every English string written to disk. No copy edits ride
  along. A pin that goes red is a conversion bug, never a reason to edit the pin. The sheet golden written in Task 1 is
  never regenerated after Task 1. Never edit `tests/ModManager.Tests/Text/state-strip-english.golden.txt`.
- **The English matchers are frozen.** `LeftAlonePrefix`, `ReplacedGameFileNote`, `BasePakRowNote`, `BaseFileRowNote`,
  `UnprovenGameFileSuffix`, `CantTellRowPrefix`, the location tag `"mod engine 2"`, `EndState` values,
  `SourceConfidence` `"nameSearch"` and launch-target kind `"exe"` stay English literals marked
  `// not-prose: matched against manifests on disk`. They are how an old manifest is read.
- **A stored `reason` is always English**: `CoreText.FormatInvariant` / `CoreText.PluralInvariant`, or
  `CoreTextLog.English(e)` for an exception. Never `CoreText.Format` into a record.
- New on-disk fields are camelCase, optional, omitted when null, and get a round-trip test with key assertions
  (`.claude/rules/camelcase-json-on-disk.md`), plus a line in that rule's list.
- Follow `.claude/rules/core-text.md`: keys `<Surface>_<Thing>`, plural families `_one` / `_other`, no leading or
  trailing spaces, the real count into `Plural`, whole-sentence keys per branch, one ledger header per key.
- Never change which type is thrown where the inventory's *Answers §3* lists a catch by type.
- Lower the prose baseline in the same commit as each conversion: `MMB_UPDATE_BASELINE=1` for that one command only,
  then read the diff. Only the task's files may move, and only down.
- No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A manifest written by an older build** (no `text` fields), restored or rendered by this build. Expected: the
   same sheet byte for byte, and every mod in the same state. Pinned in Tasks 2 and 7.
2. **A manifest written on a German Windows, read on an English one.** Expected: every `reason` on disk is English, the
   sheet renders wholly in English, and each mod's state matches what an English Windows would have decided. Pinned in
   Tasks 3 and 7.
3. **A manifest written by this build, read by an older build.** Expected: the older build ignores `text` and its
   English matchers still classify every row. Pinned in Task 3 by asserting `reason` equals the old literal.
4. **Patch Day's snapshot fails on a German Windows.** Expected: the strip shows the localized sentence,
   `games.json` and the agent's `restorePointError` are English, and switching back to English shows English.
   Pinned in Task 6.
5. **A `text` whose key this build doesn't know** (written by a newer build), or whose arguments don't fit the value.
   Expected: the stored English is shown and nothing throws. Pinned in Task 2.

---

### Task 1: Pin first, move nothing

**Files:**
- Create: `tests/ModManager.Tests/Text/OffBoardingSheetEnglishTests.cs`
- Create: `tests/ModManager.Tests/Text/offboarding-sheet-english.golden.txt`
- Create: `tests/ModManager.Tests/Text/CaptureRefusalEnglishPinsTests.cs`

**Interfaces:** Produces the golden every later task runs against. Consumes nothing new.

- [ ] **Step 1:** Build five `GameArchive` fixtures in code (fixed paths under a fake root, fixed UTC dates, no real
  disk): (a) `modsActive`; (b) fully vanilla; (c) vanilla with turn-off skips, a moved remainder, still-in-place notes
  of every frozen kind (replaced game file, base pak row, base file row, unproven game file, can't-tell row,
  left alone by system folder, left alone by another tool, left alone by a drive-only location), and held copies;
  (d) an older archive with no turn-off record; (e) one with owned mods. Use the inventory's §1 and §6 row 1 for the
  shapes.
- [ ] **Step 2:** Render each through `OffBoardingHydrator.Hydrate` then `OffBoardingSheet.Render` under the pinned
  invariant culture, and write the five sheets to the golden, separated by a line `===== <fixture name> =====`. Generate
  the golden from `master` code with a one-off `MMB_UPDATE_GOLDEN=1` path in the test, commit it, and remove nothing:
  the test compares byte for byte when the variable is unset. CI never sets it. Read the golden by eye: it must be
  today's real sheet.
- [ ] **Step 3:** Pin `WhatHappened` (the hydrator's summary) across its branch matrix: head × sweep × unknown clauses,
  counts 0, 1, 2 and 3 where a count appears. Assert `Equal` on the whole string.
- [ ] **Step 4:** Pin every capture-only refusal (`RestorePointOrchestrator.CaptureGameOnlyAsync`, inventory rows
  Orch:359-423, and Engine:998) with `Equal`, using a fixture that triggers each. Where the refusal embeds `e.Message`,
  throw a plain `IOException` with a fixed message. Pin the strip's splice: a `PatchDayRecord` with
  `RestorePointError = "<refusal>."` renders `PatchDay_RestorePointFailed` with the period trimmed, exactly as today.
- [ ] **Step 5:** Run the suite. Expected: all green, nothing in `src/` changed. Commit
  `test(core-text): pin the off-boarding sheet and the capture refusals`.

### Task 2: `StoredText`, the record fields, and a hydrator that reads either

**Files:**
- Create: `src/ModManager.Core/Text/StoredText.cs`
- Modify: `src/ModManager.Core/Text/CoreText.cs` (add `Has`, `PluralInvariant`)
- Modify: `src/ModManager.Core/RestorePoints/RestorePointManifest.cs` (`InPlaceNote`, `ClearSkip`)
- Modify: `src/ModManager.Core/PatchDayRecord.cs` (`RestorePointErrorText`)
- Modify: `src/ModManager.Core/RestorePoints/OffBoardingHydrator.cs` (classification only)
- Modify: `.claude/rules/camelcase-json-on-disk.md` (`git add -f`)
- Test: `tests/ModManager.Tests/Text/StoredTextTests.cs`, `tests/ModManager.Tests/RestorePoints/InPlaceKindsTests.cs`

**Interfaces:**
- Produces:

```csharp
namespace ModManager.Core.Text;

/// <summary>A sentence stored as its key and data, composed in the reader's language when shown. The English
/// beside it on disk is what older builds and logs read.</summary>
public sealed record StoredText(string Key, IReadOnlyList<string>? Args = null, long? Count = null)
{
    public static StoredText Of(string key, params string[] args) => new(key, args.Length == 0 ? null : args);
    public static StoredText PluralOf(string key, long n, params string[] args)
        => new(key, args.Length == 0 ? null : args, n);

    /// <summary>English, for the record's <c>reason</c> and for logs.</summary>
    public string English() => Count is { } n
        ? CoreText.PluralInvariant(Key, n, Objects())
        : CoreText.FormatInvariant(Key, Objects());

    /// <summary>In the UI language; <paramref name="storedEnglish"/> when this build has no such key or the
    /// arguments don't fit the value. Never throws.</summary>
    public string ShowOr(string storedEnglish)
    {
        if (!CoreText.Has(Count is null ? Key : Key + "_other")) return storedEnglish;
        try { return Count is { } n ? CoreText.Plural(Key, n, Objects()) : CoreText.Format(Key, Objects()); }
        catch (FormatException) { return storedEnglish; }
    }

    private object?[] Objects() => (Args ?? Array.Empty<string>()).Cast<object?>().ToArray();
}
```

  `CoreText.Has(string key)`: true when the invariant table has the key. `CoreText.PluralInvariant(string key, long n,
  params object?[] args)`: English's rule and English's form, formatted through `EnglishFormat.Instance`, count as `{0}`.
  `InPlaceNote(string Path, string Reason, StoredText? Text = null)`, `ClearSkip(string Name, string Reason,
  StoredText? Text = null)`, `PatchDayRecord.RestorePointErrorText { get; init; }` (`StoredText?`), each serialized
  camelCase and omitted when null.
- An internal static class `InPlaceKinds` in `OffBoardingHydrator.cs` with `bool LeavesItOn(InPlaceNote n)` and
  `StoredText? LeftAloneWhy(InPlaceNote n, out string? englishWhy)`. With `Text` present they decide by `Text.Key`
  against key sets declared beside the writers' keys (Task 3 fills the sets; this task declares them empty and
  documents them). Without `Text` they run today's English matchers unchanged.

- [ ] **Step 1:** Failing tests: `StoredText` English and `ShowOr` for a plain key, a plural family (n = 1, 2, 3), an
  unknown key (returns the stored English), and a value whose holes outnumber the arguments (returns the stored
  English). Under `PseudoTable` with `UiCultureScope("de-DE")`, `ShowOr` returns the wrapped value and `English`
  returns plain English.
- [ ] **Step 2:** Failing round trips: each of the three new fields serializes as `"text"` / `"restorePointErrorText"`
  with `"key"`, `"args"`, `"count"` inside, is absent when null, and an old JSON without the field loads with
  `Text == null`.
- [ ] **Step 3:** Implement. Route the hydrator's `LeftOn` and `LeftAloneWhy` through `InPlaceKinds`.
- [ ] **Step 4:** The Task 1 golden still passes (nothing writes `Text` yet, so every row takes the English path).
  Add the three shapes to the camelCase rule's list. Commit
  `feat(core-text): stored text beside the English in Safe Clear's records`.

### Task 3: The manifest writers store a key

**Files:**
- Modify: `src/ModManager.Core/RestorePoints/RestorePointRemainder.cs` (33 MIXED)
- Modify: `src/ModManager.Core/RestorePoints/RestorePointEngine.cs` (16 MIXED: 232-257 system-folder clauses, 263,
  433 `TurnOffSkip`, 458)
- Modify: `src/ModManager.Core/RestorePoints/OffBoardingHydrator.cs` (fill the `InPlaceKinds` key sets)
- Modify: `src/ModManager.Core/Text/CoreStrings.resx`, `tests/ModManager.Tests/Text/conversion-ledger.txt`,
  `core-prose-baseline.txt`
- Test: `tests/ModManager.Tests/Text/ManifestReasonsStayEnglishTests.cs`

**Interfaces:** Consumes `StoredText`, `InPlaceNote.Text`, `ClearSkip.Text`, `InPlaceKinds` from Task 2.

- Every `new InPlaceNote(path, reason)` becomes `new InPlaceNote(path, t.English(), t)` with `t` a `StoredText`. A
  reason that embeds an exception's message stores the message's English (`CoreTextLog.English(e)`) as an argument.
- The frozen constants stay as they are, English, `// not-prose`. The new keys' English must equal them exactly:
  `CoreText.FormatInvariant(key) == RestorePointEngine.BasePakRowNote`, and so on. One test asserts each equality.
- The left-alone notes: the stored `reason` stays `LeftAlonePrefix + why`. `Text` carries the WHY's key, and its key
  is in the left-alone set, so the hydrator prints the why from `Text` and never slices. The three-deep splice
  (Engine:247-257 into 240 into Remainder:235-236) becomes one whole-sentence key per branch for the why; no noun
  phrase is passed into another key.
- `CantTellNote`'s count hole that sometimes holds the word "any": one key per branch (the "any" branch and the
  counted branch, a plural family), real count.
- `"the game folder itself"` stored in `leftInPlace[].path` (Remainder:241, 266, compared at 267) stays as stored,
  English, `// not-prose: stored as a path and compared`. It is listed for L6 in Task 8.
- `TurnOffSkip` (Engine:433) stores `CoreTextLog.English(e)` as today, and `Text` from the exception when it is
  `ICoreText` (key and its args rendered to strings in English), else null. Engine:458 "it was still on after the
  turn-off" gets a key and a `Text`.

- [ ] **Step 1:** Failing test: run each writer path under `PseudoTable` with `UiCultureScope("de-DE")` and
  `CultureInfo.CurrentCulture = de-DE` (restored in `finally`). Assert each `reason` equals today's English literal,
  `Text.Key` is set, and `InPlaceKinds` classifies the note exactly as it does with `Text` removed.
- [ ] **Step 2:** Convert, ledger every moved literal, lower the baseline.
- [ ] **Step 3:** Suite green, Task 1 golden green. Commit `refactor(core-text): manifest reasons store a key`.

### Task 4: The hydrator reads the table

**Files:** `src/ModManager.Core/RestorePoints/OffBoardingHydrator.cs` (21 UI), resx, ledger, baseline.
Test: `tests/ModManager.Tests/Text/OffBoardingReadsTheTableTests.cs`.

- `WhatHappened`: head × sweep × unknown clauses with `Mods()`, `IsAre()` and two code-built "s" plurals joined to
  172-173. One whole-sentence key per branch, the head repeated, counts through `CoreText.Plural`. Where a sentence
  carries two counts, keep the second count's form choice in code and list it for L6 (the PR 2b ruling).
- `"{DisplayName} (by {Author})"` and the managed-by why (`"managed by {owner} — 626 didn't touch it"`) get keys.
- A left-alone why prints `Text.ShowOr(englishWhy)`.
- [ ] Pseudo test per branch, then convert, ledger, baseline, golden green. Commit
  `refactor(core-text): the off-boarding hydrator reads the table`.

### Task 5: The sheet reads the table

**Files:** `src/ModManager.Core/RestorePoints/OffBoardingSheet.cs` (44 UI plus the one-word labels the fence can't
see: list them from the inventory's file section), resx, ledger, baseline.
Test: extend `OffBoardingReadsTheTableTests.cs`.

- 80-82 (one sentence in five pieces, was/were and it/them in code): one key per branch, real count.
- 67-68 (half sentences): whole keys.
- The `'='` underline is computed from the rendered title's length, not a stored count.
- Lines that print a persisted reason (71 turn-off skips, 89 still in place, 112 left-alone notes) print
  `Text?.ShowOr(Reason) ?? Reason`.
- The spec's exception holds: the sheet is written in the UI language at the time it is written.
- [ ] Pseudo test proving every section heading and every printed reason with a `Text` comes from the table; the
  golden stays green under invariant. Convert, ledger, baseline. Commit
  `refactor(core-text): the off-boarding sheet reads the table`.

### Task 6: Capture refusals and Patch Day's stored error

**Files:**
- Modify: `src/ModManager.Core/RestorePoints/RestorePointOrchestrator.cs` (`CaptureGameOnlyAsync`, 12 UI+A),
  `RestorePointEngine.cs:998` (1 UI+A)
- Modify: `src/ModManager.Core/ErrorRemedy.cs` (add `DescribeEnglish`)
- Modify: `src/ModManager.Core/PatchDay.cs` (`WithRestorePointError` takes the text)
- Modify: `src/ModManager.Core/GameStateStrip.cs:373-374`
- Modify: `src/ModManager.App/Services/PatchDayDetector.cs:123, 132`
- Test: `tests/ModManager.Tests/Text/PatchDayErrorStaysEnglishTests.cs`

**Interfaces:**
- `CaptureOnlyResult` gains `StoredText? RefusedText`. `RefusedReason` stays the localized sentence for display.
- `ErrorRemedy.DescribeEnglish(Exception e, string? action = null)`: the same branches as `Describe`, composed with
  `CoreText.FormatInvariant`, and `CoreTextLog.English(e)` wherever `Describe` uses `e.Message`. A test runs both
  under invariant and asserts they are equal for every branch.
- `PatchDay.WithRestorePointError(PatchDayRecord record, string english, StoredText? text)`.
- The App's literal `"the snapshot could not be written"` becomes the Core key `PatchDay_SnapshotNotWritten`
  (stored as a `StoredText`).
- `GameStateStrip` composes `PatchDay_RestorePointFailed` from `RestorePointErrorText?.ShowOr(RestorePointError) ??
  RestorePointError`, trimmed of its final period as today. The trim's dependence on an ASCII period is listed for L6.
- The agent (`Mcp ModTools.cs:108`) keeps reading `RestorePointError`, English.

- [ ] **Step 1:** Failing test: a capture that refuses under `PseudoTable` + de-DE stores an English
  `restorePointError` and a `restorePointErrorText` with the key; the strip shows the pseudo-wrapped sentence; with the
  culture back to invariant the strip shows today's English; the catch path stores `DescribeEnglish(e)`.
- [ ] **Step 2:** Convert, ledger, baseline. Build the Mcp and the App (only if the App isn't running).
- [ ] **Step 3:** Commit `refactor(core-text): Patch Day's stored error keeps its key`.

### Task 7: End to end, old and new manifests

**Files:** Test only: `tests/ModManager.Tests/Text/EnglishOnDiskTests.cs` (extend).

- [ ] A real `SafeClearAsync` vanilla reset over a temp game folder under `PseudoTable` + de-DE: every `reason` and
  `turnOffSkipped` entry in the written manifest is English, `text` keys are present, and the sheet written into the
  game folder carries the pseudo-wrapped headings.
- [ ] The same manifest read back with `text` stripped (an older build's view): `InPlaceKinds` gives every mod the same
  state.
- [ ] A manifest JSON in the shape `master` writes today (no `text` anywhere, copied from a Task 1 fixture) renders the
  Task 1 golden byte for byte under invariant.
- [ ] Prove each test can fail: break one writer back to `CoreText.Format` into `reason`, watch it go red, restore.
  Commit `test(core-text): Safe Clear's records stay English across builds`.

### Task 8: Docs

- [ ] `.claude/rules/core-text.md`: a sentence stored in a record is a `StoredText` beside its English (`reason` via
  `English()`, shown via `ShowOr(reason)`); the key is the kind; old records keep their English matchers. `git add -f`.
- [ ] The spec's *Order of work*: split item 3 into 3a (done, this plan) and 3b (the display-only refusals, listed
  from the inventory's §6 rows 6, 8, 9, 10). Carry to L6: the path-field phrase `"the game folder itself"`, the
  Patch Day trim on a final period, any two-count sentences kept from Task 4 and 5, and the sheet printing old
  manifests' English reasons on a translated sheet.
- [ ] `docs/roadmap.md`: a 3a progress line with the fence count after Task 7.
- [ ] Suite green. Commit `docs(core-text): stored text, and Safe Clear's records done`.
