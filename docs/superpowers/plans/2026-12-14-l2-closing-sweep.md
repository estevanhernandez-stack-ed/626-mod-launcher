# L2 closing sweep Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Take the prose fence from 50 lines in 20 files to zero, so that from now on any new English sentence in Core fails the day it is written.

**Architecture:** No keys. Each of the 50 segments is a URL, a regex, a file name, a token, a catalog identity or an option string that another system reads. Each one gets a trailing `// not-prose: <why>` marker. One line (`FolderNames.cs:78`) cannot take a marker, so its two path prefixes move to consts. The fence test drops its "found some prose" assertion, which would fail at zero. Four unpinned GitHub form options get pins first.

**Tech Stack:** .NET 10, xUnit, `CoreProseScanner` / `CoreProseFenceTests`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (exit criterion: "baseline is zero outside the exempt list, and asserted"). **Inventory:** `docs/superpowers/research/2026-12-14-l2-closing-sweep-inventory.md`. Its per-segment table is the source of every marker text below.

## Global Constraints

- Never run bare `dotnet test` or `dotnet build` at the repo root. A live `ModManager.Mcp` locks Debug output. Run `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/sweep-art`. Never kill `ModManager.Mcp`.
- A marker is a trailing comment, `// not-prose: <why>`, at the end of the line. It never goes inside a string.
- A marker never changes a statement. The only edit to code is the `FolderNames.cs` const hoist.
- No string value changes. `CoreStrings.resx`, `conversion-ledger.txt` and `CoreTextKeyTests` do not change.
- Commits end with `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>` for Sonnet workers, or `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` for Opus.
- Do not touch `docs/cart-runs/`. Stage `.claude/rules/core-text.md` with `git add -f`.

## Rulings already made

1. **Catalog names are MARK, never RESOLVER.** `KnownDirectInjectMod.DisplayName` is persisted as `DisabledMeta.Name` and matched at `DirectInjectModConfigResolver.cs:16, 55`. `KnownTool.DisplayName` is saved in the tool registry and matched at `ToolIntake.cs:108`. A resolver would orphan disabled mods on a language switch. This is an L6 carry, to be handled by an id/label split.
2. **`GameRequestUrl`'s ten options are data for GitHub's form.** They match `game-request.yml` in `626-game-manifest` byte for byte (read 2026-12-14). GitHub silently drops a prefill value that is not an exact option. MARK.
3. **Pin the 4 unpinned options** (bepinex, melonloader, smapi, source). The markers say "exact option string", so all 10 are pinned.
4. **Drop `Assert.True(actual.Count > 0, ...)`** from `Core_holds_exactly_the_baseline_of_English_sentences`. The vacuity floor stays: `scanned >= 100`, `The_scanner_counts_a_planted_sentence` and `The_scanner_skips_what_is_not_shown_to_a_person`.
5. **The baseline file stays, empty.** The test reads it, and `MMB_UPDATE_BASELINE=1` writes `\n`.
6. **Not taken, filed as dashboard tasks:**
   - a drift check of `GameRequestUrl` against the form in the other repo;
   - a test that `DirectInject.LoaderName` equals the catalog's "DLL mod loader".

## Review Focus

1. **A new sentence added to Core after the sweep.** Expected: the fence test fails, naming the file, `baseline 0, now 1`. Proven in Task 2 by a temporary plant.
2. **A marker that silently does not count.** Expected: the fence reads 0 for every one of the 20 files. A marker on a line with an odd number of unescaped quotes is ignored (the `FolderNames.cs:78` trap). Proven by the baseline regenerating empty, not by reading the markup.
3. **The `FolderNames` hoist changes a path.** Expected: `ExactPath` returns the same `\\?\` and `\\?\UNC\` forms. `HoldingNameTests` stay green, and Task 2 adds a pin of both prefixes.
4. **A GitHub form option edited by accident.** Expected: all 10 options are pinned in `GameRequestUrlTests` (Task 1).
5. **A marker placed inside a string or a statement edited.** Expected: the Task 2 diff shows only trailing comments, plus the `FolderNames` hoist. Reviewed line by line.

---

### Task 1: Pin the four unpinned form options

**Files:**
- Modify: `tests/ModManager.Tests/GameRequestUrlTests.cs:31-37`

- [ ] **Step 1: Add four `InlineData` rows** to `Build_maps_engine_key_to_the_exact_dropdown_option`, beside the existing six:

```csharp
    [InlineData("bepinex", "bepinex%20%28Unity%20%E2%80%94%20BepInEx%29")]
    [InlineData("melonloader", "melonloader%20%28Unity%20%E2%80%94%20MelonLoader%29")]
    [InlineData("smapi", "smapi%20%28Stardew%29")]
    [InlineData("source", "source%20%28Source%20engine%20%E2%80%94%20vpk%29")]
```

- [ ] **Step 2: Run it.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/sweep-art --filter FullyQualifiedName~GameRequestUrl`. Expected: PASS, 10 rows. These are pins on unchanged English, so they pass first.
- [ ] **Step 3: Fail-proof.** In `GameRequestUrl.cs`, change one character of the `smapi` option. Run the filter again. Expected: the smapi row fails. Restore the file and check that `git diff src/` is empty.
- [ ] **Step 4: Commit.** `test(core-text): pin every game-request form option`

