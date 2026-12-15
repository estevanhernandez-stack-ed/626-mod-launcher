# L7: measure layout in every language, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Debug-only probe and a UIA harness that measure clipped text on every measurable surface in en-US, de-DE, ru-RU and zh-Hans, the date fix, and the fixes for what the lane finds.

**Architecture:** Core holds the pure parts: culture-order dates (`DisplayDates`), the finding rules (`LayoutRules`), the report records and the baseline (`LayoutReport`, `LayoutBaseline`), and the Debug language override parse (`UiLanguage.ParseOverride`). The App holds a `#if DEBUG` probe that measures the visual tree when a request file appears. `scripts/measure-layout.ps1` drives the app through UIA, and `L10n layout-check` compares the reports with the baseline.

**Tech Stack:** .NET 10, C#, WinUI 3, xUnit, PowerShell 7 with `scripts/uia-lib.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-15-l7-layout-in-every-language-design.md` (approved by Este, 2026-12-15).

## Global Constraints

- Never run bare `dotnet test` or `dotnet build` at the repo root. Test: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. App: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`.
- Never build the App while `ModManager.App` runs. Never kill `ModManager.App` or `ModManager.Mcp`; close the app with UIA `WindowPattern.Close()`.
- After any XAML edit, delete the App's `obj/` and `bin/` before the next build (stale codegen crashes at `Connect()`).
- Every probe and override line is inside `#if DEBUG`. A Release build carries none of it.
- `MMB_UI_LANGUAGE` never reads or writes `app-settings.json` for the language.
- Core stays pure: no `Microsoft.UI.*` in `src/ModManager.Core/` (`CorePurityTests`).
- On-disk JSON is camelCase, written through `AtomicJson`, with a round-trip test that asserts the key text.
- Every sentence a person reads comes from the tables (`core-text.md`, `app-text.md`). Probe and harness output is developer-only English: mark each literal `// not-prose: developer diagnostics` or list the file in the fence's exemptions with that reason.
- String comparisons name their comparison; dates a person reads use `CultureInfo.CurrentCulture` (`globalization.md`).
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`.
- The harness never alters the registry, never presses a button inside a surface, and refuses to start while `ModManager.App` runs.
- The en-US text walks stay byte-identical across the layout fixes, except for date lines.
- Commits are conventional, on branch `feat/l7-layout`, in worktree `C:/Users/estev/.cwt/626-l7`, off `origin/master`. Trailer: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` (Sonnet workers: `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`).

## Review Focus

1. **A dialog in German.** The text walk finds dialogs by English title (`TitleLike 'Settings'`, `CloseName 'Close'`). Under de-DE those never match. Expected: the layout harness opens by `AutomationId`, detects the dialog with `Test-ModalOpen`, and closes it with Escape, so no step depends on English. Task 7 proves it under de-DE.
2. **A probe report that never arrives.** The request file is written and nothing answers (the probe is off, or the UI thread is busy). Expected: the harness waits 10 seconds, then fails the run with "no report for <surface>", closes what it opened, and never reads a missing report as clean. Task 7 tests this with the probe variable unset.
3. **Trimming that is the design.** A long mod or game name trims in its row on purpose. Expected: one baseline line per id with the reason "data, trims by design", and the same id in a sentence from the table still fails. Task 3 tests that a baseline line matches by culture, surface, kind and id, and nothing else.
4. **A date at a year boundary or with a two-digit day.** Expected: "Jan 5, 2027", "5. Jan. 2027", "5 янв. 2027 г.", "2027年1月5日". Task 1 pins each.
5. **A Release build.** Expected: `MMB_UI_LANGUAGE` and `MMB_LAYOUT_PROBE` change nothing. Task 5 runs `UiLanguage.ParseOverride` tests, and Task 6 checks the Release App build has no `LayoutProbe` type (reflection on the built assembly).

---

### Task 0: Worktree

