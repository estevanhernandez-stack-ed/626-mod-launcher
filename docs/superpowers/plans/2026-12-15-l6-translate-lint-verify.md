# L6: translate, lint, verify — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ship complete German, Russian and Simplified Chinese catalogs for the App and Core tables. Each one is generated from reviewed JSON and gated by fences, and stays invisible until L8.

**Architecture:** Five PRs.

- **L6a** rewrites the grammar carries into translatable keys, adds a Core list helper, and adds fence 9 (argument counts).
- **L6b** adds `tools/L10n`, a C# console tool: `todo`, `merge`, `generate`, `export`, `apply`. It also adds fence 8 (stale translations), the glossary, the voice brief and the 626 review rules, and runs the verifier probe.
- **L6c, L6d, L6e** translate one culture each, through Sonnet workers, Opus review and the verifier (or its Opus fallback).

**Tech stack:** .NET 10, C#, xUnit, System.Text.Json, System.Xml.Linq. Translation Verification MCP (`mcp__claude_ai_Translation_verification__*`).

**Spec:** `docs/superpowers/specs/2026-12-15-l6-translate-lint-verify-design.md` (approved 2026-12-15).

## Global constraints

- **Building and testing:**
  - Never run bare `dotnet test` or `dotnet build` at the repo root. Use `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj` and `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`.
  - For the Release suite, add `-c Release --artifacts-path dist/scratch-art`. `ModManager.Mcp` holds the Release DLLs open.
  - Before building the App, stop it, and delete `src/ModManager.App/obj` and `bin` after any XAML or `.resw` edit.
- **On-disk files:**
  - Every JSON file the tool writes is camelCase (`.claude/rules/camelcase-json-on-disk.md`) and has a round-trip test asserting a camelCase key.
  - JSON writes Cyrillic and CJK as-is, never `\uXXXX`. Use `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`. These files are read by people, never served.
- **Text rules:**
  - Core sentences follow `.claude/rules/core-text.md`. App sentences follow `.claude/rules/app-text.md`.
  - A rewritten key keeps its English output for every case that was already correct. Where old English was wrong ("1 games"), the PR lists each change.
  - String comparisons name their comparison (`.claude/rules/globalization.md`).
- **Culture tags:** `de-DE`, `ru-RU`, `zh-Hans`.
  - App tables go to `src/ModManager.App/Strings/<tag>/Resources.resw`.
  - Core tables go to `src/ModManager.Core/Text/CoreStrings.<tag>.resx`.
  - JSON goes to `docs/l10n/<tag>/app.json` and `docs/l10n/<tag>/core.json`.
- **Stays as it is:**
  - `UiLanguage.Shipped`, the manifest `Resource` list and `ShippedUiLanguage` stay `en-US`.
  - The agent tool stays English.
- **Translation routing:**
  - Sonnet translates App keys.
  - Opus translates Core keys with prefixes `SafeClear`, `Restore`, `RestorePoint` and `Refusal`, plus every key whose name ends in `Refused` or `Reason`.
  - Opus reviews every chunk.
- **Commits and PRs:**
  - Commits are conventional and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Sonnet workers use `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`.
  - One PR per L6 step, off `master`, branch `feat/l6a-carries`, `feat/l6b-pipeline`, `feat/l6c-de`, `feat/l6d-ru`, `feat/l6e-zh`.
- **Decisions:** log every fork with `manage_decisions log`, projectId `DP1YCsh7iAN1yAiR8sAd`, origin `Neb · Claude Code`.

## Review focus

1. **A plural call with a pass-through `args` array.** Fence 9 cannot count a forwarded array. It must skip that site and report it, never count it wrong. Pinned in Task 2.
2. **A translation that contains `<`, `&` or a newline.** The generator must write a valid `.resw`, and the value read back must equal the JSON text exactly. Pinned in Task 9.
3. **An English value edited after translation.** The `todo` command and fence 8 must both report the key as stale, and `generate` must refuse. Pinned in Tasks 9, 10 and 12.
4. **A verifier quote that appears twice in one entry.** `apply` must refuse that fix, not pick one. Pinned in Task 11.
5. **A list of one item or zero items.** `CoreText.List` returns the item, or an empty string, and never a dangling "and". Pinned in Task 3.

---

# L6a: the carries (branch `feat/l6a-carries`)

### Task 1: The carries inventory

**Files:**
- Create: `docs/superpowers/research/2026-12-15-l6-carries.md`

**Interfaces:**
- Produces: a table that Tasks 4 to 7 work from, one row per site, with these columns: `#`, `file:line`, `key(s)`, `class` (`plural`, `splice`, `fragment`, `list`, `unit`, `counted`, `paragraph`), `fix`, `accepted` (yes/no).

