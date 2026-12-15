# L3c: Settings, end to end Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Settings shows no English literal of its own. Its XAML gets every string through `x:Uid`, its code asks `Loc`
by key, and a person reading English sees exactly the same text as before.

**Architecture:**
- A UIA walk of Settings is taken on the unconverted build first. The same walk runs at the end and must match it line
  for line.
- `Loc` is hardened first (L3b carry): a loader failure is logged once and is never mistaken for a missing key.
- Three fences arrive before any key: a per-file prose baseline for App C# (Core's scanner, App files), a check that
  every key code asks `Loc` for exists, and an App conversion ledger that proves each moved literal's English is
  unchanged.
- The attached-property `x:Uid` forms (`AutomationProperties.Name`, `ToolTipService.ToolTip`) are proven live on one
  control before the surface moves.
- Then the XAML moves, then the C# in two halves, then the after-walk.

**Tech Stack:** .NET 10, WinUI 3 / WinAppSDK 2.1.3 (MRT Core `ResourceLoader`, `x:Uid`), xUnit, PowerShell UIA
(`scripts/uia-lib.ps1`).

**Spec:** `docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md`, section *Settings, end to end*, its *Order of
work* L3b result and "Carries to L3c", and *Testing*. Also `.claude/rules/app-text.md`, `.claude/rules/core-text.md`
(the sentence rules apply to App keys too) and `.claude/rules/automation-ids.md`.

## Global Constraints

- Never run bare `dotnet test` or `dotnet build` at the repo root. Tests:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/l3c-art`. A live
  `ModManager.Mcp` locks the default output folders. Never kill it.
- Build the App only when `tasklist | grep -i ModManager.App` shows it is not running:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 --artifacts-path dist/l3c-app-<n>`, a new clean
  folder for every build after a XAML or `.resw` edit (stale generated code crashes at `Connect()`). Never kill the App.
  Close it through UIA `WindowPattern.Close()`.
- Live runs open Settings and read it. They never press Apply, Reset, Restore, Remove, Keep, hold, archive, Disconnect,
  Delete, the agent-tool Set up or Remove, or any other button that writes. They close Settings with Close.