- [ ] **Step 1:** `git -C C:/Users/estev/Projects/626-mod-launcher fetch origin && git -C C:/Users/estev/Projects/626-mod-launcher worktree add C:/Users/estev/.cwt/626-l7 -b feat/l7-layout origin/master`
- [ ] **Step 2:** `git -C C:/Users/estev/.cwt/626-l7 submodule update --init external/626-mod-plugins`
- [ ] **Step 3:** Copy the spec and this plan onto the branch from `docs/l7-spec` (`git checkout docs/l7-spec -- docs/superpowers/specs/2026-12-15-l7-layout-in-every-language-design.md docs/superpowers/plans/2026-12-15-l7-layout-in-every-language.md`), and commit `docs(l7): spec and plan`.
- [ ] **Step 4:** Baseline run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > <workspace>/baseline-suite.txt`. Expected: 0 failed.

### Task 1: Dates in the culture's order (Core)

**Files:**
- Create: `src/ModManager.Core/Text/DisplayDates.cs`
- Create: `tests/ModManager.Tests/Text/DisplayDatesTests.cs`
- Modify: `src/ModManager.Core/KnownGood.cs:33`, `src/ModManager.Core/KnownGood.cs:131`, `src/ModManager.Core/GameStateStrip.cs:357-359`, `src/ModManager.Core/BrokenModLogs.cs:91`, `src/ModManager.App/ViewModels/MainViewModel.cs:2258`

**Interfaces:**
- Produces: `public static class DisplayDates { public static string MonthDay(DateTime local, CultureInfo culture); public static string Date(DateTime local, CultureInfo culture); }` in namespace `ModManager.Core.Text`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Globalization;
using ModManager.Core.Text;
using Xunit;

namespace ModManager.Tests.Text;

public class DisplayDatesTests
{
    private static readonly DateTime Dec15 = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Local);
    private static readonly DateTime Jan5 = new(2027, 1, 5, 10, 0, 0, DateTimeKind.Local);

    [Theory]
    [InlineData("en-US", "Dec 15")]
    [InlineData("de-DE", "15. Dez.")]
    [InlineData("ru-RU", "15 дек.")]
    [InlineData("zh-Hans", "12月15日")]
    public void MonthDay_follows_the_culture(string culture, string expected) =>
        Assert.Equal(expected, DisplayDates.MonthDay(Dec15, CultureInfo.GetCultureInfo(culture)));

    [Theory]
    [InlineData("en-US", "Jan 5, 2027")]
    [InlineData("de-DE", "5. Jan. 2027")]
    [InlineData("ru-RU", "5 янв. 2027 г.")]
    [InlineData("zh-Hans", "2027年1月5日")]
    public void Date_follows_the_culture_without_the_weekday(string culture, string expected) =>
        Assert.Equal(expected, DisplayDates.Date(Jan5, CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void English_is_unchanged_from_the_old_fixed_formats()
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal(Dec15.ToString("MMM d", en), DisplayDates.MonthDay(Dec15, en));
        Assert.Equal(Dec15.ToString("MMM d, yyyy", en), DisplayDates.Date(Dec15, en));
    }

    [Fact]
    public void The_invariant_culture_keeps_the_old_formats_with_no_leading_zero()
    {
        Assert.Equal("Jan 5", DisplayDates.MonthDay(Jan5, CultureInfo.InvariantCulture));
        Assert.Equal("Jan 5, 2027", DisplayDates.Date(Jan5, CultureInfo.InvariantCulture));
    }
}
```

- [ ] **Step 2: Run it.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~DisplayDatesTests`. Expected: build error, `DisplayDates` does not exist.

- [ ] **Step 3: Implement**

```csharp
using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>Dates a person reads, in the culture's own order with the month shortened. English keeps
/// "Dec 15" and "Dec 15, 2026" exactly. Built from the culture's patterns, never a fixed English format.</summary>
public static class DisplayDates
{
    // The invariant culture (tests, the agent tool) keeps the old English formats: its own patterns give
    // "Jan 05" and "05 Jan 2027", which no person should read.
    public static string MonthDay(DateTime local, CultureInfo culture) =>
        local.ToString(culture.Name.Length == 0 ? "MMM d" : Shorten(culture.DateTimeFormat.MonthDayPattern), culture); // not-prose: date format

    public static string Date(DateTime local, CultureInfo culture) =>
        local.ToString(culture.Name.Length == 0 ? "MMM d, yyyy" : Shorten(WithoutWeekday(culture.DateTimeFormat.LongDatePattern)), culture); // not-prose: date format

    // "MMMM" becomes "MMM"; a lone "MMM" or "M" is left as it is.
    private static string Shorten(string pattern) => pattern.Replace("MMMM", "MMM", StringComparison.Ordinal);

    // Drops "dddd" and the separator that joins it ("dddd, " in en-US and de-DE, "dddd" at the end in zh-Hans).
    private static string WithoutWeekday(string pattern)
    {
        var p = pattern.Replace("dddd, ", "", StringComparison.Ordinal)
                       .Replace(", dddd", "", StringComparison.Ordinal)
                       .Replace("dddd", "", StringComparison.Ordinal);
        return p.Trim(' ', ',');
    }
}
```

- [ ] **Step 4: Run it.** Same filter. Expected: 10 pass (outputs checked under .NET ICU on Neb, 2026-12-15). If a culture's output differs from the test (an ICU spelling), stop and read the real output: rule on whether the test or the helper is wrong, and ledger it. Never edit an expected string only to make it pass.

- [ ] **Step 5: Use it at the five sites.** Replace each `.ToString("MMM d", <culture>)` with `DisplayDates.MonthDay(<the same DateTime>, CultureInfo.CurrentCulture)`. In `GameStateStrip.cs` wrap the converted `DateTime` the same way. In `MainViewModel.cs:2258` keep the `// not-prose` marker off the new line (it holds no literal now) and add `using ModManager.Core.Text;` if missing.