### Task 2: Mark the last 50 segments and close the fence at zero

**Files:**
- Modify the 20 files on `tests/ModManager.Tests/Text/core-prose-baseline.txt` (markers only, except `FolderNames.cs`).
- Modify: `tests/ModManager.Tests/Text/CoreProseFenceTests.cs:110`
- Modify: `tests/ModManager.Tests/Text/core-prose-baseline.txt` (becomes empty)
- Test: `tests/ModManager.Tests/FolderNamesTests.cs` or the existing `HoldingNameTests.cs`, whichever already covers `ExactPath`

- [ ] **Step 1: Pin the `ExactPath` prefixes before the hoist.** Find the existing test that calls `FolderNames.ExactPath` (grep). If no test asserts both forms, add one fact with two asserts:
  - a local base with an odd segment (`"name."`) returns a path that starts with `\\?\` and not with `\\?\UNC\`;
  - a UNC base (`\\server\share`) with an odd segment returns a path that starts with `\\?\UNC\server\share\`.

  Build both from `Path.GetTempPath()`-free literals. `ExactPath` only composes strings for the UNC case, so the test does not touch the disk. Run it. Expected: PASS on today's code.
- [ ] **Step 2: Hoist the prefixes in `FolderNames.cs`.** Add `private const string ExtendedPrefix = @"\\?\";` and `private const string ExtendedUncPrefix = @"\\?\UNC\";`, each followed by `// not-prose: a Windows path prefix`. Rewrite lines 77-78 to use them, so no line holds a verbatim string that ends in `\` next to another literal:

```csharp
        if (full.StartsWith(ExtendedPrefix, StringComparison.Ordinal)) return full;
        return full.StartsWith(@"\\", StringComparison.Ordinal) ? ExtendedUncPrefix + full[2..] : ExtendedPrefix + full;
```

  Run the Step 1 test and `HoldingNameTests`. Expected: PASS.
- [ ] **Step 3: Add the 47 trailing markers.** Use the exact text in the inventory's *Per-segment table*, column "action", one marker per counted line:
  - One marker covers a line with two segments: `PendingUpdateGroups.cs:67` and `SteamCdn.cs:20`.
  - Where the inventory says "same text", copy the row above it.
  - Before you write each marker, read the line. Confirm that the line number still holds the literal the inventory names.
- [ ] **Step 4: Drop the zero-failing assertion.** Delete `Assert.True(actual.Count > 0, "Found no prose in Core at all; the scanner is broken.");` from `CoreProseFenceTests.cs`. Leave the `scanned >= 100` assertion.
- [ ] **Step 5: Regenerate the baseline.** Run the fence filter with `MMB_UPDATE_BASELINE=1` set, then `git diff tests/ModManager.Tests/Text/core-prose-baseline.txt`. Expected: all 20 lines are removed, nothing is added, and the file is a single newline. If any line remains, that file still has an unmarked segment. Fix it and do not edit the baseline by hand.
- [ ] **Step 6: Run the fence without the variable.** Expected: PASS.
- [ ] **Step 7: Fail-proof the fence at zero.** Add `var probe = "A planted sentence for the fence.";` to any Core file, such as `PakClassifier.cs`. Run the fence filter. Expected: FAIL with `src/ModManager.Core/PakClassifier.cs: baseline 0, now 1`. Remove the plant, and check that `git diff` shows no plant.
- [ ] **Step 8: Run the full suite.** Expected: everything passes except the 2 known skips. The count is 6725 plus the new rows and the Step 1 test.
- [ ] **Step 9: Read your own diff.** Every changed `src/` line other than `FolderNames.cs` is the original line plus a trailing comment. Check with `git diff -U0 src/ | grep '^[-+] '`: each `-` line must reappear as a `+` line with a suffix.
- [ ] **Step 10: Commit.** `refactor(core-text): mark the last literals and close the fence at zero`

### Task 3: Docs

**Files:**
- Modify: `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (item 8's closing-sweep note and the exit criterion)
- Modify: `docs/roadmap.md` (the L2 line)
- Modify: `.claude/rules/core-text.md`


- [ ] **Step 1: Spec.** Under item 8, after 8b, add a **closing sweep** entry in 8a's format. Say that it is done, that the fence stands at 0 lines in 0 files, and that the exit criterion is met. Name the `FolderNames` hoist and the fence assertion that was removed. Carried to L6:
  - catalog display names that are also identity (an id/label split);
  - `JoinAnd`'s English `" and "`;
  - the unread `Author` placeholders.

  Latent risks, each a dashboard task:
  - the `GameRequestUrl` drift against the form;
  - the two "DLL mod loader" literals.
- [ ] **Step 2: Roadmap.** Add one line in 8b's format: L2's Core sweep is done, the fence is at zero, and the next step is L3.
- [ ] **Step 3: `core-text.md`.** Add two bullets:
  - "A marker is ignored on a line with an odd number of unescaped quotes, such as a verbatim string that ends in `\` beside another literal. Hoist such a literal to a const."
  - "The baseline is zero. A new sentence in Core fails the fence the day it is written. Key it, or mark it with a reason."

  Change the bullet that says the fence "holds the per-file count at its baseline" so it says the baseline is empty. Keep lines under 120 columns.
- [ ] **Step 4: Commit.** `docs(core-text): the fence stands at zero`
