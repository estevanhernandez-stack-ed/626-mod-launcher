# L4: the WinUI writer, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Vibe-Lingual gains a `winui-resw` writer, and 626 gains the glue that turns its output into 626's records,
proven by a zero-write dry run over 626's remaining XAML.

**Architecture:** Two repos. Tasks 1 to 5 are in Vibe-Lingual (`C:\Users\estev\Projects\Vibe-Lingual`, Node, jest),
on branch `feat/winui-resw` cut from `docs/winui-stack-design`. Tasks 6 to 8 are in 626, on branch `feat/l4-winui-glue`
cut from `docs/l4-spec`. The writer is a new adapter behind the existing seam, beside `wpf-resx`; it reuses the shared
XAML tokenizer. 626's side never edits XAML in L4.

**Tech Stack:** Node ESM + jest (`npm test` in `plugins/vibe-lingual`); .NET 10 xUnit and PowerShell 7 in 626.

**Specs:** `Vibe-Lingual/docs/2026-12-14-winui-stack-design.md` (KTD-8) and
`626-mod-launcher/docs/superpowers/specs/2026-12-14-l4-winui-writer-design.md`.

## Global Constraints

- **Do not run `vibe-lingual extract` on 626 without `--dry-run` in L4.** No 626 XAML or `.resw` changes in L4.
- Vibe-Lingual: the JS and WPF fixtures' outputs stay byte-identical; the full jest suite stays green
  (`cd plugins/vibe-lingual && npm test`). No new npm dependency.
- Vibe-Lingual tests live in `plugins/vibe-lingual/tests/*.test.mjs`; fixtures under `tests/fixtures/`. The
  `wpf-app` fixture has untracked `bin/` and `obj/` residue: never commit it.
- 626: never bare `dotnet test`/`dotnet build` at the repo root. Tests:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/scratch-art`.
  Never kill ModManager.App or ModManager.Mcp.
- Files 626 writes are camelCase JSON (`.vibe-lingual/config.json` included).
- A `.` never appears in an `x:Uid`. Two elements never share a key. A Uid collision is staged, never suffixed.
- Attached-property key forms, verbatim:
  `<Uid>.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` and
  `<Uid>.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip`.
- Commits: conventional; end with the model's `Co-Authored-By` line. No push, no merge without Este.

## Review Focus

1. **A WinUI project that WPF's detect would have claimed.** Expected: `winui-resw`, never `wpf-resx`. Task 1.
2. **An element with two display properties and an existing `x:Uid`.** Expected: one Uid, both keys under it, the
   existing Uid kept. Task 4.
3. **An attribute value with entities (`&amp;`, `&#x2026;`) or a `{}` escape.** Expected: the `.resw` value is the
   decoded text; the manifest `literal` is as written. Tasks 4 and 5.
4. **A second run on converted XAML.** Expected: no file changed, no entry added, no backup batch. Task 5.
5. **Two elements in one file whose policy names collide** (same `x:Name`-less shape and value). Expected: the second
   is staged with reason `uid-collision`, the first converts. Task 3.

---

### Task 1: Detect WinUI before WPF (Vibe-Lingual)

**Files:**
- Modify: `plugins/vibe-lingual/engine/detect.mjs` (the WPF arm near line 336)
- Modify: `plugins/vibe-lingual/schemas/inventory.schema.json` (optional `stack: 'winui'`, `winui` object)
- Create: `plugins/vibe-lingual/tests/fixtures/winui-app/FixtureWinUi.csproj` and one `Views/MainPage.xaml`
- Create: `plugins/vibe-lingual/tests/detect-winui.test.mjs`

**Interfaces:**
- Produces: `detection.app.stack === 'winui'`; `detection.app.winui = { csprojFiles: string[], xamlFileCount: number,
  reswFiles: string[] }`; `existingI18n.lib === 'resw'` when a `Strings/<culture>/Resources.resw` exists.

- [ ] **Step 1: Write the failing tests.** The fixture `.csproj` carries `<UseWinUI>true</UseWinUI>` and
  `<TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>`. Tests: `detect(winuiApp).app.stack === 'winui'`;
  `resolveAdapter(detection)` is not `wpf-resx` (it resolves to a not-yet-implemented result until Task 5);
  `existingI18n.lib === 'resw'` with a `Strings/en-US/Resources.resw` in the fixture; the `wpf-app` fixture still
  detects `wpf`.