- [ ] **Step 1: Collect the recorded carries.** Read every "Carried to L6" sentence in `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (12 entries). Also read every line containing `L6` in `docs/cart-runs/2026-12-15-l4-l5-626/decisions.md` (11 entries). Resolve each to file:line sites in `src/`.
- [ ] **Step 2: Sweep for what the records missed.**

```bash
cd C:/Users/estev/Projects/626-mod-launcher
grep -rn --include=*.resw --include=*.resx -E '\(s\)' src | grep '<value>'
grep -rn --include=*.cs -E 'string\.Join\("(, |; | and | or )"' src | grep -v 'not-prose'
grep -rn --include=*.cs -E '(Loc|CoreText)\.(Get|Format|Plural)\([^)]*\)\s*\+\s*' src
grep -rn --include=*.cs -E '\+\s*(Loc|CoreText)\.(Get|Format|Plural)\(' src
grep -rn --include=*.cs -E 'Aggregate\(\(a, b\) =>' src
```

Each hit becomes a row, or an `accepted` row with a reason. Data joins (paths in a log, ids) are not carries. Record them as `accepted: data` so the next reader does not re-check them.

- [ ] **Step 3: Classify.** Use the spec's table, "L6a: the carries". `counted` and `paragraph` rows are `accepted: yes`, with the spec as the reason.
- [ ] **Step 4: Commit.**

```bash
git add docs/superpowers/research/2026-12-15-l6-carries.md
git commit -m "docs(l6a): the carries inventory"
```

### Task 2: Fence 9, arguments match the holes

**Files:**
- Create: `tests/ModManager.Tests/Text/ArgumentCountScanner.cs`
- Create: `tests/ModManager.Tests/Text/ArgumentCountFenceTests.cs`

**Interfaces:**
- Consumes: `Catalogs.AppCultures(root)["en-US"]`, `Catalogs.CoreCultures(root)["en-US"]`, `AppProseFenceTests.CsFiles(root)` (App `.cs` files), and Core's file list (`src/ModManager.Core/**/*.cs`).
- Produces: `ArgumentCountScanner.Sites(string path, string source) -> IEnumerable<CallSite>`, and `ArgumentCountScanner.Problems(IEnumerable<CallSite>, appTable, coreTable) -> List<string>`.

- [ ] **Step 1: Write the failing tests.**

```csharp
using ModManager.Tests.Text;
using Xunit;

public class ArgumentCountFenceTests
{
    private static readonly Dictionary<string, string> App = new()
    {
        ["A_Two"] = "{0} and {1}",
        ["A_Count_one"] = "1 file",
        ["A_Count_other"] = "{0} files in {1}",
    };
    private static readonly Dictionary<string, string> Core = new() { ["C_One"] = "Found {0}." };

    private static List<string> Check(string src) =>
        ArgumentCountScanner.Problems(ArgumentCountScanner.Sites("x.cs", src), App, Core);

    [Fact] public void A_matching_format_passes() => Assert.Empty(Check("""var s = Loc.Format("A_Two", a, b);"""));
    [Fact] public void A_missing_argument_fails() => Assert.Single(Check("""var s = Loc.Format("A_Two", a);"""));
    [Fact] public void An_extra_argument_fails() => Assert.Single(Check("""var s = CoreText.Format("C_One", a, b);"""));
    [Fact] public void A_plural_counts_n_as_hole_zero() => Assert.Empty(Check("""var s = Loc.Plural("A_Count", n, where);"""));
    [Fact] public void A_plural_missing_its_second_argument_fails() => Assert.Single(Check("""var s = Loc.Plural("A_Count", n);"""));
    [Fact] public void Commas_inside_strings_calls_and_lambdas_do_not_split() =>
        Assert.Empty(Check("""var s = Loc.Format("A_Two", F(x, y), $"{a}, {b}");"""));
    [Fact] public void A_forwarded_args_array_is_skipped_not_counted() =>
        Assert.Empty(Check("""string M(params object?[] args) => Loc.Format("A_Two", args);"""));
    [Fact] public void A_spread_is_skipped_not_counted() => Assert.Empty(Check("""var s = Loc.Format("A_Two", ..parts);"""));
    [Fact] public void A_keyed_exception_with_a_collection_counts_its_items() =>
        Assert.Single(Check("""throw new CoreUserException("C_One", [a, b]);"""));

    [Fact]
    public void The_real_tree_has_no_mismatch()
    {
        var (sites, problems) = ArgumentCountScanner.RealTree();
        Assert.True(sites > 300, $"Only {sites} call sites were checked; the scanner is broken.");
        Assert.True(problems.Count == 0, string.Join("; ", problems));
    }
}
```

- [ ] **Step 2: Run them and watch them fail.**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter ArgumentCountFenceTests`
Expected: compile error, because `ArgumentCountScanner` does not exist.

- [ ] **Step 3: Write the scanner.**

Each call site is found by this pattern, and keyed exceptions by the second one:

```csharp
private static readonly Regex Call = new(
    @"\b(?<api>Loc|CoreText)\s*\.\s*(?<m>Format|Plural|FormatInvariant|PluralInvariant)\s*\(",
    RegexOptions.Compiled);
private static readonly Regex Thrown = new(
    @"\bnew\s+(?<t>Core\w*Exception)\s*\(\s*""(?<key>[A-Za-z0-9_.]+)""\s*,\s*\[",
    RegexOptions.Compiled);
```

`SplitArgs(source, openIndex)` walks from the open bracket to its match and returns the top-level argument texts.