- [ ] **Step 6: Run the Text and strip tests.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~Text|FullyQualifiedName~KnownGood|FullyQualifiedName~StateStrip|FullyQualifiedName~BrokenMod"`. Expected: 0 failed. Tests run under the invariant culture, where the helper gives the old fixed formats, so every existing pin holds unchanged.

- [ ] **Step 7: Commit.** `feat(dates): dates follow the culture's order`

### Task 2: The three App keys take a formatted date

**Files:**
- Modify: `src/ModManager.App/Strings/en-US/Resources.resw` (keys `NexusCatalogView_Updated`, `NexusModDetail_Updated`, `SaveOffer_SourceLabel`)
- Modify: `docs/l10n/{de-DE,ru-RU,zh-Hans}/app.json` (same keys), then regenerate their `Resources.resw`
- Modify: `src/ModManager.App/NexusCatalogView.xaml.cs:47`, `src/ModManager.App/NexusModDetailDialog.xaml.cs:410`, `src/ModManager.App/SaveOfferDialog.xaml.cs:45`
- Modify: `tests/ModManager.Tests/Text/app-conversion-ledger.txt` if it ledgers these keys

**Interfaces:** Consumes `DisplayDates.Date` and `DisplayDates.MonthDay` from Task 1.

- [ ] **Step 1:** In the English table: `Updated {0:MMM d, yyyy}` becomes `Updated {0}` (both keys); `{0}: {1}, last played {2:MMM d}` becomes `{0}: {1}, last played {2}`.
- [ ] **Step 2: Run the fences.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CatalogFence|FullyQualifiedName~ConversionLedger|FullyQualifiedName~Fence"`. Expected: FAIL. Fence 4 reports the three keys in de-DE, ru-RU and zh-Hans (9 token mismatches), and fence 8 reports the stale tables.
- [ ] **Step 3:** In each culture's catalog, drop the format from the token and nothing else: `{0:MMM d, yyyy}` becomes `{0}`, `{2:MMM d}` becomes `{2}`. Write the 3 texts per culture to `dist/l10n/work/<c>-l7-dates.json` in the `todo --out` stub shape and run `L10n merge --culture <c> --in <file>` for each culture (this records the new English hash). Then `L10n generate --culture <c>` for each.
- [ ] **Step 4:** `L10n export --culture <c>` for each. Expected: 3 fields each, the three keys.
- [ ] **Step 5: Independent review.** Dispatch one Sonnet reviewer with the three export files and the rubric used in L6 (`.superpowers/sdd/2026-12-15-l6-translate-lint-verify/l6e-verdict-dispatch.md` for the verdict file shape). The change is a dropped format specifier, so the expected verdict is approve on all 9. Apply with `L10n apply --culture <c> --verdicts <file> --write`. Expected: `export` then writes 0 fields for each culture.
- [ ] **Step 6:** The three code sites pass `DisplayDates.Date(u.ToLocalTime(), CultureInfo.CurrentCulture)` (the two `Updated` keys) and `DisplayDates.MonthDay(s.File.LastWriteUtc.ToLocalTime(), CultureInfo.CurrentCulture)` (the save offer). If `app-conversion-ledger.txt` ledgers these keys, update their literal to the new English in the same commit.
- [ ] **Step 7: Run the suite.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > <workspace>/t2-suite.txt`. Expected: 0 failed.
- [ ] **Step 8: Commit.** `fix(l10n): the three date keys take a formatted date`

### Task 3: Layout report, rules and baseline (Core)

**Files:**
- Create: `src/ModManager.Core/Diagnostics/LayoutReport.cs`
- Create: `src/ModManager.Core/Diagnostics/LayoutRules.cs`
- Create: `src/ModManager.Core/Diagnostics/LayoutBaseline.cs`
- Create: `tests/ModManager.Tests/Diagnostics/LayoutReportTests.cs`, `LayoutRulesTests.cs`, `LayoutBaselineTests.cs`
- Create: `tests/ModManager.Tests/Text/layout-baseline.txt` (header comment only)
- Modify: `.claude/rules/camelcase-json-on-disk.md` (add the report)

**Interfaces:**
- Produces:

```csharp
namespace ModManager.Core.Diagnostics;

public static class LayoutKinds   // not-prose: report kind tokens, compared by value
{
    public const string Trimmed = "trimmed";
    public const string Cut = "cut";
    public const string Overflow = "overflow";
    public const string Outside = "outside";
    public const string Font = "font";
}

public sealed record LayoutFinding(string Kind, string Id, string Type, string Text, double Needed, double Actual);
public sealed record LayoutReport(string Culture, string Surface, string Size, IReadOnlyList<LayoutFinding> Findings)
{
    public static LayoutReport? Load(string file);   // null on a missing or torn file
    public void Save(string file);                   // AtomicJson
}