- [ ] **Step 2: Run; expect FAIL** (`stack` is `wpf`).
- [ ] **Step 3: Implement.** A `WINUI_CSPROJ_MARKER_RE = /<UseWinUI>\s*true\s*<\/UseWinUI>/i` check runs before
  `WPF_CSPROJ_MARKER_RE`, under the same "JS probes found nothing" gate. List `.resw` files the way the WPF arm lists
  `.resx`. Extend the schema; `schemaVersion` stays 1.
- [ ] **Step 4: Full suite green.** WPF and JS detection unchanged.
- [ ] **Step 5: Commit.** `feat(detect): WinUI is its own stack, checked before WPF (KTD-8)`.

### Task 2: The scanner learns WinUI (Vibe-Lingual)

**Files:**
- Modify: `plugins/vibe-lingual/engine/scan-xaml.mjs`
- Modify: `plugins/vibe-lingual/tests/fixtures/winui-app/Views/MainPage.xaml`, add `Views/SettingsDialog.xaml`
- Create: `plugins/vibe-lingual/tests/scan-winui.test.mjs`

**Interfaces:**
- Consumes: Task 1's detection.
- Produces: `scanXamlFileDetailed` sites gain `uid` (the element's `x:Uid` or null), `automationId` (a literal
  `AutomationProperties.AutomationId`, null when absent or a binding), `inDataTemplate` (boolean), `elementName`
  and `property` (the display property name, attached ones in full: `AutomationProperties.Name`,
  `ToolTipService.ToolTip`). `scan()` dispatches to the XAML scanner on `stack === 'winui'` as on `wpf`.

- [ ] **Step 1: Failing tests.** One fixture row per new display property: `PrimaryButtonText`,
  `SecondaryButtonText`, `CloseButtonText` and `Title` on `ContentDialog`; `OnContent`, `OffContent` and `Header` on
  `ToggleSwitch`; `Content` on `NavigationViewItem`; `Label` on `AppBarButton`; `Description`. Plus: a site's `uid`,
  `automationId` (literal vs `{x:Bind}`), and `inDataTemplate`. The WPF fixture's inventory is unchanged
  (snapshot-equal).
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Implement.** Extend the whitelist; track the element's attributes when it opens so each site carries
  `uid` and `automationId`; track `DataTemplate` depth on the element stack.
- [ ] **Step 4: Full suite green; WPF inventory byte-identical.**
- [ ] **Step 5: Commit.** `feat(scan-xaml): WinUI display properties and per-site identity`.

### Task 3: The Uid naming policy (Vibe-Lingual)

**Files:**
- Create: `plugins/vibe-lingual/engine/adapters/winui-resw/uid.mjs`
- Create: `plugins/vibe-lingual/tests/winui-uid.test.mjs`

**Interfaces:**
- Consumes: Task 2's site fields.
- Produces: `class UidRegistry { constructor({ policy, prefix, existingKeys }) ; uidFor(site, element) → { uid } |
  { staged: reason } }`. `policy` is `'automationId-first' | 'generated'`. `prefix` defaults to
  `defaultPrefix(relPosix)`: the file's base name with a trailing `View`, `Dialog`, `Page` or `Window` removed.
  `existingKeys` is the set of keys already in the `.resw`.

- [ ] **Step 1: Failing tests.**
  - An element with an `x:Uid` keeps it.
  - `automationId-first`: a literal dot-free id is the Uid; a dotted id (`SettingsGroup.appearance`) or a bound id
    falls through to `<prefix><Thing>`.
  - `<Thing>` is PascalCase of `x:Name`, else of the first 3 words of the element's first display value
    (`Content="Check my library"` on a Button with no name or id → `<prefix>CheckMyLibrary`). Letters and digits
    only.
  - `generated` ignores the id.
  - The same element asked twice returns the same Uid (one Uid per element).
  - A second element producing an existing Uid, or a Uid that is already a key prefix in `existingKeys` for another
    element, returns `{ staged: 'uid-collision' }`. Never a numeric suffix.
  - A Uid never contains `.`.
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Implement** `uid.mjs`.
- [ ] **Step 4: Green.**
- [ ] **Step 5: Commit.** `feat(winui-resw): the Uid naming policy`.

### Task 4: The transform (Vibe-Lingual)

**Files:**
- Create: `plugins/vibe-lingual/engine/adapters/winui-resw/transform.mjs`
- Create: `plugins/vibe-lingual/tests/winui-transform.test.mjs`
- Modify: fixture XAML as needed for every case below