- It tracks depth over `(`, `[` and `{`.
- It skips `//` and `/* */` comments, char literals, regular strings (with `\` escapes), verbatim strings (`@"` with `""`), and raw strings (a run of 3 or more `"`, closed by the same run).
- In an interpolated string (`$"`, `$@"`, `@$"`), a single `{` enters code until its matching `}`, and `{{` stays text.

Rules:

- The key is argument 0 when it is a plain string literal. A non-literal key is not a site.
- `Loc` reads the App table. `CoreText` and keyed exceptions read the Core table.
- **Holes** are the maximum `{n}` index plus 1 over the value, or over every `<key>_<category>` value for a plural (`\{(\d+)` with ordinal parsing).
- **Supplied arguments:**
  - Format calls supply `args - 1`.
  - Plural calls supply `args - 2 + 1`, because the count is `{0}`.
  - A thrown exception supplies the item count of the collection expression.
- **Skip** when the extra arguments are exactly one identifier named `args`, or when any argument starts with `..`. Count skipped sites in the report, not in the problems.
- **Problem format:** `"<path>:<line> <key>: <supplied> argument(s) for <holes> hole(s)"`.

`RealTree()` reads both English tables, scans App `.cs` and Core `.cs` (excluding `obj` and `bin`), and returns `(siteCount, problems)`.

- [ ] **Step 4: Run all tests.**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter ArgumentCountFenceTests`
Expected: all pass. If `The_real_tree_has_no_mismatch` fails, each problem is a real bug: fix the call site, not the scanner. The L5 review found 0 mismatches in 437 calls, so expect 0 or a few from thrown exceptions.

- [ ] **Step 5: Commit**, then mark the dashboard task done after the PR merges.

```bash
git add tests/ModManager.Tests/Text/ArgumentCountScanner.cs tests/ModManager.Tests/Text/ArgumentCountFenceTests.cs
git commit -m "test(text): fence 9, every Loc and CoreText call supplies its holes"
```

### Task 3: `CoreText.List`

**Files:**
- Modify: `src/ModManager.Core/Text/CoreText.cs` (add the method and `ListKind`)
- Modify: `src/ModManager.Core/Text/CoreStrings.resx` (12 keys)
- Modify: `tests/ModManager.Tests/Text/conversion-ledger.txt` (only if a moved literal is ledgered, see Task 4)
- Create: `tests/ModManager.Tests/Text/CoreTextListTests.cs`

**Interfaces:**
- Produces: `public enum ListKind { And, Or, Plain }`, `public static string CoreText.List(IEnumerable<string> items, ListKind kind = ListKind.And)`, and `public static string CoreText.ListInvariant(IEnumerable<string> items, ListKind kind = ListKind.And)`, which is English, for logs and disk.

- [ ] **Step 1: Write the failing tests.**

```csharp
public class CoreTextListTests
{
    [Fact] public void None_is_empty() => Assert.Equal("", CoreText.List([]));
    [Fact] public void One_is_the_item() => Assert.Equal("a", CoreText.List(["a"]));
    [Fact] public void Two_use_the_pair_form() => Assert.Equal("a and b", CoreText.List(["a", "b"]));
    [Fact] public void Three_match_the_old_JoinAnd() => Assert.Equal("a, b and c", CoreText.List(["a", "b", "c"]));
    [Fact] public void Four_chain_the_middle() => Assert.Equal("a, b, c and d", CoreText.List(["a", "b", "c", "d"]));
    [Fact] public void Or_lists_say_or() => Assert.Equal("a, b or c", CoreText.List(["a", "b", "c"], ListKind.Or));
    [Fact] public void Plain_lists_only_separate() => Assert.Equal("a, b, c", CoreText.List(["a", "b", "c"], ListKind.Plain));

    [Fact]
    public void It_reads_the_table()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        var s = CoreText.List(["a", "b", "c"]);
        Assert.StartsWith("[", s);                          // the start form came from the table
        Assert.Contains("[b", s);                           // the end form came from the table
    }
}
```

`PseudoTable` wraps a value in `[…]` only under a non-invariant UI culture. Tests run invariant, so set the UI culture the way `StateStripReadsTheTableTests` does, and restore it in a `finally`. Both the start form and the end form must then show their brackets.

- [ ] **Step 2: Run them and watch them fail.** Expected: compile error, because `CoreText.List` is missing.
- [ ] **Step 3: Implement it.** The keys follow CLDR list patterns. English values:

| Key | English |
|---|---|
| `List_And_Two` | `{0} and {1}` |
| `List_And_Start` | `{0}, {1}` |
| `List_And_Middle` | `{0}, {1}` |
| `List_And_End` | `{0} and {1}` |
| `List_Or_Two` | `{0} or {1}` |
| `List_Or_Start` | `{0}, {1}` |
| `List_Or_Middle` | `{0}, {1}` |
| `List_Or_End` | `{0} or {1}` |
| `List_Plain_Two` | `{0}, {1}` |
| `List_Plain_Start` | `{0}, {1}` |
| `List_Plain_Middle` | `{0}, {1}` |
| `List_Plain_End` | `{0}, {1}` |

```csharp
public enum ListKind { And, Or, Plain }

public static string List(IEnumerable<string> items, ListKind kind = ListKind.And)
    => Compose(items, kind, Format);

public static string ListInvariant(IEnumerable<string> items, ListKind kind = ListKind.And)
    => Compose(items, kind, FormatInvariant);

