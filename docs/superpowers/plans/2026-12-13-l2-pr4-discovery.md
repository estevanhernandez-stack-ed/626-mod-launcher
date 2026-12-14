# L2 PR 4: Discovery, identify, adoption and game shape, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence the discovery sweep, Identify my mods, the adoption review and the game-shape report show a
person comes from `CoreStrings.resx`, the English stays byte-identical, and the six files below leave the prose fence.

**Architecture:** All of this text is shown, never stored: the adoption review dialog's titles and details, the
status line Identify my mods writes (`IdentifyRunReport`), the name-search and downloads-folder notes folded into it,
and `GameShape.Notes`, which the setup dialog shows and the agent tool returns from `get_game_shape`. This is the PR
where the inline `n == 1 ? "" : "s"` plurals become real `CoreText.Plural` families. The tools are PR 2's and 3b's:
whole-sentence keys per branch, the real count into `Plural`, a noun phrase never spliced into a sentence (it becomes
one whole sentence per value instead), lists joined in code passed as one argument and carried to L6. The agent keeps
its English through `McpCulture.Pin`, and a test proves it for `get_game_shape`.

**Tech Stack:** .NET 10, C#, xUnit 2.9, `System.Resources.ResourceManager`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (*Order of work*, item 4).

**Starting point:** the fence counts 66 lines across these files: `Discovery/GameShape.cs` 23,
`Discovery/AdoptionReviewText.cs` 15, `Discovery/IdentifyRunReport.cs` 14, `Discovery/DiscoveryNameSearch.cs` 8,
`StaleLoaders.cs` 5, `Discovery/DiscoverySweep.cs` 1. The whole fence stands at 639 lines in 95 files.
`StaleLoaders` rides along because its sentences are part of `GameShape.Notes` (and the old-loader chip's detail):
converting the notes without it would leave the one English sentence in a translated list.

## Global Constraints

- Branch `feat/l2-pr4-discovery` off `master`. Conventional commits, area `core-text`.
- Commits end with the trailer of the model that wrote them (`Co-Authored-By: Claude Sonnet 5.5
  <noreply@anthropic.com>` for a Sonnet implementer, `Claude Opus 5.5` for the controller).
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Mcp build:
  `dotnet build src/ModManager.Mcp/ModManager.Mcp.csproj -v q -nologo`. App build:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -v q -nologo`. Never build the App while it
  runs.
- **CI runs the suite in Release, where a missing key returns its name instead of throwing.** Before a task's commit,
  also run the task's test filter in Release:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path <scratch> --filter <filter>`.
  Tests that find repo files by walking up from the output folder (ledger, fence, golden) fail there by construction:
  leave them out of the filter.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`. Never kill `ModManager.Mcp` or `ModManager.App`.
- The English a person sees is **byte-identical**. No copy edits ride along, including the visible "mod(s)" and
  "file(s)": a family whose English reads "(s)" keeps "(s)" in both forms, as 3b did. A pin that goes red is a
  conversion bug, never a reason to edit the pin.
- Follow `.claude/rules/core-text.md`: keys `<Surface>_<Thing>`, plural families `_one` / `_other`, no leading or
  trailing spaces, the real count into `Plural`, whole-sentence keys per branch, one ledger header per key.
- Surfaces: `Shape_` (GameShape), `StaleLoader_`, `Adoption_`, `Identify_`, `NameSearch_`. Add a prefix to
  `CoreTextKeyTests`' KeyLiteral list only where a key is built from a variable.
- Lists joined in code (loader names, the name search's disagreeing titles, the passes Identify did) are passed as
  one argument and carried to L6. The em-dashes and the "·" in today's English stay verbatim inside the values.
- Matchers that compare names (`DiscoverySweep`'s "mod organizer" check) are not prose: `// not-prose: <why>`.
- Lower the prose baseline in the same commit as each conversion: `MMB_UPDATE_BASELINE=1` for that one command only,
  then read the diff. Only the task's files may move, and only down.
- No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **The agent asks for a game's shape on a German Windows.** `get_game_shape` returns `GameShape.Notes`. Expected:
   English, byte-identical, because the agent tool pins the invariant culture; the setup dialog on the same machine
   reads the table. Pinned in Tasks 1 and 2.
2. **Identify my mods does one, two or all three passes** (adopted, named, filled in), with counts of 1 and of more.
   Expected: today's English for every combination, the joined clause capitalized once, "Your files were not moved."
   only when something was adopted, and each pass's plural from its own real count. Pinned in Tasks 1 and 4.
3. **A game whose mods were found by a lane the registration doesn't describe** (drift), for each of the four lanes.
   Expected: one whole sentence per lane, the lane's name inside the value, "file(s)" unchanged. Pinned in Tasks 1
   and 2.
4. **An adoption row matched by name with and without an author, and a row already covered by a file-hash match or a
   name match above it.** Expected: today's English for each, no "by" fragment or noun spliced in code. Pinned in
   Tasks 1 and 3.
5. **A loader older than the game's executable, with and without a release URL.** Expected: the same sentence in the
   strip's detail and in the shape notes, the date as today, and " The user marked loaders as checked against this
   build." appended only when it was. Pinned in Tasks 1 and 2.

---

### Task 1: Pin first, move nothing

**Files:** Create `tests/ModManager.Tests/Text/DiscoveryEnglishPinsTests.cs`; extend
`tests/ModManager.Tests/Text/SharedSurfacesStayEnglishForTheAgentTests.cs`. Tests only.

- [ ] Pin with `Assert.Equal` on the whole string, through the production entry points (`GameShape.Of`,
  `AdoptionReviewText.Headline`, `Detail`, `NameSearchAlso` and `CoveredNameMatch`, `IdentifyRunReport.Summarize` and `DownloadsFolderNote`,
  `DiscoveryNameSearch.Note(r, auto)`, `StaleLoaderReport.Sentences`), one test per branch:
  - `GameShape` notes: leftover files in a corrected-from folder (1 and 2 files), a missing declared location with and
    without a correction, a missing derived folder, the play-folder note, the loader-present note (1 and 2 loaders),
    every alignment (`NoMods`, `AllDisabled` at 1 and 2 mods, `Aligned`, `Partial`) and the drift line for each of the
    four mechanisms (ModEngine2, DirectInject, LooseRoot, scanner).
  - `StaleLoaders`: one stale loader with a URL and one without, and the "checked" suffix in the shape notes.
  - `AdoptionReviewText`: every title shape (loader, downloaded with and without a title, titled, not identified),
    every detail shape (loader, download, already named, md5, name match with and without an author, the default),
    the name-search agree and disagree lines (1 and 2 disagreeing titles), and the covered-by line for an md5 and a
    name coverer.
  - `IdentifyRunReport.Summarize`: each pass alone at counts 1 and 2; two passes (all three pairs); all three; nothing
    with and without `NothingHappenedLine`; stopped with nothing and stopped with something; dropped name matches at 1
    and 2; the notes appended in order. `DownloadsFolderNote`: truncated with and without a match, untruncated with no
    match, stopped (null).
  - `DiscoveryNameSearch`: rate-limited, stopped, the auto and manual "searched" lines, and the failed line at 1 and 2.
- [ ] Agent pin: under `UiCultureScope("de-DE")` with `PseudoTable` installed, `get_game_shape`'s `notes` are the
  plain English (no `[`), following the file's existing pattern.
- [ ] Where a branch can't be reached through a public entry point without a `src` change, list it in the report;
  the conversion task pins it at table level.
- [ ] Prove each group of pins can fail (change one expected character, watch it go red, restore). Commit
  `test(core-text): pin discovery and game shape's shown sentences`.

### Task 2: Game shape and stale loaders

**Files:** `Discovery/GameShape.cs`, `StaleLoaders.cs`, resx, ledger, baseline. Test:
`tests/ModManager.Tests/Text/DiscoveryReadsTheTableTests.cs` (create).

- The leftover line is a plural family on the real `leftover` count (`file` / `files`, correct English today).
- The missing declared location and its "The game's definition corrected it from '{was}'." are two keys joined with
  `" "`. The derived-folder line is one key.
- The drift line becomes one whole-sentence key per mechanism (`Shape_Drift_ModEngine2`, `_DirectInject`,
  `_LooseRoot`, `_Scanner`), each with today's lane name inside the value and the file count as `{0}`. `Describe`
  goes away. "file(s)" stays: each is a single key with the count as an argument, not a plural family, because both
  forms would read the same.
- `AllDisabled` keeps "mod(s)" the same way: one key, count as `{0}`.
- The loader-present line takes the names joined in code as `{0}` (L6 carry).
- `StaleLoaders`: one key with a URL, one without; the names, file names and dates as arguments, the date formatted
  exactly as `Day()` does today. The "checked" suffix in `GameShape` is its own key joined with `" "`:
  `sentence + " " + CoreText.Get("Shape_LoaderChecked")`, value "The user marked loaders as checked against this
  build.".
- [ ] Pseudo test per branch (`PseudoTable` + `UiCultureScope("de-DE")`, through `GameShape.Of`), watch each fail on
  the old code, convert, ledger every moved literal, baseline. Release filter run. The agent pin from Task 1 stays
  green. Commit `refactor(core-text): game shape and stale loaders read the table`.

### Task 3: Adoption review, name search and the sweep matcher

**Files:** `Discovery/AdoptionReviewText.cs`, `Discovery/DiscoveryNameSearch.cs`, `Discovery/DiscoverySweep.cs`,
resx, ledger, baseline. Test: extend `DiscoveryReadsTheTableTests.cs`.

- Titles: one key per shape, the name (and title) as arguments.
- The name-match detail becomes two whole keys, with and without an author (`by` goes away).
- The covered-by line becomes two whole keys, file-hash and plain match (`EvidenceNoun` goes away).
- The disagreeing titles stay joined in code as one argument (L6 carry). The agree line is a whole key.
- `DiscoveryNameSearch`: one key per sentence; the failed line is a plural family on `r.Failed` with today's "1
  couldn't…" / "{0} couldn't…" forms.
- `DiscoverySweep`'s "mod organizer" `IndexOf` is a matcher: `// not-prose: matched against a file name`.
- [ ] Pseudo test per branch, watch each fail, convert, ledger, baseline, Release filter. Commit
  `refactor(core-text): adoption review and name search read the table`.

### Task 4: Identify's run report

**Files:** `Discovery/IdentifyRunReport.cs`, resx, ledger, baseline. Test: extend `DiscoveryReadsTheTableTests.cs`.

- The three pass clauses become lowercase clause plural families on their own real counts
  (`Identify_Did_Adopted_one/_other` "adopted {0} mod" / "adopted {0} mods", `_Named`, `_Filled`). `S()` goes away.
- The join becomes two keys, `Identify_Did_Two` "{0} and {1}" and `Identify_Did_Three` "{0}, {1} and {2}", the
  joined clause capitalized once in code as today, then "." appended as today. Clause splicing and the code-side
  capital go on the L6 list: one sentence carrying up to three counts can't be a single plural family.
- "Stopped. Nothing was changed.", "Nothing was changed.", "Your files were not moved." and "Stopped early — run it
  again for the rest." are whole keys.
- Dropped name matches: one plural family on the real count, `_one` "1 name match was skipped — that mod was already
  named earlier in this run." and `_other` "{0} name matches were skipped — those mods were already named earlier in
  this run.". Check both against the Task 1 pins before committing.
- `DownloadsFolderNote`: one key per sentence.
- [ ] Pseudo test per branch including one, two and three passes, watch each fail, convert, ledger (a plural family
  whose singular has no `{0}` is pinned instead, per the rule), baseline, Release filter. Commit
  `refactor(core-text): identify's run report reads the table`.

### Task 5: Docs

- [ ] The spec's *Order of work*: mark 4 done with the fence count, and carry to L6 what it leaves: Identify's clause
  join and code-side capital, the loader names and disagreeing titles joined in code, and the "mod(s)" / "file(s)"
  forms kept byte-identical.
- [ ] `docs/roadmap.md`: a PR 4 line with the fence count.
- [ ] `.claude/rules/automation-ids.md` and `camelcase-json-on-disk.md` need nothing (no controls, no persisted shape).
- [ ] Suite green. Commit `docs(core-text): discovery and game shape done`.