public sealed record TextMeasure(bool IsTrimmed, bool Wraps, double LiveWidth, double LiveHeight,
    double CloneWidth, double CloneHeightAtLiveWidth, double Right, double Bottom, double? ClipRight, double? ClipBottom);

public static class LayoutRules
{
    public const double Tolerance = 1.0;
    public static IReadOnlyList<(string Kind, double Needed, double Actual)> Classify(TextMeasure m);
}

public sealed record BaselineLine(string Culture, string Surface, string Kind, string Id, string Reason);
public static class LayoutBaseline
{
    public static IReadOnlyList<BaselineLine> Parse(string text);   // throws FormatException on a line without 5 tab fields or an empty reason
    public static IReadOnlyList<(LayoutReport Report, LayoutFinding Finding)> New(IEnumerable<LayoutReport> reports, IReadOnlyList<BaselineLine> baseline);
}
```

- [ ] **Step 1: Write the failing tests.**

```csharp
// LayoutRulesTests.cs
using ModManager.Core.Diagnostics;
using Xunit;

namespace ModManager.Tests.Diagnostics;

public class LayoutRulesTests
{
    private static TextMeasure Fits => new(false, false, 100, 20, 90, 20, 100, 20, 200, 200);

    [Fact] public void A_label_that_fits_has_no_finding() => Assert.Empty(LayoutRules.Classify(Fits));

    [Fact] public void A_trimmed_label_is_trimmed() =>
        Assert.Contains(LayoutRules.Classify(Fits with { IsTrimmed = true, CloneWidth = 140 }), f => f.Kind == LayoutKinds.Trimmed);

    [Fact] public void A_nowrap_label_wider_than_its_slot_is_cut() =>
        Assert.Equal((LayoutKinds.Cut, 140.0, 100.0), Assert.Single(LayoutRules.Classify(Fits with { CloneWidth = 140 })));

    [Fact] public void One_dip_of_rounding_is_not_a_cut() =>
        Assert.Empty(LayoutRules.Classify(Fits with { CloneWidth = 100.9 }));

    [Fact] public void Wrapped_text_taller_than_its_slot_overflows() =>
        Assert.Equal((LayoutKinds.Overflow, 60.0, 20.0), Assert.Single(LayoutRules.Classify(Fits with { Wraps = true, CloneWidth = 300, CloneHeightAtLiveWidth = 60 })));

    [Fact] public void Wrapped_text_that_fits_its_height_is_fine_however_wide_its_one_line_would_be() =>
        Assert.Empty(LayoutRules.Classify(Fits with { Wraps = true, CloneWidth = 300, CloneHeightAtLiveWidth = 20 }));

    [Fact] public void Text_past_its_clipping_parent_is_outside() =>
        Assert.Contains(LayoutRules.Classify(Fits with { Right = 250, ClipRight = 200 }), f => f.Kind == LayoutKinds.Outside);