private static string Compose(IEnumerable<string> items, ListKind kind, Func<string, object?[], string> format)
{
    var list = items.ToList();
    if (list.Count == 0) return "";
    if (list.Count == 1) return list[0];
    var (two, start, middle, end) = kind switch
    {
        ListKind.Or => ("List_Or_Two", "List_Or_Start", "List_Or_Middle", "List_Or_End"),
        ListKind.Plain => ("List_Plain_Two", "List_Plain_Start", "List_Plain_Middle", "List_Plain_End"),
        _ => ("List_And_Two", "List_And_Start", "List_And_Middle", "List_And_End"),
    };
    if (list.Count == 2) return format(two, [list[0], list[1]]);
    var tail = format(end, [list[^2], list[^1]]);
    for (var i = list.Count - 3; i >= 1; i--) tail = format(middle, [list[i], tail]);
    return format(start, [list[0], tail]);
}
```

- [ ] **Step 4: Run the tests and the full suite.** Expected: pass. `CoreTextKeyTests` sees all 12 keys used, because they are literals.
- [ ] **Step 5: Commit.** `feat(core-text): CoreText.List reads list patterns from the table`

### Task 4: List joins go through `CoreText.List`

**Files:** every inventory row of class `list` (Task 1). Known sites:
- `src/ModManager.Core/ModUninstall.cs:356` (`JoinAnd`)
- `src/ModManager.Core/ModTreesText.cs:111` (`EndSentence`)
- `src/ModManager.App/SavesDialog.xaml.cs:216` (`Saves_LabelsOr`)
- the load-order `{list}` site
- `Clobbered`'s `" and "`

**Interfaces:**
- Consumes: `CoreText.List`, `CoreText.ListInvariant` (Task 3).

- [ ] **Step 1: Pin the English first.** For each site, find its existing English pin (`*EnglishPinsTests`, `*TextTests`). Where there is none, add a theory that asserts today's output for 1, 2 and 3 items, and run it green before changing the code.
- [ ] **Step 2: Convert.** Reference conversion:

```csharp
// ModUninstall.cs, before
JoinAnd(left.Select(l => l.Mod)), JoinAnd(left.Select(l => l.Path))
// after
CoreText.List(left.Select(l => l.Mod)), CoreText.List(left.Select(l => l.Path))
```

Delete `JoinAnd`. A join whose result is written to disk or a log uses `ListInvariant`. In `SavesDialog.xaml.cs:216`, replace `labels.Aggregate((a, b) => Loc.Format("Saves_LabelsOr", a, b))` with `CoreText.List(labels, ListKind.Or)`. Delete `Saves_LabelsOr` from `Resources.resw` and from `app-conversion-ledger.txt`.

`EndSentence` adds a full stop when it is missing. Replace each caller's `EndSentence(a) + " " + b` with a whole-sentence key per branch (`ModTrees_HeldThenStill` = `{0}. {1}`, where `{0}` is a clause the table already ends without a period). If the clause can carry its own period in the table, remove `EndSentence` and the period-checking `EndsWith('.')`.

- [ ] **Step 3: Run the pins and the Release suite.** Expected: the English pins are unchanged and every fence passes.
- [ ] **Step 4: Commit.** `refactor(text): list joins read their words from the table`

### Task 5: English plurals become plural families

**Files:** every inventory row of class `plural`. Known keys:
- `FrameworkInstall_OverwriteWarning`
- `UpdateMods_AlsoInstall`
- `Tools_RemoveBody`
- MoveData "files"
- the batch "for N games"
- "runes"
- "Added N games"
- "all N variants"
- "archive(s)", "change(s)", "Vortex mod(s)"

**Interfaces:**
- Consumes: `Loc.Plural(key, n, args)` and `CoreText.Plural(key, n, args)`, with the count as `{0}` and the remaining holes shifted up by 1.

- [ ] **Step 1: Pin the English for counts 1, 2 and 21** at each site, in its existing pins file or a new `<Surface>PluralPinsTests`. The pin for 1 asserts the corrected English ("1 file", not "1 file(s)"). It fails now.
- [ ] **Step 2: Convert.** Reference:

```xml
<!-- Resources.resw, before -->
<data name="FrameworkInstall_OverwriteWarning"><value>This replaces {0} file(s) in {1}.</value></data>
<!-- after -->
<data name="FrameworkInstall_OverwriteWarning_one"><value>This replaces {0} file in {1}.</value></data>
<data name="FrameworkInstall_OverwriteWarning_other"><value>This replaces {0} files in {1}.</value></data>
```

```csharp
// before
Loc.Format("FrameworkInstall_OverwriteWarning", count, folder)
// after
Loc.Plural("FrameworkInstall_OverwriteWarning", count, folder)
```

Ledger the `_other` form against the old literal in the conversion ledger. Pin `_one` in the test, since the ledger cannot hold a family whose singular differs. A count that was not the first hole moves to `{0}`, and the other holes shift up. Fence 9 (Task 2) proves the call still matches.

- [ ] **Step 3: Run the pins and the Release suite.** Expected: the new pins pass, and fences 1 to 9 pass.
- [ ] **Step 4: Commit.** `fix(text): counted English becomes plural families`. List every changed English output in the commit body.

### Task 6: Splices and fragments become whole sentences

**Files:** every inventory row of class `splice` or `fragment`. Known sites:
- `NexusCatalog_ThisGame` (spliced into 3 sentences)
- NoCategoryMods and NoMods
- `update the {field}`
- `Main_PutBack*`
- `MainVm_DropIdentifiedCf` and `MainVm_DropIdentifiedNexus`
- `RescanMe2`
- `DepHint`
- Identify's pass clauses
- the blocker sentences after "626 can't point it there yet:"
- "is not back on: "
- the `DataDirMoveJournal` possessive
- "not set" inside Clobbered

- [ ] **Step 1: Pin each site's English per branch**, through the surface's `*EnglishPinsTests` or a new one, in Release and Debug.
- [ ] **Step 2: Rewrite, one whole-sentence key per branch.** Rules:
  - A noun phrase that another language inflects ("this game", "the {field}") is written into each sentence. Keys `NexusCatalog_NoModsThisGame`, `NexusCatalog_SearchThisGame` and so on replace the splice of `NexusCatalog_ThisGame`.
  - A proper noun that never inflects (a game title, a mod name, a file name) stays `{n}`.
  - A field name spliced into "update the {field}" becomes one key per field (`GameSetup_UpdateExe`, `GameSetup_UpdateModFolder`, …).
  - A fragment pair (`DropIdentifiedCf` plus a tail) becomes one key per combination the code produces. The shared head repeats in each, as `core-text.md` says.
  - A key whose English value starts with punctuation (`DepHint`'s leading period) is gone after this task.
- [ ] **Step 3:** Delete the dead keys. `AppLocKeysTests` and `CoreTextKeyTests` fail on a dead key, so they confirm it. Update both conversion ledgers.
- [ ] **Step 4: Run the pins and the Release suite.**
- [ ] **Step 5: Commit.** `refactor(text): spliced and joined sentences become whole keys`

### Task 7: Units, relative time and possessives

**Files:** inventory rows of class `unit`: `Mb()`'s unit, "min ago", "hr ago", "mo ago", "yr ago", and the possessive sites Task 6 did not take.

- [ ] **Step 1: Pin the English.**
- [ ] **Step 2: Convert.**
  - `Mb()` formats through a key `Size_Megabytes` = `{0:N1} MB`, read with the current culture.
  - Relative time becomes plural families (`Time_MinutesAgo_one` = `{0} min ago`, `_other` = `{0} min ago`). The English does not vary, but Russian does.
  - Every former plain relative-time key becomes `Loc.Plural`.
- [ ] **Step 3: Run the pins and the Release suite.**
- [ ] **Step 4: Commit.** `fix(text): units and relative times read from the table, by count`

### Task 8: L6a docs and the PR

**Files:**
- Modify: `.claude/rules/core-text.md` (add: a list goes through `CoreText.List`, never `string.Join` with a word; fence 9)
- Modify: `.claude/rules/app-text.md` (add fence 9 to "The App's three fences beside the six", which becomes four)
- Modify: `docs/superpowers/research/2026-12-15-l6-carries.md` (mark each row `done` with its commit)
- Modify: `docs/roadmap.md` (an L6a line under L6)

- [ ] **Step 1:** Edit the files. The rules files are force-tracked: `git add -f .claude/rules/core-text.md .claude/rules/app-text.md`.
- [ ] **Step 2:** Run the Release suite, then the Debug App build (0 warnings).
- [ ] **Step 3:** Commit `docs(l6a): rules, carries marked done, roadmap`. Push `feat/l6a-carries` and open the PR into `master`. Merge only on Este's word.

---

# L6b: the pipeline (branch `feat/l6b-pipeline`, off master after L6a merges)

### Task 9: The tool, its file model and `generate`

**Files:**
- Create: `tools/L10n/L10n.csproj` (same shape as `tools/ManifestMiner/ManifestMiner.csproj`: `Exe`, `net10.0`, the tool-only comment, references Core)
- Create: `tools/L10n/CatalogFile.cs`, `tools/L10n/Tables.cs`, `tools/L10n/Generator.cs`, `tools/L10n/Program.cs`
- Modify: `tests/ModManager.Tests/ModManager.Tests.csproj` (add `<ProjectReference Include="..\..\tools\L10n\L10n.csproj" />`)
- Create: `tests/ModManager.Tests/L10n/CatalogFileTests.cs`, `tests/ModManager.Tests/L10n/GeneratorTests.cs`

**Interfaces:**
- Produces:
  - `record CatalogFile(int SchemaVersion, string Culture, SortedDictionary<string, Entry> Entries)` and `record Entry(string Text, string En, string? Note)`
  - `CatalogFile.Load(path)` and `CatalogFile.Save(path)`
  - `Hash.Of(string english) -> "sha256:<lowercase hex>"`
  - `Tables.ReadEnglish(root, Catalog) -> IReadOnlyDictionary<string,string>` (ordered as in the file)
  - `enum Catalog { App, Core }` and `Paths`
  - `Generator.Generate(root, culture) -> GenerateResult(bool Written, IReadOnlyList<string> Refusals)`

- [ ] **Step 1: Write the failing tests.**

```csharp
public class CatalogFileTests
{
    [Fact]
    public void It_round_trips_as_camelCase_and_keeps_non_Latin_text_readable()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var f = new CatalogFile(1, "ru-RU", new(StringComparer.Ordinal)
                { ["Settings_Backdrop"] = new("Фон", Hash.Of("Backdrop"), null) });
            f.Save(path);
            var json = File.ReadAllText(path);
            Assert.Contains("\"schemaVersion\"", json);
            Assert.Contains("\"entries\"", json);
            Assert.DoesNotContain("\"SchemaVersion\"", json);
            Assert.Contains("Фон", json);
            var back = CatalogFile.Load(path);
            Assert.Equal("Фон", back.Entries["Settings_Backdrop"].Text);
        }
        finally { File.Delete(path); }
    }

    [Fact] public void Hash_is_stable_and_prefixed() =>
        Assert.Equal("sha256:" + Convert.ToHexStringLower(SHA256.HashData("Backdrop"u8)), Hash.Of("Backdrop"));
}
```

`GeneratorTests` builds a fake repo root in a temp folder: `src/ModManager.Core/` (empty marker), `src/ModManager.App/Strings/en-US/Resources.resw` with 3 keys (one value holding `<`, `&` and a newline), `src/ModManager.Core/Text/CoreStrings.resx` with 2 keys, and `docs/l10n/de-DE/{app,core}.json`. Tests:

- `A_complete_culture_writes_both_tables_in_English_order`. It reads back the `.resw` with `Catalogs.ReadTable` and asserts the values and the key order.
- `Special_characters_round_trip_exactly` (Review focus 2).
- `A_missing_key_is_refused_and_nothing_is_written`
- `An_extra_key_is_refused`
- `An_empty_text_is_refused`
- `A_stale_hash_is_refused` (Review focus 3)
- `Every_refusal_is_reported_not_just_the_first` (2 bad keys give 2 refusals)
- `Comments_are_dropped_from_the_culture_table`

- [ ] **Step 2: Run them and watch them fail.** Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "CatalogFileTests|GeneratorTests"`. Expected: compile errors.
- [ ] **Step 3: Implement it.**
  - **JSON options:** `PropertyNamingPolicy = JsonNamingPolicy.CamelCase`, `WriteIndented = true`, `Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping`. Entries are ordinal-sorted, so diffs stay stable. Writes are atomic: temp file, then `File.Move(overwrite: true)`.
  - **Generator:** loads the English table as an `XDocument` (`LoadOptions.PreserveWhitespace`). For each `<data>` without a `type` attribute, it sets the `<value>` to the entry's text and removes `<comment>`. It saves to `Paths.CultureTable(root, catalog, culture)` with the same encoding and BOM as the English file, through a temp file and a rename.
  - **Refusals:** missing entry, extra entry, empty or whitespace text, and `En != Hash.Of(english)`. All of them are checked before any write.