**Interfaces:**
- Consumes: `scanXamlFileDetailed`, `UidRegistry`.
- Produces: `transformWinUiSource(text, relPosix, { registry }) → { newText, entries, staged, changed }`.
  `entries`: `{ key, value, literal, file, line, kind, property }`, where `value` is the decoded text and `literal`
  the attribute value as written (a `{}` escape prefix stripped from both). `staged`: `{ file, line, kind, text,
  reason }`, reasons: `inline-content`, `property-element`, `uid-collision`, `bound-uid`, `not-sole-content`,
  `no-text-property`.

- [ ] **Step 1: Failing tests.**
  - A display attribute: removed; the element gains `x:Uid="<uid>"` once; entry key `<uid>.<Property>`.
  - Two display attributes on one element: one `x:Uid`, two entries.
  - An element that already has `x:Uid`: no second `x:Uid`, keys under the existing one.
  - Attached properties: keys use the two bracketed forms from Global Constraints, verbatim.
  - Sole text content of `TextBlock`/`Button`/`CheckBox`: content removed, element self-closes, entry
    `<uid>.Text` or `.Content`.
  - A `DataTemplate` site converts.
  - Entities: `Text="Save a copy&#x2026;"` gives value `Save a copy…` and literal `Save a copy&#x2026;`.
  - Each staging reason, one case each (a `TextBlock` holding a `Run` and a `Hyperlink` → `inline-content`).
  - Idempotence: transforming `newText` again yields `changed: false`, no entries.
  - Bindings (`{x:Bind}`, `{Binding}`, `{StaticResource}`) are never touched.
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Implement.** Same back-to-front span editing as `wpf-resx/transform.mjs`. Remove an attribute with its
  leading whitespace. Insert `x:Uid` as the element's first attribute after its name. Preserve the file's line endings.
- [ ] **Step 4: Green.**
- [ ] **Step 5: Commit.** `feat(winui-resw): the x:Uid transform, staging what it cannot name`.

### Task 5: The .resw writer, the manifest and the driver (Vibe-Lingual)

**Files:**
- Create: `plugins/vibe-lingual/engine/adapters/winui-resw/{resw.mjs,extract.mjs,wire.mjs,index.mjs}`
- Modify: `plugins/vibe-lingual/engine/adapters/index.mjs` (register after `wpf-resx`)
- Modify: `plugins/vibe-lingual/engine/cli.mjs` (stack dispatch for `winui`, flags `--uid-policy`, `--manifest`)
- Modify: `plugins/vibe-lingual/schemas/config.schema.json` (`winui: { uidPolicy, uidPrefix: {<file>: prefix},
  resw }`)
- Modify: `plugins/vibe-lingual/engine/adapters/adapter.contract.md` (note: WinUI's `emitParityTest` and `emitGuard`
  stand down by design)
- Create: `plugins/vibe-lingual/tests/winui-resw.test.mjs`

**Interfaces:**
- Consumes: Tasks 1 to 4.
- Produces: `extractWinUi(appRoot, inventory, { dryRun, uidPolicy, uidPrefix, resw, manifestPath }) → { files,
  entries, staged, manifest, batchId }`. Manifest rows: `{ key, literal, file, line, kind, property }`, written to
  `manifestPath` as JSON (camelCase), also in dry run. `winuiReswAdapter = { id: 'winui-resw', implemented: true,
  matches: d => d?.app?.stack === 'winui', wire, transform: transformWinUiSource, extractWinUi, emitParityTest,
  emitGuard }`, the last two returning `{ standDown: true, reason }`.

- [ ] **Step 1: Failing tests.**
  - `resw.mjs`: emit and parse round-trip; merge in key order; a duplicate key with a different value is refused; the
    same input writes the same bytes.
  - `extractWinUi` on a copy of the fixture: files rewritten, `.resw` merged, manifest written; a second run changes
    no file, adds no entry and opens no backup batch.
  - `--dry-run`: every source byte-identical, no `.resw` written, no backup batch, manifest still written.
  - `resolveAdapter` on the WinUI fixture returns `winui-resw`; on `wpf-app` still `wpf-resx`.
  - `wire()` with an existing `Resources.resw` returns no files and a note.
  - The CLI: `vibe-lingual extract <root> --inventory <p> --dry-run --manifest <out>` on the WinUI fixture exits 0
    and prints a summary line `N file(s) would change, M entrie(s), K site(s) staged`.
- [ ] **Step 2: Run; expect FAIL.**
- [ ] **Step 3: Implement.** Reuse `backup.mjs` the way `wpf-resx/extract.mjs` does. Read config defaults from
  `.vibe-lingual/config.json` when flags are absent.
- [ ] **Step 4: Full suite green; WPF and JS fixtures byte-identical.**
- [ ] **Step 5: Commit.** `feat(winui-resw): the resw writer, the conversion manifest and the extract driver`.