    [Fact] public void No_clipping_parent_means_no_outside() =>
        Assert.Empty(LayoutRules.Classify(Fits with { Right = 5000, ClipRight = null, ClipBottom = null }));
}
```

```csharp
// LayoutReportTests.cs
public class LayoutReportTests
{
    [Fact]
    public void Report_round_trips_as_camelCase()
    {
        var dir = Directory.CreateTempSubdirectory("mmb-layout-");
        try
        {
            var file = Path.Combine(dir.FullName, "r.json");
            var r = new LayoutReport("de-DE", "SettingsDialog", "1024x700",
                [new LayoutFinding(LayoutKinds.Cut, "SettingsNexusSignIn", "TextBlock", "Bei Nexus anmelden", 140, 100)]);
            r.Save(file);
            var json = File.ReadAllText(file);
            Assert.Contains("\"findings\"", json);
            Assert.Contains("\"needed\"", json);
            Assert.DoesNotContain("\"Findings\"", json);
            var back = LayoutReport.Load(file)!;
            Assert.Equal(r.Culture, back.Culture);
            Assert.Equal(r.Findings.Single(), back.Findings.Single());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void A_torn_or_missing_report_loads_as_null()
    {
        var dir = Directory.CreateTempSubdirectory("mmb-layout-");
        try
        {
            Assert.Null(LayoutReport.Load(Path.Combine(dir.FullName, "none.json")));
            var torn = Path.Combine(dir.FullName, "torn.json");
            File.WriteAllText(torn, "{\"culture\":\"de");
            Assert.Null(LayoutReport.Load(torn));
        }
        finally { dir.Delete(true); }
    }
}
```

```csharp
// LayoutBaselineTests.cs
public class LayoutBaselineTests
{
    private static LayoutReport Report(string culture, string surface, params LayoutFinding[] f) => new(culture, surface, "1280x800", f);
    private static LayoutFinding F(string kind, string id) => new(kind, id, "TextBlock", "x", 2, 1);

    [Fact]
    public void A_baselined_finding_is_not_new_and_matches_on_all_four_fields()
    {
        var baseline = LayoutBaseline.Parse("# comment\nde-DE\tMainWindow\ttrimmed\tModRow.Foo\tdata, trims by design\n");
        var reports = new[]
        {
            Report("de-DE", "MainWindow", F("trimmed", "ModRow.Foo")),   // baselined
            Report("ru-RU", "MainWindow", F("trimmed", "ModRow.Foo")),   // other culture
            Report("de-DE", "LibraryView", F("trimmed", "ModRow.Foo")),  // other surface
            Report("de-DE", "MainWindow", F("cut", "ModRow.Foo")),       // other kind
            Report("de-DE", "MainWindow", F("trimmed", "ModRow.Bar")),   // other id
        };
        Assert.Equal(4, LayoutBaseline.New(reports, baseline).Count);
    }

    [Fact]
    public void A_line_without_a_reason_is_refused() =>
        Assert.Throws<FormatException>(() => LayoutBaseline.Parse("de-DE\tMainWindow\ttrimmed\tModRow.Foo\t\n"));

    [Fact]
    public void A_star_culture_matches_every_culture()
    {
        var baseline = LayoutBaseline.Parse("*\tMainWindow\ttrimmed\tModRow.Foo\tdata, trims by design\n");
        Assert.Empty(LayoutBaseline.New([Report("zh-Hans", "MainWindow", F("trimmed", "ModRow.Foo"))], baseline));
    }
}
```

- [ ] **Step 2: Run them.** `--filter FullyQualifiedName~Diagnostics.Layout`. Expected: build errors (types missing).
- [ ] **Step 3: Implement** the three files to the interfaces above. `Classify`: `Trimmed` when `IsTrimmed` (needed = `CloneWidth`, actual = `LiveWidth`); else `Cut` when `!Wraps && CloneWidth > LiveWidth + Tolerance`; `Overflow` when `Wraps && CloneHeightAtLiveWidth > LiveHeight + Tolerance`; `Outside` when `ClipRight` is set and `Right > ClipRight + Tolerance`, or `ClipBottom` is set and `Bottom > ClipBottom + Tolerance` (needed = right or bottom, actual = the clip edge). `Load` reads with camelCase options inside a `try` and returns null on `JsonException` or `IOException`. Every string literal in these files is a token or a format: mark it `// not-prose: layout report token`.
- [ ] **Step 4: Run them.** Expected: 13 pass. Then `--filter "FullyQualifiedName~CoreProseFence|FullyQualifiedName~CorePurity"`. Expected: pass.
- [ ] **Step 5:** Create `tests/ModManager.Tests/Text/layout-baseline.txt` with one comment line: `# culture<TAB>surface<TAB>kind<TAB>id<TAB>reason. "*" as culture matches all. A sentence from the table never goes here.` Add the report to `.claude/rules/camelcase-json-on-disk.md` (`LayoutReport`, `<MMB_LAYOUT_PROBE>/<culture>/<surface>.<size>.json`, covered by `LayoutReportTests.Report_round_trips_as_camelCase`).
- [ ] **Step 6: Commit.** `feat(layout): report, rules and baseline`

### Task 4: `L10n layout-check`

**Files:**
- Create: `tools/L10n/LayoutCheck.cs`
- Modify: `tools/L10n/Program.cs` (usage line, verb list, a `--in` for `layout-check`, the case)
- Create: `tests/ModManager.Tests/L10n/LayoutCheckTests.cs`

**Interfaces:**
- Consumes: `LayoutReport.Load`, `LayoutBaseline.Parse`, `LayoutBaseline.New` (Task 3).
- Produces: `public static class LayoutCheck { public static (int Exit, IReadOnlyList<string> Lines) Run(string reportsFolder, string baselineFile); }`. Exit 0 = no new finding, 1 = new findings, 2 = a report folder with no reports or a torn report.

`layout-check` takes no `--culture`, so `Program.cs` skips the `--culture is required` check for this verb only.

- [ ] **Step 1: Write the failing tests:** (a) a folder with one clean report and an empty baseline gives exit 0; (b) a report with one finding not on the baseline gives exit 1 and one line `de-DE<TAB>SettingsDialog<TAB>1024x700<TAB>cut<TAB>SettingsNexusSignIn<TAB>140>100<TAB>Bei Nexus anmelden`; (c) an empty folder gives exit 2; (d) a torn report file gives exit 2 and names the file. Use `Directory.CreateTempSubdirectory` and delete in `finally`.
- [ ] **Step 2: Run.** `--filter FullyQualifiedName~LayoutCheckTests`. Expected: build error.
- [ ] **Step 3: Implement.** Read every `*.json` under the folder recursively; a file that `Load` returns null for is a torn report. Sort output lines ordinally.
- [ ] **Step 4: Run.** Expected: 4 pass.
- [ ] **Step 5: Commit.** `feat(l10n): layout-check compares layout reports with the baseline`

### Task 5: The Debug language override

**Files:**
- Modify: `src/ModManager.Core/Text/UiLanguage.cs` (add `ParseOverride`)
- Modify: `src/ModManager.App/Program.cs:55-69` (`ApplyLanguage`)
- Create: `tests/ModManager.Tests/Text/UiLanguageOverrideTests.cs`

**Interfaces:**
- Produces: `public static string? ParseOverride(string? value)` on `UiLanguage`: returns the culture's canonical name (`CultureInfo.GetCultureInfo(value, predefinedOnly: true).Name`) for a predefined culture, else null. Null, empty, whitespace and an unknown tag give null.

- [ ] **Step 1: Write the failing tests.** `de-DE` gives `de-DE`; `zh-hans` gives `zh-Hans`; `xx-NOPE`, `""`, `"  "` and null give null.
- [ ] **Step 2: Run.** Expected: build error.
- [ ] **Step 3: Implement** `ParseOverride` (catch `CultureNotFoundException`, return null).
- [ ] **Step 4: Run.** Expected: 6 pass.
- [ ] **Step 5: Use it in `ApplyLanguage`,** first statement inside the `try`:

```csharp
#if DEBUG
            // L7: the layout harness picks the culture without reading or writing app-settings.json, and
            // past UiLanguage.Shipped, which still holds only en-US. Release builds never read the variable.
            if (ModManager.Core.Text.UiLanguage.ParseOverride(Environment.GetEnvironmentVariable("MMB_UI_LANGUAGE")) is { } forced)
            {
                ModManager.Core.Text.UiLanguage.Apply(forced);
                SetResourceLanguage(forced);
                return;
            }
#endif
```

The variable name is a token, not prose: mark the line `// not-prose: environment variable name` if the App prose fence counts it.
- [ ] **Step 6:** Build the App Debug (no app running; clean `obj`/`bin` first only if XAML changed). Expected: 0 errors. Then run the App fences: `--filter "FullyQualifiedName~AppProseFence|FullyQualifiedName~AppLocKeys"`. Expected: pass.
- [ ] **Step 7: Live check, de-DE.** With no `ModManager.App` running: start the Debug exe with `MMB_UI_LANGUAGE=de-DE` set for that process only (`$psi = [Diagnostics.ProcessStartInfo]::new($exe); $psi.Environment['MMB_UI_LANGUAGE']='de-DE'; [Diagnostics.Process]::Start($psi)`). Read `SettingsButton`'s UIA name. Expected: German (the de-DE value of `SettingsButton.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`). Check that `app-settings.json`'s modified time did not change. Close with `WindowPattern.Close()`.
- [ ] **Step 8: Commit.** `feat(l7): Debug-only MMB_UI_LANGUAGE picks the culture`

### Task 6: The probe (App, Debug only)

**Files:**
- Create: `src/ModManager.App/Diagnostics/LayoutProbe.cs` (whole file inside `#if DEBUG`)
- Modify: `src/ModManager.App/MainWindow.xaml.cs` (start it once the window is activated, inside `#if DEBUG`)
- Modify: `tests/ModManager.Tests/Text/app-prose-baseline.txt` only if the fence demands it; prefer `// not-prose: developer diagnostics` on each literal

**Interfaces:**
- Consumes: `TextMeasure`, `LayoutRules.Classify`, `LayoutFinding`, `LayoutReport.Save` (Task 3).
- Produces: `internal static class LayoutProbe { public static void Start(Window window); }`. Request file `<MMB_LAYOUT_PROBE>/request.json` = `{ "surface": "...", "size": "1280x800" }`. Report `<MMB_LAYOUT_PROBE>/<culture>/<surface>.<size>.json`. The probe deletes the request after writing the report, and writes `<folder>/probe-error.txt` with the exception text if a run throws.

- [ ] **Step 1: Implement.**
  - `Start`: read `MMB_LAYOUT_PROBE`; if empty, return. Create the folder. A `FileSystemWatcher` on `request.json` (Created, Changed) posts to `window.DispatcherQueue` with `DispatcherQueuePriority.Low` (after layout). Keep the watcher in a static field.
  - Run: deserialize the request (camelCase). Collect roots: `window.Content` plus `VisualTreeHelper.GetOpenPopupsForXamlRoot(window.Content.XamlRoot)` children. Walk with `VisualTreeHelper.GetChildrenCount/GetChild`.
  - For each `TextBlock` with `Visibility == Visible`, `ActualWidth > 0` and non-empty `Text`: build a clone `TextBlock` with the same `Text`, `FontFamily`, `FontSize`, `FontWeight`, `FontStyle`, `FontStretch`, `CharacterSpacing`, `TextWrapping = NoWrap`; `Measure(new Size(double.PositiveInfinity, double.PositiveInfinity))` gives `CloneWidth`. A second clone with the live `TextWrapping`, measured at `(ActualWidth, ∞)`, gives `CloneHeightAtLiveWidth`. `Wraps` = live `TextWrapping != NoWrap`. Bounds: `TransformToVisual(root).TransformBounds(new Rect(0, 0, ActualWidth, ActualHeight))`. Nearest clipping ancestor: walk `VisualTreeHelper.GetParent` up to the root; the first `ScrollViewer` stops the walk with no clip; else the first ancestor with a non-null `Clip`, or a `ScrollContentPresenter`, gives its transformed bounds' right and bottom.
  - `Id`: the element's `AutomationProperties.GetAutomationId`, else its `Name`, else the nearest ancestor's id with `>` and the type (`SettingsNexusGroup>TextBlock`).
  - `Font` findings (zh-Hans only): a `TextBlock` with any CJK character (U+4E00 to U+9FFF) whose `FontFamily.Source` names none of `Microsoft YaHei`, `Microsoft YaHei UI`, `SimSun`, `DengXian`, and is not the default `Segoe UI Variable` family that WinUI falls back from, is recorded as kind `font`. Record the family in `Type`. (This only lists; the run decides in Task 8 whether each is real.)
  - Write the report through `LayoutReport.Save`, then delete the request.
- [ ] **Step 2: Start it** from `MainWindow` after the first `Activated`, inside `#if DEBUG`, once.
- [ ] **Step 3: Build Debug and Release.** Debug: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`. Release: same with `-c Release --artifacts-path <scratch>/rel`. Expected: 0 errors in both. Then load the Release `ModManager.App.dll` with `[Reflection.Assembly]::LoadFile` in a fresh `pwsh` and check `GetType('ModManager.App.Diagnostics.LayoutProbe')` is null. Expected: null.
- [ ] **Step 4: Live check, en-US.** Start the Debug exe with `MMB_LAYOUT_PROBE=<scratch>/probe` and `MMB_UI_LANGUAGE=en-US`, wait for `SettingsButton`, write `request.json` `{ "surface": "LibraryView", "size": "now" }`. Expected: `<scratch>/probe/en-US/LibraryView.now.json` within 10 seconds, `request.json` gone, and the findings list readable. Write down how many findings; Task 8 owns them. Close with `WindowPattern.Close()`.
- [ ] **Step 5: Fences.** `--filter "FullyQualifiedName~AppProseFence|FullyQualifiedName~XamlProseFence|FullyQualifiedName~CorePurity"`. Expected: pass.
- [ ] **Step 6: Commit.** `feat(l7): Debug-only layout probe`

### Task 7: The harness

**Files:**
- Create: `scripts/measure-layout.ps1`
- Modify: `scripts/walk-surfaces.psd1` (add `LayoutOpen` entries, see Step 1)

**Interfaces:**
- Consumes: the probe's request and report files (Task 6), `MMB_UI_LANGUAGE` (Task 5), `L10n layout-check` (Task 4), `uia-lib.ps1`.
- Produces: `pwsh scripts/measure-layout.ps1 [-Cultures en-US,de-DE,ru-RU,zh-Hans] [-Sizes 1280x800,1024x700] [-GameId <id>] [-Exe <path>] -Out <folder>`. Exit 0 clean, 1 new findings or a failure, 2 refused to start.

- [ ] **Step 1: Decide the open-only surfaces by hand.** For `AddGameDialog` and `SavesDialog`, read their open path in code (`OnAddGame`, `OnSaves` in `MainWindow.xaml.cs` and the dialog constructors). A surface qualifies only if opening it writes nothing and starts no picker or network call. Add `LayoutOpen = @{ Opener = '<id>'; Needs = '<library|game-view>' }` to each one that qualifies, and ledger each yes or no with the line of code that decided it. A surface that does not qualify stays out.
- [ ] **Step 2: Write the script.**
  - Refuse (exit 2, "Close 626 first.") if `Get-Process ModManager.App` returns anything.
  - Read `walk-surfaces.psd1`. Measurable = kinds `settings`, `dialog`, `overlay`, `window`, plus entries with `LayoutOpen`.
  - Per culture: start the exe with `ProcessStartInfo` and the two variables on that process only. `Get-AppRoot` until it returns, then `Wait-Ready`. Clear `<Out>/<culture>/` first.
  - Per size: `TransformPattern.Resize` on the root window to the size in DIPs times the window's DPI scale (read the scale once from `[System.Windows.Forms.Screen]` or from the window's DPI via `GetDpiForWindow`; record the scale in `<Out>/run.txt`). Wait-Idle.
  - Per surface, library ones first, then game-view ones after invoking `GameRow.<GameId>` (default: the first `GameRow.*` in the source order from `Get-ItemsInOrder`), and `HomeButton` to return:
    - Open by `AutomationId` only (`SettingsButton` for settings; `Opener` for dialog, overlay and `LayoutOpen`; nothing for window). For a dialog, wait until `Test-ModalOpen` returns a name (10 seconds).
    - Write `request.json` (`{ surface, size }`), wait up to 10 seconds for the report. On a timeout, record "no report for <surface>" as a failure, read `probe-error.txt` if present, and go on to close.
    - Close: a modal closes with Escape (`SetFocus()` on the modal element, then `[System.Windows.Forms.SendKeys]::SendWait('{ESC}')`), then `Assert-NoModal`. An overlay closes by `CloseId`. A window needs nothing.
  - `finally`: close any modal, then `WindowPattern.Close()` on the app the script started, and wait for its process to end.
  - Then run `L10n layout-check --in <Out>` and print its lines. Write `<Out>/unmeasured.txt` listing every `none` and `shell` surface without `LayoutOpen`, with its reason. Exit 1 on any failure or new finding.
  - No English UI string appears in the script as a match target. Dialog titles are read only for the log.
- [ ] **Step 3: Prove the timeout path.** Run with the probe variable deliberately not set (add a hidden `-NoProbe` switch for this test). Expected: exit 1, "no report for SettingsDialog", the app closed by the script, `Get-Process ModManager.App` empty afterwards.
- [ ] **Step 4: Prove a German run reaches every surface.** `-Cultures de-DE -Sizes 1280x800`. Expected: one report per measurable surface under `<Out>/de-DE/`, no "no report" line, no modal left open, app closed. Findings may be present; Task 8 owns them.
- [ ] **Step 5: Commit.** `feat(l7): measure-layout harness`

### Task 8: Run the lane and fix what it finds

This task is split by surface. Each surface is one sub-task with its own commit, so a surface that needs a lot of work can land later without blocking the rest.

- [ ] **Step 1: First full run.** `pwsh scripts/measure-layout.ps1 -Out <workspace>/layout-1`. Save the full finding list to `<workspace>/layout-1-findings.txt`.
- [ ] **Step 2: Sort each finding** into one of three:
  - **Data that trims by design** (a mod, game, file or Nexus name in a row). Add a baseline line with `*` as the culture and the reason `data, trims by design`.
  - **A probe false positive.** Read the element live (Save-Shot of the region). If the text is fully visible, fix the probe or the rule with a failing test first (Task 3's tests or a new one), and ledger it.
  - **A real clip.** Fix it, in the spec's order: let it wrap; give it room (`Width` to `MinWidth`, a column to `Auto`); only then shorten the translation through the L6 pipeline (catalog, an independent verdict, `apply`, `generate`), with a review-log line saying why.
- [ ] **Step 3: Per surface, fix and commit.** After each XAML change: stop nothing (the harness closed its app), delete `src/ModManager.App/obj` and `bin`, rebuild Debug, rerun the harness for that surface's cultures, and commit `fix(layout): <surface> fits in every language`. The known carries land here: the two German Nexus sort labels, the long Russian labels (task-1797354243524-88lqau77m), and any zh `font` finding.
- [ ] **Step 4: en-US walks unchanged.** Before the first fix, take `walk-surface-text.ps1` walks of every walkable surface in en-US into `<workspace>/walk-before/`. After the last fix, take them again into `walk-after/` and diff. Expected: identical, or differing only in date lines. A difference elsewhere is a regression: fix it before Task 9.
- [ ] **Step 5: Clean run.** `pwsh scripts/measure-layout.ps1 -Out <workspace>/layout-final`. Expected: exit 0.

### Task 9: Docs and the record

- [ ] **Step 1:** `.claude/rules/layout-lane.md`: what the lane measures, how to run it, the baseline rule (data only, never a sentence), the fix order, and the Escape-to-close reason. Force-add it (`git add -f`).
- [ ] **Step 2:** `docs/smoke-tests/pending.md`: an entry "Layout in every language" with the command and the expected exit 0.
- [ ] **Step 3:** `docs/roadmap.md`: mark L7 done with one line (what landed, the final finding count by kind, the surfaces left unmeasured).
- [ ] **Step 4:** Release suite: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path <scratch>/rel-suite > <workspace>/final-suite.txt`. Expected: 0 failed. Clean Debug App build with `-p:Version=0.31.0`. Expected: 0 errors.
- [ ] **Step 5: Commit.** `docs(l7): layout lane rule, smoke entry and roadmap`
- [ ] **Step 6:** Close the dashboard carries that landed (task-1797352750311-50t82q3k0 and its zh subtask, task-1797354243524-88lqau77m) with the commit that closed each, and log one decision for the lane's first results.