- Tests never touch the real `%APPDATA%` or `%LOCALAPPDATA%`. Do not change the Windows region or display language.
- English stays byte-identical. Every moved literal is ledgered (Task 2's ledger), and the after-walk matches the
  before-walk.
- `AutomationId`s do not change. They are identity, not copy (`automation-ids.md`).
- Commits end with the session's model trailer. `.claude/rules/*.md` are force-added (`git add -f`).

## Rulings made in this plan

1. **The About credits are built in code, and Settings' XAML reaches `CountAll` 0, not 5.** The spec builds the
   credits sentence in code from one key with `{0}`, `{1}` and `{2}` link holes. The 3 repository names and URLs then
   live in a marked C# table, not in XAML. So the 5 kept literals the spec counted (3 names, 2 license runs) leave the
   XAML, and the licenses go inside the sentence key. Cost if wrong: the spec's 5 changes to 0, and a reviewer who
   wants the names in XAML moves 3 `Run`s back.
2. **Key names.** A code key is `Settings_<Thing>`, letters, digits and underscores only, never a dot: MRT reads a dot
   in a resource name as a path separator for `x:Uid` properties. An `x:Uid` is `Settings<Thing>` in PascalCase with
   no dot. Where a control's `AutomationId` has no dot, its `x:Uid` equals it.
3. **Byte identity is proven three ways.** The before/after UIA walk covers what renders. The App conversion ledger
   covers every moved literal, tooltips, placeholders and code-built status text included, which no walk reaches.
   Fence 2 and the key fence catch a misspelled `x:Uid` or key.
4. **The App C# fence is a per-file baseline over every `.cs` under `src/ModManager.App`, asserted by equality**, like
   fence 1 and like Core's before L2 finished. Settings' line goes to 0 here. L4 and L5 lower the rest.
5. **Lists built in code** (the excluded-file bits around `SettingsDialog.xaml.cs:361-366`) become one counted-phrase
   key per item, joined with `", "` in code. That join is a known L6 carry, recorded in the spec.
6. **Size units get whole-value keys** (`Settings_SizeKB` = `{0:0.#} KB`), not unit-only keys, so a language can put
   the unit where it belongs. The two `FormatSize` formats (`F1` GB, `F0` MB) get their own keys.
7. **`Loc` on a loader failure:** Debug throws `InvalidOperationException` naming the loader failure. Release logs one
   `loc` entry through `AppDiagnostics.Log` and returns the key. A missing key keeps its old behavior.

## Review Focus

1. **A misspelled `x:Uid` or code key.** Expected: fence 2 or the key fence goes red, the Debug build throws, and the
   after-walk shows the gap. Pinned in Tasks 2, 4 and 7.
2. **An attached-property `x:Uid` form that compiles but never applies** (`AutomationProperties.Name`,
   `ToolTipService.ToolTip`). Expected: the control keeps its English name, read through UIA. Proven in Task 3 before
   the surface moves.
3. **A count of 0, 1 or 21 in an English plural.** Expected: "0 games", "1 game", "21 games", as before. Pinned by
   the ledger and by the key fence demanding `_one` and `_other`.
4. **A literal with an escape or a special character** (`&amp;`, `…`, `—`, `\"`, a leading or trailing space).
   Expected: the table's English reproduces it exactly, and no value carries a leading or trailing space. Pinned by the
   ledger test.
5. **Status text in flows a live run must not press** (Remove, Restore, hold, archive). Expected: the same English as
   before. Pinned by the ledger only; the plan says so in the PR body.

---

### Task 1: The before-walk

**Files:**
- Create: `scripts/walk-settings-text.ps1`

**Interfaces:**
- Produces: `pwsh -NoProfile -File scripts/walk-settings-text.ps1 -Out <file>`. It needs the App running with the library
  shown. It opens Settings through `SettingsButton`, waits, and writes one line per element in the Settings dialog's
  subtree, in tree order: `ControlType<TAB>AutomationId<TAB>Name<TAB>Value` (Value from `ValuePattern` when the
  element has it, else empty). Then it closes Settings with its Close button and checks that no modal stays open
  (`Test-ModalOpen`). Exit code 0 on success, 1 on any failure.

- [ ] **Step 1: Write the script** on `scripts/uia-lib.ps1` (`Get-AppRoot`, `Find-ById`, `Invoke-Node`,
  `Get-ContentDialog`, `Test-ModalOpen`, `Wait-Idle`). Walk with the `ControlViewWalker`. Normalize nothing except line
  endings. A `try`/`finally` closes Settings even when the walk throws (`automation-ids.md`, "Restore the fixture in a
  `finally`").
- [ ] **Step 2: Build the unconverted App.** The branch has no conversion yet, so this is master's Settings.
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 --artifacts-path dist/l3c-app-1`.
- [ ] **Step 3: Run it twice.** Start the built exe, wait for `LibrarySearchBox`, run the walk to
  `dist/l3c-walk/before-1.txt`, close Settings, run it again to `before-2.txt`, then close the App through
  `WindowPattern.Close()`. Expected: the two files are identical. If they differ, find the unstable line (a time, a
  count that changes), and make the script drop that one element by `AutomationId` with a comment saying why. Repeat
  until two runs match. Copy the result to `dist/l3c-walk/before.txt`.
- [ ] **Step 4: Record the walk's size** in the report: line count, and the count of lines with a non-empty Name.
  Expected: well over 100 lines. A walk of under 50 lines did not reach the dialog.
- [ ] **Step 5: Commit** the script only (`dist/` is gitignored): `test(settings): a UIA text walk of Settings, taken
  before L3c moves a word`.

### Task 2: `Loc` hardened, and the three App fences

**Files:**
- Modify: `src/ModManager.App/Text/Loc.cs`
- Create: `tests/ModManager.Tests/Text/AppProseFenceTests.cs`, `tests/ModManager.Tests/Text/app-prose-baseline.txt`
- Create: `tests/ModManager.Tests/Text/AppLocKeysTests.cs`
- Create: `tests/ModManager.Tests/Text/AppConversionLedgerTests.cs`, `tests/ModManager.Tests/Text/app-conversion-ledger.txt`
- Modify: `.claude/rules/app-text.md`

**Interfaces:**
- Consumes: `CoreProseScanner.Count(string)` and `LooksLikeProse`, `ConversionLedgerTests.Segments(string)` (internal),
  `Catalogs.ReadTable(string)`, `XamlProseFenceTests`' repo-root helper and baseline idiom.
- Produces:
  - `Loc` with a loader that fails loudly (ruling 7).
  - `AppCodeScanner.Unkeyed(string source) → IReadOnlyList<(int Line, string Literal)>` in the test project: every
    string literal holding a letter that is not on a comment line, not on a line marked `// not-prose`, not on an
    `Argument*Exception` line, and not the first argument of a `Loc.Get(`, `Loc.Format(` or `Loc.Plural(` call. Used by
    Task 6.
  - The ledger format, which Tasks 3 to 6 append to.

- [ ] **Step 1: `Loc`.** Build the loader once, outside `TryGet`:
  ```csharp
  private static readonly Lazy<ResourceLoader?> Loader = new(Create);

  private static ResourceLoader? Create()
  {
      try { return new ResourceLoader(); }
      catch (Exception e)
      {
          AppDiagnostics.Log("loc", e);
  #if DEBUG
          throw new InvalidOperationException("The App's resource table could not be loaded.", e); // not-prose: Debug-only programmer error
  #else
          return null;
  #endif
      }
  }
  ```
  `TryGet` returns null when `Loader.Value` is null, and catches only the lookup's own failure. In Debug, `Lazy`
  rethrows the cached exception on every touch, which is what Debug wants. Read `AppDiagnostics` first for its exact
  signature.
- [ ] **Step 2: The App C# fence.** `AppProseFenceTests` mirrors `XamlProseFenceTests`: every `.cs` under
  `src/ModManager.App` (skip `obj/` and `bin/`), `CoreProseScanner.Count` per file, a per-file baseline
  `app-prose-baseline.txt` (`<relative path><TAB><count>`, sorted, nonzero lines only), equality, `MMB_UPDATE_BASELINE`
  to rewrite it, and the floors: at least 50 files scanned, sum above 0. A planted fixture: a temp `.cs` holding one
  sentence literal counts 1, and the same line marked `// not-prose: test` counts 0. Generate the baseline, read it,
  and report the total and `SettingsDialog.xaml.cs`'s line (89 expected).
- [ ] **Step 3: The key fence.** `AppLocKeysTests`:
  - Every `Loc.Get("K"`, `Loc.Format("K"` under `src/ModManager.App` has `K` in `Strings/en-US/Resources.resw`.
  - Every `Loc.Plural("K"` has `K_one` and `K_other`.
  - Every resw key without a dot is used by some `Loc` call (no dead code keys). A plural member (`K_one`,
    `K_few`, ...) counts as used when `Loc.Plural("K"` is called; reuse `CatalogFences`' plural-suffix rule. Keys with
    a dot are `x:Uid` keys, which fence 2 owns.
  - A `Loc` call whose key is not a string literal fails the test, naming the file and line: a computed key cannot be
    checked.
  - Fixtures, each RED first: a source calling `Loc.Get("Nope")` against an empty table names `Nope`; a
    `Loc.Plural("P"` with only `P_other` names `P_one`; a table key nothing calls is named.
  - Today the real tree has no `Loc` call and an empty table, so the real-tree test passes vacuously. The fixtures are
    the floor.
- [ ] **Step 4: The App conversion ledger.** `app-conversion-ledger.txt` takes `Key<TAB>literal` lines under a
  `# <file>` header, like Core's. `AppConversionLedgerTests` reads `Strings/en-US/Resources.resw`:
  - A key with a dot is an `x:Uid` key. The literal is the XAML attribute value as written, XML-decoded, and the table
    value must equal it exactly.
  - A key without a dot is a code key. The literal is the C# string body as written. The table's English, with its
    `{n}` holes replaced by the literal's own holes in order, must reproduce it, exactly as Core's
    `ConversionLedgerTests` does (reuse `Segments`).
  - A plural family ledgers both forms by hand, the way `core-text.md` says, when a form has no `{0}`.
  - A ledger key missing from the table fails, naming it.
  - Fixtures, each RED first: an `x:Uid` row whose table value differs by one character fails; a code row whose hole
    order differs fails; an `&amp;` in an XAML literal matches `&` in the table.
  - The real ledger is empty today and the test passes.
- [ ] **Step 5: `app-text.md`.** Add, in a few lines: code keys `Settings_<Thing>` with no dot, `x:Uid` dot-free and
  equal to a dot-free `AutomationId`; the three fences and the ledger; and that a surface is done when its
  `CountAll` (XAML) and `AppCodeScanner.Unkeyed` (C#) reach 0.
- [ ] **Step 6: Full suite, commit.** `feat(app-text): Loc fails loudly, and three fences before the first App key`.

### Task 3: The attached-property `x:Uid` forms, proven live

**Files:**
- Modify: `src/ModManager.App/SettingsDialog.xaml` (the `ContentDialog` element only)
- Modify: `src/ModManager.App/Strings/en-US/Resources.resw`
- Modify: `tests/ModManager.Tests/Text/app-conversion-ledger.txt`, `app-xaml-prose-baseline.txt`,
  `XamlProseFenceTests.cs` (the `CountAll` pin)
- Modify: `.claude/rules/automation-ids.md`

**Interfaces:**
- Produces: the proven key forms for `AutomationProperties.Name` and `ToolTipService.ToolTip`, written into
  `app-text.md` for Tasks 4 to 6.

- [ ] **Step 1: Move the dialog's own 3 strings.** On the `ContentDialog` root, add `x:Uid="SettingsDialog"` and
  remove `PrimaryButtonText`, `CloseButtonText` and `AutomationProperties.Name`. Add to the resw:
  - `SettingsDialog.PrimaryButtonText` = `Apply`
  - `SettingsDialog.CloseButtonText` = `Close`
  - `SettingsDialog.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` = `Settings`

  Ledger all 3.
- [ ] **Step 2: Move one tooltip** the same way, on the first control in `SettingsDialog.xaml` with
  `ToolTipService.ToolTip`. Key form: `<Uid>.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip`. Ledger it.
- [ ] **Step 3: Lower the counts.** Update the `CountAll` pin from 77 to 73. Regenerate fence 1's baseline and
  confirm only Settings' line moved.
- [ ] **Step 4: Build into a clean folder and walk.** Confirm `ModManager.App.pri` holds the keys: run
  `makepri dump` if the SDK has it, or else read it with the live walk. Run Task 1's walk to
  `dist/l3c-walk/t3.txt` and diff against `before.txt`. Expected: identical. Then hover the tooltip's control through
  UIA, or read its `HelpText`/tooltip with the walk, and confirm the English tooltip.
- [ ] **Step 5: If a form does not apply**, the walk shows an empty Name or the old tooltip is gone. Then set that
  property from code through `Loc` in the dialog's constructor (a code key, ledgered), and record the outcome in
  `automation-ids.md` and `app-text.md`. Either way, `automation-ids.md` gets one paragraph saying which form works,
  measured on which build.
- [ ] **Step 6: Full suite, commit.** `feat(settings): the dialog's own strings through x:Uid, proven live`.

### Task 4: Settings' XAML, every literal

**Files:**
- Modify: `src/ModManager.App/SettingsDialog.xaml`, `src/ModManager.App/SettingsDialog.xaml.cs` (the credits only)
- Modify: `Resources.resw`, the ledger, `app-xaml-prose-baseline.txt`, `XamlProseFenceTests.cs`

**Interfaces:**
- Consumes: the key forms proven in Task 3.

- [ ] **Step 1: List the 73 remaining literals** with `XamlProseScanner`'s rules (a quick script or a temporary test
  printing them). Put the list in the report.
- [ ] **Step 2: Every literal but the credits** moves to `x:Uid` (ruling 2 for names). Remove the attribute. Add the
  key. Ledger the value as written. One element can carry several keys under one `x:Uid`. Bound values
  (`{x:Bind}`, `{Binding}`, `{StaticResource}`) never move.
- [ ] **Step 3: The About credits** (`SettingsDialog.xaml:353-364`, ruling 1). Replace the `TextBlock`'s inlines with
  an empty `TextBlock` named `CreditsText`. Add one key, `Settings_Credits`:
  `Save editor format work based on community reverse-engineering. Credit to: {0} (MIT), {1} (Apache-2.0), {2} (MIT). Full license texts in THIRD_PARTY_NOTICES.md.`
  In the code-behind, a static table of the 3 `(name, url)` pairs, each line marked `// not-prose: repository name`.
  A method splits `Loc.Get("Settings_Credits")` on `{0}`, `{1}` and `{2}`, adds a `Run` for each text piece and a
  `Hyperlink` holding a `Run` with the name for each hole, in the order the holes appear. Ledger the key against the
  joined original runs (a hand-written row: the literal is the concatenation, with the 3 names as `{0}`..`{2}`), and
  note it in the ledger file as a composed row.
- [ ] **Step 4: Pins.** `CountAll` of `SettingsDialog.xaml` is now 0: change the pin and its comment. Regenerate fence
  1's baseline. Settings' line is gone. Fence 2 (every `x:Uid` has a key) is green on the real tree.
- [ ] **Step 5: Build clean and walk.** Diff `dist/l3c-walk/t4.txt` against `before.txt`. Expected: identical. The
  credits `TextBlock`'s text and its 3 hyperlinks read the same.
- [ ] **Step 6: Full suite, commit.** `feat(settings): every XAML string through x:Uid, credits built from one sentence`.

### Task 5: Settings' C#, first half (lines 1 to about 640)

**Files:**
- Modify: `src/ModManager.App/SettingsDialog.xaml.cs` (the archive, restore, hold and size code)
- Modify: `Resources.resw`, the ledger, `app-prose-baseline.txt`

- [ ] **Step 1: List the half's letter-bearing literals** with `AppCodeScanner.Unkeyed` from line 1 to the end of
  `Human` (about 640). Classify each: a sentence or label a person reads (key it), or an identifier, resource key,
  file name or format (mark it `// not-prose: <why>`). Put the classified list in the report.
- [ ] **Step 2: Convert** under `core-text.md`'s sentence rules, which bind App keys too:
  - The whole sentence in one key, data as `{0}`, `{1}`.
  - No leading or trailing space in a value. Join sentences with `" "` in code.
  - One key per branch.
  - The inline plurals (`{n} game{(n == 1 ? "" : "s")}` at about :154, :454, :536) become `Loc.Plural` families with
    the real count. A sentence with two counts takes a plural family on the first and a counted-phrase key on the
    second. Record it as an L6 carry in the report.
  - The excluded-file bits (about :361-366) follow ruling 5.
  - `Human` follows ruling 6. Check the `Human` in `ProfileReport` (Core) is not touched: it is Core's.
  - Each `ErrorRemedy.Describe(ex, "<English>")` fallback in the half is resolved first:
    `ErrorRemedy.Describe(ex, Loc.Format("Settings_X", name))`. A bare `Describe(ex)` stays.
  - Ledger every moved literal.
- [ ] **Step 3: Full suite.** `app-prose-baseline.txt` is regenerated, and only Settings' line falls. The key fence
  and the ledger are green.
- [ ] **Step 4: Commit.** `feat(settings): the archive, restore and hold text through Loc`.

### Task 6: Settings' C#, second half, and the zero

**Files:**
- Modify: `src/ModManager.App/SettingsDialog.xaml.cs` (from about line 640 to the end: backdrop, themes, accounts,
  agent tool, snapshots, leftovers)
- Modify: `Resources.resw`, the ledger, `app-prose-baseline.txt`
- Create: `tests/ModManager.Tests/Text/SettingsHasNoEnglishTests.cs`

- [ ] **Step 1: Write the failing test.** `SettingsHasNoEnglishTests`:
  - `AppCodeScanner.Unkeyed` of `SettingsDialog.xaml.cs` is empty. On failure it lists each line and literal.
  - `XamlProseScanner.CountAll` of `SettingsDialog.xaml` is 0.

  Run it. Expected: FAIL, listing the second half's literals.
- [ ] **Step 2: Convert the second half** under Task 5's rules. It includes:
  - the leftover-folder rows and their confirm flow (about :1054-1306), with its plurals at :1057 and :1237;
  - the 4 `ErrorRemedy.Describe(ex, $"Could not … {name}")` fallbacks;
  - `FormatSize` (ruling 6);
  - the `Saves`, `Mods` and `Settings` labels near :312, if they are display text.

  Ledger every moved literal.
- [ ] **Step 3: The test passes.** Settings' line leaves `app-prose-baseline.txt`. Full suite green.
- [ ] **Step 4: Commit.** `feat(settings): the last English literal leaves Settings`.

### Task 7: The after-walk, and the live proof

**Files:**
- Modify: `docs/smoke-tests/pending.md`

- [ ] **Step 1: Build Debug clean** (`dist/l3c-app-7`). In Debug, a missing code key throws, so a typo crashes here
  instead of showing a raw key.
- [ ] **Step 2: Walk.** Run the App, run the walk to `dist/l3c-walk/after.txt`, close Settings, close the App.
  Expected: `after.txt` equals `before.txt`, byte for byte. Any difference is a finding: fix it, rebuild clean, re-walk.
- [ ] **Step 3: Release too.** Build Release clean (`-c Release`, `dist/l3c-app-7r`), walk, compare. Expected:
  identical. Read `app-errors.log`'s size before and after both runs. Expected: no new `loc` entry.
- [ ] **Step 4: Smoke entries** under `## Settings in Loc (L3c)`:
  - The Velopack and Store builds open Settings and read the same English as `before.txt` (run the walk script).
  - Settings' write flows, which a smoke run may press on a throwaway setup only: archive, restore, hold, the
    leftover Remove confirm. Expected: the same status text as before L3c.
- [ ] **Step 5: Commit.** `docs(smoke): Settings in Loc`.

### Task 8: Docs

- [ ] **Step 1: Spec.** In *Order of work*, mark L3c done with this plan's path and a short result paragraph: key
  counts (x:Uid and code), the walk's line count and result, the attached-property outcome, and ruling 1's change
  of the target from 5 to 0 (amend the *Settings, end to end* paragraph and the exit criterion in place).
- [ ] **Step 2: Roadmap.** An L3c line in the L3a/L3b format. L3 is done.
- [ ] **Step 3: `app-text.md`** stays the rule, with the attached-property forms and the done-test. Keep it near 35
  lines.
- [ ] **Step 4: Commit.** `docs(l3c): Settings speaks from the table`.