### Task 6: 626's config and the manifest glue (626)

**Files:**
- Create: `.vibe-lingual/config.json`
- Create: `scripts/apply-xaml-manifest.ps1`
- Create: `tests/ModManager.Tests/Text/ApplyXamlManifestTests.cs` and `tests/ModManager.Tests/Text/Fixtures/xaml-manifest.json`

**Interfaces:**
- Consumes: Task 5's manifest shape.
- Produces: `pwsh scripts/apply-xaml-manifest.ps1 -Manifest <path> [-Ledger <path>] [-Baseline <path>] [-Report
  <path>]`. Exit 0 on success; non-zero with a message on a repeated key.

- [ ] **Step 1: Write the config.** camelCase: `{ "winui": { "uidPolicy": "automationId-first", "uidPrefix": {
  "src/ModManager.App/MainWindow.xaml": "Main", "src/ModManager.App/LibraryView.xaml": "Library",
  "src/ModManager.App/Tools/ToolsPanel.xaml": "Tools" }, "resw": "src/ModManager.App/Strings/en-US/Resources.resw" } }`
  plus whatever required keys `config.schema.json` demands (read it; fill them honestly for a WinUI app).
- [ ] **Step 2: Failing test.** `ApplyXamlManifestTests` copies the fixture manifest, a fixture ledger and a fixture
  baseline to a temp folder, runs the script with `pwsh -NoProfile -File`, and checks: rows appended under
  `# <file>` headers as `Key<TAB>literal` in manifest order; a key already in the ledger makes the script exit
  non-zero and write nothing; a second run on the same manifest changes nothing; the staged report lists each staged
  site. The baseline step is tested with an injected count (`-BaselineCounts <json>`) so the test needs no scanner run.
- [ ] **Step 3: Run; expect FAIL.**
- [ ] **Step 4: Implement the script.** Ledger rows and the staged report as tested. The baseline: given
  `-BaselineCounts`, set or remove each file's line; without it, compute counts by running
  `dotnet test ... --filter XamlProseFenceTests` with `MMB_UPDATE_BASELINE=1` and `--artifacts-path` to a scratch
  folder on a scratch copy of the baseline, then copy only the manifest files' lines across. Never write the
  regenerated baselines in place.
- [ ] **Step 5: Full suite green.** Commit: `feat(l4): the XAML manifest glue and 626's writer config`.

### Task 7: The dry run on 626 (both repos)

**Files:**
- Create: `docs/superpowers/research/2026-12-14-l4-winui-dry-run.md` (626)
- Modify: Vibe-Lingual engine files only if the dry run finds a writer gap (with a failing test first)

- [ ] **Step 1: Hash every 626 XAML file** (`git ls-files '*.xaml' | xargs sha256sum > <scratch>/before.sha`).
- [ ] **Step 2: Run** `node <Vibe-Lingual>/plugins/vibe-lingual/engine/cli.mjs detect` and `scan` on 626, then
  `extract --dry-run --manifest <scratch>/l4-manifest.json`. Expected: stack `winui`, adapter `winui-resw`.
- [ ] **Step 3: Prove zero writes.** Hashes equal, `git status` shows only what was there before, no `.resw` change.
- [ ] **Step 4: Reconcile.** Per file: would-change, keys, staged sites with reasons. Compare the total to
  `XamlProseScanner.CountAll`'s 493 (per file, from a throwaway test print). Explain every gap in a table.
- [ ] **Step 5: Fix writer gaps.** A false positive or miss that is a writer bug gets a failing fixture test in
  Vibe-Lingual, the fix, and a re-run of Step 2. A judgment site stays staged. Record each in the doc.
- [ ] **Step 6: Run the glue on the dry-run manifest against scratch copies** of the ledger and baseline, to show it
  works on real data. Nothing in 626 is written.
- [ ] **Step 7: Commit** the record (626) and any writer fixes (Vibe-Lingual):
  `docs(l4): the WinUI writer's dry run on 626`.

### Task 8: Docs (both repos)

- [ ] **Step 1: Vibe-Lingual.** `docs/2026-12-14-winui-stack-design.md` gets a short *Outcome* section with the dry
  run's numbers. `plugins/vibe-lingual/README.md` names the `winui` stack and the `winui-resw` adapter.
- [ ] **Step 2: 626 roadmap.** The L4 line marked done with the record's numbers and both specs' paths. L5 is next.
- [ ] **Step 3: 626 spec.** *Status* becomes done; link the dry-run record.
- [ ] **Step 4: Commit** in each repo: `docs(winui): outcome` and `docs(l4): the writer is ready for L5`.