- [ ] **Step 4: Run the tests.** Expected: pass.
- [ ] **Step 5:** `Program.cs` wires `generate --culture <tag> [--root <dir>]`. The root defaults to walking up from the current directory to the folder holding `src/ModManager.Core`. Exit 0 when written, 1 on refusal, with one refusal per line on stderr.
- [ ] **Step 6: Commit.** `feat(l10n): the catalog file and the table generator`

### Task 10: `todo` and `merge`

**Files:**
- Create: `tools/L10n/Todo.cs`, `tools/L10n/Merge.cs`, `tools/L10n/Context.cs`
- Create: `tests/ModManager.Tests/L10n/TodoMergeTests.cs`

**Interfaces:**
- Produces:
  - `Todo.For(root, culture, surface?) -> IReadOnlyList<TodoItem>`
  - `record TodoItem(Catalog Catalog, string Key, string English, string En, string Status /* missing|stale */, IReadOnlyList<string> Context)`
  - `Todo.WriteStub(items, path)`, which writes a work file `{ "items": [ { "catalog", "key", "english", "en", "context", "forms", "text": "" } ] }`
  - `Merge.Into(root, culture, stubPath) -> MergeResult(int Merged, IReadOnlyList<string> Refusals)`
- **Surface rule:** the key's prefix up to the first `_` or `.`. For example, `Settings_Backdrop` gives `Settings`, and `MainSearch.PlaceholderText` gives `MainSearch`.
- **`Context` (at most 2 locations):** for a dotted key, the XAML file and element whose `x:Uid` equals the part before the dot, plus the property. For a plain key, the `src/**/*.cs` lines holding the literal `"<key>"`.
- **`forms`:** for a plural family's member, the culture's required categories from `Plurals.Required[culture's two-letter name]`, and the English of the family's existing forms.

- [ ] **Step 1: Write the failing tests** on the temp-root fixture from Task 9:
  - `A_fresh_culture_lists_every_key_as_missing`
  - `An_edited_English_value_lists_as_stale` (Review focus 3)
  - `Surface_filters_by_prefix`
  - `Merge_writes_filled_items_and_skips_empty_ones`
  - `Merge_refuses_an_item_whose_hash_no_longer_matches`
  - `Russian_stub_asks_for_one_few_and_many`
  - `The_work_file_round_trips_as_camelCase`
- [ ] **Step 2: Watch them fail.** Then implement, then watch them pass.
- [ ] **Step 3:** Wire `todo --culture <c> [--surface <s>] [--out <file>]`. Without `--out`, it prints counts per surface. Wire `merge --culture <c> --in <file>`.
- [ ] **Step 4: Commit.** `feat(l10n): todo lists the work, merge takes it back`

### Task 11: `export` and `apply`

**Files:**
- Create: `tools/L10n/Export.cs`, `tools/L10n/Apply.cs`, `tools/L10n/Reviewed.cs`
- Create: `tests/ModManager.Tests/L10n/ExportApplyTests.cs`

**Interfaces:**
- **Dataset shape** (RoRoRo's `fields` contract, read `C:/Users/estev/Projects/ROROROblox/scripts/export-ui-translations.py` for its fields):

```json
{ "product": "626 Mod Launcher", "dataset": "app-ui-strings", "profile": "626-ui",
  "sourceLanguage": "en", "languages": ["de"], "sourceCommit": "<short sha>",
  "generatedUtc": "<O>", "fields": [ { "field": "app:Settings_Backdrop", "en": "Backdrop", "translations": { "de": "Hintergrund" } } ] }
```

- **Tool language codes:** `de-DE` is `de`, `ru-RU` is `ru`, and `zh-Hans` is `zh-hans`. Task 13 may change the `zh` code and the `profile` field after the probe.
- **The reviewed record:** `docs/l10n/<culture>/reviewed.json` = `{ "schemaVersion": 1, "fields": { "app:Key": "sha256:<hash of en-hash + \n + text>" } }`. `export` skips a field whose record matches, unless `--all` is given.
- **`apply --verdicts <file> [--write]`:**
  - For each `revise` result, each issue's `quote` must occur exactly once in that field's text. It then becomes `suggestedFix`.
  - Otherwise the issue is refused, with the field and the reason (Review focus 4).
  - An issue with `applicable: false` is reported as needing a hand fix, never applied.
  - With `--write`, it saves the JSON and records every `approve` field and every fully applied field in `reviewed.json`.

- [ ] **Step 1: Write the failing tests:**
  - `Export_writes_the_fields_contract_for_one_surface`
  - `Export_skips_reviewed_unchanged_fields`
  - `Export_all_includes_them`
  - `Apply_replaces_a_unique_quote`
  - `Apply_refuses_a_missing_quote`
  - `Apply_refuses_a_quote_found_twice` (Review focus 4)
  - `Apply_without_write_changes_nothing`
  - `Apply_records_approved_fields_as_reviewed`
  - `Reviewed_round_trips_as_camelCase`
- [ ] **Step 2: Watch them fail.** Then implement, then watch them pass.
- [ ] **Step 3:** Wire both commands. `export` writes to `dist/l10n/<culture>-<surface>.json` (`dist/` is gitignored) and prints the path and the field count.
- [ ] **Step 4: Commit.** `feat(l10n): export datasets for review and apply the verdicts`

### Task 12: Fence 8, no stale translation

**Files:**
- Create: `tests/ModManager.Tests/Text/StaleTranslationFenceTests.cs`

- [ ] **Step 1: Write the tests.**
  - `A_stale_entry_is_reported`, on a temp root with one culture and one edited English value (Review focus 3).
  - `The_real_tree_has_no_stale_translation`:
    - It asserts both English tables read more than 500 keys (the vacuity floor).
    - For every `docs/l10n/<culture>/` folder, every entry's `En` equals `Hash.Of` of the current English.
    - It also asserts the culture tables equal what `Generator` would write. Render the generator into a temp folder and compare value by value. This catches a hand edit to a generated table.
- [ ] **Step 2:** Watch the first test fail before `Todo`'s stale logic is wired. Then watch both pass. Before L6c the real tree has no cultures, so the second test checks only the floor. That is expected.
- [ ] **Step 3: Commit.** `test(text): fence 8, a translation is stale when its English moves`

### Task 13: Glossary, voice brief, review rules and the probe

**Files:**
- Create: `docs/l10n/glossary.json`
- Create: `docs/l10n/voice.md`
- Create: `docs/l10n/review-rules.md`
- Create: `docs/l10n/worker-brief.md`
- Create: `docs/superpowers/research/2026-12-15-l6-verifier-probe.md`
- Create: `tests/ModManager.Tests/L10n/GlossaryTests.cs`

- [ ] **Step 1: Write the glossary.** Shape, camelCase: `{ "schemaVersion": 1, "keepEnglish": [ ... ], "terms": { "<english term>": { "de-DE": "...", "ru-RU": "...", "zh-Hans": "..." } } }`.
  - `keepEnglish` holds fence 6's 23 product nouns. Copy them from `CatalogFences`, never retype them.
  - `terms` holds: Safe Clear, Patch Day, restore point, load order, library check, loadout, mod, loader, plugin, framework, game folder, holding folder, ban risk, vanilla, modded.
  - Each translation is filled by the Opus reviewer in the culture's own PR (L6c to L6e) before its first worker runs. This task leaves the values empty.

  `GlossaryTests.Keep_english_equals_fence_six` asserts the list equals the fence's. `The_glossary_round_trips_as_camelCase` covers the file shape.

- [ ] **Step 2: Write `voice.md`.** Use the spec's voice-brief section, plus these address forms:
  - German: `du`, the form modding communities and most game launchers use.
  - Russian: `вы`, lowercase.
  - Chinese: no pronoun where the sentence reads without one, otherwise `你`.

  Add one example per rule from the real table.
- [ ] **Step 3: Write `review-rules.md`.** Copy the tool's rubric (read it with `mcp__claude_ai_Translation_verification__get_rubric`). Replace rules 1 and 3 with the spec's "The 626 UI review rules" text. Rule 2 (hard limits) becomes "no length cap; flag a translation more than 1.6× the English length on a button or chip key (`*.Content`, `*_Action`, `StateChip*`) as a minor for L7". Keep the output schema verbatim.
- [ ] **Step 4: Write `worker-brief.md`,** the brief each translating worker gets.
  - **Inputs:** a work file (Task 10), the glossary, the voice brief, the culture.
  - **Output:** the same work file with `text` filled, and nothing else written.
  - **Rules:**
    - Keep every `{n}` and `{n:fmt}` token.
    - Keep every `keepEnglish` noun.
    - Fill every plural form listed in `forms`.
    - Never add a claim.
    - A key the worker cannot translate as a whole sentence (a fragment the carries missed) is left empty and listed in the report with the reason.
- [ ] **Step 5: Run the probe.** Record the exact calls and results in the research doc.
  1. `export --culture de-DE --surface Settings --all`, after a throwaway German translation of Settings made by one Sonnet worker in a scratch copy of `docs/l10n`, never committed. Then `mcp__claude_ai_Translation_verification__ingest_translations` with the dataset path, then `run_translation_review` with `language: "de"`. Record:
     - whether ingest accepts the `fields` dataset;
     - whether it honors `profile: "626-ui"`, by checking for a verdict that cites old rule 3 on a translated UI path;
     - the time taken, and whether it timed out.
  2. If it finished, repeat with about 300 fields (two surfaces) to bracket the chunk limit.
  3. Run about 20 Settings keys in `zh-Hans`, through the same calls with `language: "zh-hans"`.
  4. **Record the ruling for each culture,** `tool` or `opus`, and the chunk size. If the tool cannot take a profile, the ruling is `opus` for all three. Update `Export` (language code, profile field) only if the probe needs it, with a test.
  5. Log the probe result with `manage_decisions`.
- [ ] **Step 6: Commit.** `docs(l10n): glossary, voice, review rules, worker brief and the verifier probe`

### Task 14: L6b docs and the PR

**Files:**
- Modify: `.claude/rules/app-text.md` and `.claude/rules/core-text.md`. Add this line to each: "Once a culture exists under `docs/l10n/`, a PR that adds or edits English carries that culture's translation (fences 3 and 8): `todo`, translate with `worker-brief.md`, `merge`, `generate`." Name fence 8.
- Create: `docs/l10n/README.md`, the five commands with one example each, and the order: todo, translate, merge, review, export and apply, generate, test.
- Modify: `docs/roadmap.md` (an L6b line)

- [ ] **Step 1:** Edit and force-add the rules files. Run the Release suite.
- [ ] **Step 2:** Commit `docs(l6b): the pipeline's rules and runbook`. Push and open the PR. Merge on Este's word.

---

# L6c, L6d, L6e: one culture each

Run Task 15 three times, in order, each off master after the previous merges. The PRs and their culture values:

| PR | Branch | Culture | Tool code | `Plurals.Required` |
|---|---|---|---|---|
| L6c | `feat/l6c-de` | `de-DE` | `de` | one, other |
| L6d | `feat/l6d-ru` | `ru-RU` | `ru` | one, few, many |
| L6e | `feat/l6e-zh` | `zh-Hans` | `zh-hans` | other |

### Task 15: Translate one culture

**Files:**
- Create: `docs/l10n/<c>/app.json`, `docs/l10n/<c>/core.json`, `docs/l10n/<c>/reviewed.json`
- Generated: `src/ModManager.App/Strings/<c>/Resources.resw`, `src/ModManager.Core/Text/CoreStrings.<c>.resx`
- Modify: `docs/l10n/glossary.json` (this culture's term values)
- Create: `tests/ModManager.Tests/Text/<Culture>ReadsTheTableTests.cs` (`GermanReadsTheTableTests` and so on)
- Create: `docs/l10n/<c>/review-log.md`. Per surface: chunk, route (tool or opus), blockers found and fixed, minors taken or ruled.

**Interfaces:**
- Consumes: the `L10n` commands (Tasks 9 to 11), `worker-brief.md`, `review-rules.md`, the probe's ruling for this culture (Task 13).

- [ ] **Step 1: The glossary values.** An Opus subagent fills this culture's `terms` values in `glossary.json`, using the market's established modding vocabulary. It notes each choice in `review-log.md`. Commit `docs(l10n): <c> glossary`.
- [ ] **Step 2: The work list.** `dotnet run --project tools/L10n -- todo --culture <c>` prints the counts per surface. Split each surface into chunks of the probe's size, or about 150 keys.
- [ ] **Step 3: Translate, chunk by chunk.**
  - For each chunk, run `todo --culture <c> --surface <s> --out dist/l10n/work/<c>-<s>-<n>.json`.
  - Dispatch one worker with `worker-brief.md`, the work file, the glossary and `voice.md`. Use the routing in Global constraints: Sonnet for App keys, Opus for the listed Core prefixes.
  - When the worker returns, run `merge --culture <c> --in <file>`.
  - Dispatch workers one at a time. Each merge writes the same JSON.
- [ ] **Step 4: Review each surface.** An Opus subagent reads the surface's entries against `review-rules.md`, the glossary and the English, and fixes defects in the JSON through a work file plus `merge`. Then:
  - **Route `tool`:** `export --culture <c> --surface <s>`, then `ingest_translations`, `run_translation_review` with the tool code, and `export_verdicts`. Then `apply --verdicts <file>`, then `--write`. Hand-fix the `applicable: false` issues and record them.
  - **Route `opus`:** a second Opus subagent, independent of the first, reviews against `review-rules.md` and writes verdicts in the rubric's JSON schema. Then `apply` as above.
  - Repeat until the surface has 0 blockers. Write the round in `review-log.md`.
- [ ] **Step 5: Generate.** `generate --culture <c>`. Expected: exit 0, two tables written.
- [ ] **Step 6: Write the reads-the-table test.**

```csharp
public class GermanReadsTheTableTests
{
    [Theory]
    [InlineData("Settings_Credits")]            // replace with one real key per Core surface prefix, 10 or more
    public void A_core_key_reads_German(string key)
    {
        var was = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(CatalogFile.Load(Paths.Json(RepoRoot(), "de-DE", Catalog.Core)).Entries[key].Text, CoreText.Get(key));
        }
        finally { CultureInfo.CurrentUICulture = was; }
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(5)] [InlineData(21)]
    public void A_plural_key_reads_the_German_form(long n) { /* the form CoreText.Plural picks equals the JSON's form for Plurals.Category(de-DE, n) */ }
}
```

Pick the keys from `todo`'s surface list: one per Core prefix. For Russian, the plural theory uses counts 1, 2, 5, 11, 21 and 22, so `one`, `few` and `many` each appear. For Chinese, use 1 and 2, which are both `other`. Mark the test with the culture-mutating collection the repo already uses (`CultureTestEnvironment`).

- [ ] **Step 7: Run everything.**
  - The Release suite: fences 3 to 9 now check this culture.
  - The Debug App build with `-p:Version=0.31.0`: 0 warnings, so the culture `.resw` compiles into the PRI. Exception (L6b final review M3): for `ru-RU`, MakePri gives one PRI263 warning per `_few`/`_many` key, because English has no candidate for those keys. Expect about 100. Any other warning is a failure. If PRI263 breaks the build under `TreatWarningsAsErrors`, suppress PRI263 for the App project only and record the ruling.
  - `makepri dump` on the built `resources.pri` lists `<c>` candidates for a sample key.
  - Expected: all green. A fence 6 failure means a product noun was translated: fix it in the JSON and regenerate.
- [ ] **Step 8: Update the roadmap.** Add the L6 line for this culture: the key count, review route, rounds and blockers fixed. For L6e, also mark L6 done.
- [ ] **Step 9: Commit and open the PR.**

```bash
git add docs/l10n/<c> docs/l10n/glossary.json src/ModManager.App/Strings/<c> src/ModManager.Core/Text/CoreStrings.<c>.resx tests/ModManager.Tests/Text/<Culture>ReadsTheTableTests.cs docs/roadmap.md
git commit -m "feat(l6): <language> catalog, reviewed"
```

Push, open the PR, and say in its body which review route judged it. Merge on Este's word.

---

## Self-review

- **Spec coverage:**
  - L6a carries: Tasks 1 and 4 to 7.
  - Fence 9: Task 2.
  - List helper: Task 3.
  - Tool commands: Tasks 9 to 11.
  - Fence 8: Task 12.
  - Glossary, voice, 626 rules, probe: Task 13.
  - Rule lines for later PRs: Task 14.
  - Per-culture procedure, routing and reads-the-table tests: Task 15.
  - Out of scope (Shipped, L7, L8a, agent tool): Global constraints.
- **Known open input:** the probe (Task 13) decides each culture's review route and chunk size. Task 15 reads the probe's record. It does not assume the result.
- **Placeholders:**
  - Task 15's test lists one sample key and leaves the rest to pick from `todo`'s real surface list. The rule for picking is stated.
  - Tasks 4 to 7 work from Task 1's inventory, with a worked conversion for each class.
