# L2 PR 1: Core text foundation and the state strip, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Core gets a resource table for its sentences (`CoreText` over `CoreStrings.resx`), the fences that keep new
English out of Core, and the state strip surface converted, with every sentence a person sees byte-identical.

**Architecture:** Core reads sentences by key from a neutral `.resx` through `ResourceManager`; the process's
`CurrentUICulture` picks the language. Tests pin the invariant culture; the agent tool pins it at startup so it stays
English from the same file. An internal, async-local `ITextTable` override lets tests prove a surface reads the table.

**Tech Stack:** .NET 10, C#, xUnit 2.9, `System.Resources.ResourceManager` (BCL, no WinUI).

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (approved 2026-12-13).

## Global Constraints

- Branch `feat/l2-core-text-foundation` off `master`. Conventional commits, area `core-text` (e.g. `feat(core-text): ...`).
- Every commit ends with: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`.
- The English a person sees is **byte-identical** before and after. No copy edits ride along. A pin that goes red is a
  bug in the conversion, never a reason to edit the pin.
- Core stays pure: no WinUI / WinRT / App reference (`CorePurityTests`).
- Dates keep their current explicit `CultureInfo.InvariantCulture` format in this PR. Ruling C (dates follow the UI
  language) lands in L3, when the App sets `CurrentCulture` from the language setting; flipping it now would put a
  Windows-region month name into an English sentence.
- Resource keys are `<Surface>_<Thing>` in PascalCase. Plural families are `<Key>_one`, `<Key>_other` (English), with
  the count as `{0}`.
- No leading or trailing spaces in resource values. Compose sentences with `" "` in code, so a translator never has to
  preserve invisible whitespace.
- No translations in this PR. `CoreStrings.resx` is the only resource file.
- `docs/cart-runs/` stays untracked.

## Review Focus

1. **A Windows install in Russian (or any language with no satellite yet) asking for a plural.** Plural picks `_few` or
   `_many`, which the English table lacks. Expected: the English plural, never a key on screen and never a throw.
   Pinned in Task 2 (`A_culture_with_no_table_gets_the_English_plural`).
2. **Machines in a time zone far from UTC.** The snapshot's stamps are 12:00 UTC so `ToLocalTime()` lands on the same
   calendar day from UTC-11 to UTC+11. Expected: the golden file passes on any dev box and on CI.
3. **A test that swaps the table running beside other tests.** xUnit runs classes in parallel. Expected: the override
   is async-local, so no other test ever sees a wrapped string. Pinned in Task 2
   (`The_test_table_does_not_leak_out_of_its_scope`).
4. **A missing key in a Release build.** Expected: the key itself, not a crash. Debug throws so tests catch it. Pinned
   in Task 2.
5. **The agent tool while the App runs in another language.** Expected: the agent's sentences stay plain English.
   Pinned in Task 7.

---

### Task 1: Pin today's English for the state strip surface (before any change)

**Files:**
- Create: `tests/ModManager.Tests/Text/StateStripEnglishSnapshotTests.cs`
- Create: `tests/ModManager.Tests/Text/state-strip-english.golden.txt` (generated, then committed)

**Interfaces:**
- Consumes: `GameStateStrip.For`, `GameStateStrip.PatchDayChip`, `PatchDay.LibraryLine`, `KnownGoodDiff.Describe`,
  `KnownGood.Explain`, `KnownGood.Offer`, `KnownGood.Snapshot`, `BrokenModLogs.Summary` (all existing).
- Produces: a golden file every later task must keep green, unedited.

- [ ] **Step 1: Write the snapshot test**

```csharp
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Text;

/// <summary>
/// Every sentence the state strip surface can say, captured from the code as it was before L2 moved its English into
/// CoreStrings.resx. The conversion is behavior-preserving, so this file must stay green and unedited through it: a
/// difference is a conversion bug. Regenerate only on a deliberate copy change, with MMB_UPDATE_GOLDEN=1.
/// Stamps are 12:00 UTC so ToLocalTime() lands on the same day in any zone from UTC-11 to UTC+11.
/// </summary>
public class StateStripEnglishSnapshotTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ExeNoon = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);

    private static string GoldenPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "tests", "ModManager.Tests", "Text", "state-strip-english.golden.txt");
    }

    private static Mod M(string name, bool on, string location = "mods")
        => new() { Name = name, Enabled = on, Location = location };

    private static IEnumerable<(string Case, string Value)> Chips(string name, GameStateConditions c)
    {
        foreach (var chip in GameStateStrip.For(c))
        {
            yield return ($"{name}/{chip.Id}/label", chip.Label);
            yield return ($"{name}/{chip.Id}/detail", chip.Detail);
            yield return ($"{name}/{chip.Id}/action", chip.ActionLabel ?? "<null>");
            yield return ($"{name}/{chip.Id}/secondary", chip.SecondaryActionLabel ?? "<null>");
            yield return ($"{name}/{chip.Id}/tertiary", chip.TertiaryActionLabel ?? "<null>");
        }
    }

    private static PatchDayVerdict Verdict(PatchDayState state, PatchDayChoice choice = PatchDayChoice.None,
        StaleLoader? loader = null, DateTime? exe = null, string? restoreError = null, bool record = true)
        => new(state, false,
            record ? new PatchDayRecord { BuildId = "2", DetectedUtc = Noon, Choice = choice, RestorePointError = restoreError } : null,
            loader, null, exe, false);

    private static IEnumerable<(string Case, string Value)> All()
    {
        var everything = new GameStateConditions
        {
            BanRisk = true, LaunchOptionsNeeded = true, MissingFrameworks = "UE4SS — loader present, runtime missing",
            SetupDrift = true, SteamUpdated = true, StaleLoader = "ModEngine2 is older than the game.",
            BrokenOnUpdate = "1 mod failed.", CoopLauncherMissing = true, MpWarning = "Mods may desync co-op.",
            LoadOrderPrefixed = "3 plugins carry a load-order prefix from 626.", LoadOrderPrefixBreaks = true,
            HeldBackup = "12 mods and 79 save files", VortexReDeployed = true,
        };
        foreach (var x in Chips("everything", everything)) yield return x;
        foreach (var x in Chips("steam-message", new GameStateConditions { SteamUpdated = true, SteamMessage = "  Custom.  " })) yield return x;
        foreach (var x in Chips("vortex-managed", new GameStateConditions { VortexManaged = true })) yield return x;
        foreach (var x in Chips("prefix-info", new GameStateConditions { LoadOrderPrefixed = "2 paks renamed.", LoadOrderPrefixBreaks = false })) yield return x;

        var masters = new (string Name, MissingMaster[] List)[]
        {
            ("master-on-0", [new("A.esp", "B.esm", "B.esm")]),
            ("master-will-1", [new("A.esp", "B.esm", null), new("C.esp", "B.esm", null)]),
            ("master-off-3", [new("A.esp", "B.esm", "B.esm", TurnedOffByGame: true), new("C.esp", "D.esm", null), new("E.esp", "D.esm", null), new("F.esp", "D.esm", null)]),
        };
        foreach (var (name, list) in masters)
            foreach (var x in Chips(name, new GameStateConditions { MissingMasters = list })) yield return x;

        var loader = new StaleLoader("ModEngine2", "C:/g/modengine2.dll", ExeNoon, null);
        var verdicts = new (string Name, PatchDayVerdict V, string? Game)[]
        {
            ("pd-vanilla", Verdict(PatchDayState.PlayingVanilla), "Elden Ring"),
            ("pd-update-named", Verdict(PatchDayState.UpdateAvailable, loader: loader), "Elden Ring"),
            ("pd-update-unnamed", Verdict(PatchDayState.UpdateAvailable), "Elden Ring"),
            ("pd-loader-updated", Verdict(PatchDayState.LoaderUpdated), "Elden Ring"),
            ("pd-modded", Verdict(PatchDayState.Patched, PatchDayChoice.Modded), "Elden Ring"),
            ("pd-modded-nogame", Verdict(PatchDayState.Patched, PatchDayChoice.Modded), null),
            ("pd-patched-dated", Verdict(PatchDayState.Patched, exe: ExeNoon), "Elden Ring"),
            ("pd-patched-record-date", Verdict(PatchDayState.Patched), "Elden Ring"),
            ("pd-patched-undated", Verdict(PatchDayState.Patched, record: false), "  "),
            ("pd-patched-vanilla-choice", Verdict(PatchDayState.Patched, PatchDayChoice.Vanilla, exe: ExeNoon), "Elden Ring"),
            ("pd-restore-error", Verdict(PatchDayState.Patched, exe: ExeNoon, restoreError: " Disk full. "), "Elden Ring"),
        };
        foreach (var (name, v, game) in verdicts)
        {
            var chip = GameStateStrip.PatchDayChip(v, game, TimeZoneInfo.Utc);
            yield return ($"{name}/label", chip.Label);
            yield return ($"{name}/detail", chip.Detail);
            yield return ($"{name}/action", chip.ActionLabel ?? "<null>");
            yield return ($"{name}/secondary", chip.SecondaryActionLabel ?? "<null>");
            yield return ($"{name}/tertiary", chip.TertiaryActionLabel ?? "<null>");
        }

        var rec = new PatchDayRecord { BuildId = "2", DetectedUtc = Noon };
        yield return ("library/null", PatchDay.LibraryLine(null, LaunchMode.Modded) ?? "<null>");
        yield return ("library/vanilla-vanilla", PatchDay.LibraryLine(rec with { Choice = PatchDayChoice.Vanilla }, LaunchMode.Vanilla) ?? "<null>");
        yield return ("library/vanilla-modded", PatchDay.LibraryLine(rec with { Choice = PatchDayChoice.Vanilla }, LaunchMode.Modded) ?? "<null>");
        yield return ("library/none", PatchDay.LibraryLine(rec, LaunchMode.Modded) ?? "<null>");

        var diffs = new (string Name, KnownGoodDiff D)[]
        {
            ("kg-nothing", new(Noon, false, [], [], [])),
            ("kg-updated", new(Noon, true, [], [], [])),
            ("kg-on-1", new(Noon, false, ["A"], [], [])),
            ("kg-on-2-off-3", new(Noon, false, ["A", "B"], ["C", "D", "E"], [])),
            ("kg-all-5", new(Noon, true, ["A", "B", "C", "D", "E"], ["F"], ["G", "H"])),
        };
        foreach (var (name, d) in diffs) yield return ($"{name}/describe", d.Describe() ?? "<null>");

        var then = KnownGood.Snapshot([M("Keep", true), M("Gone", true), M("Gone Too", true), M("Was Off", false)], ExeNoon, Noon);
        var nowOneRemoved = new[] { M("Keep", true), M("Gone Too", true), M("Was Off", true) };
        var nowTwoRemoved = new[] { M("Keep", true), M("Was Off", true) };
        yield return ("kg-offer-1/detail", KnownGood.Offer(then, nowOneRemoved, ExeNoon)?.Detail ?? "<null>");
        yield return ("kg-offer-1/action", KnownGood.Offer(then, nowOneRemoved, ExeNoon)?.ActionLabel ?? "<null>");
        yield return ("kg-offer-2-updated/detail", KnownGood.Offer(then, nowTwoRemoved, ExeNoon.AddDays(2))?.Detail ?? "<null>");
        yield return ("kg-explain", KnownGood.Explain("Launched.", [new LoaderOutcome("ModEngine2", LoadVerdict.DidNotRun, "no log")], then, nowOneRemoved, ExeNoon));

        yield return ("broken/1-dated", BrokenModLogs.Summary([new BrokenMod("Alpha", "a.log", Noon, "x")], ExeNoon) ?? "<null>");
        yield return ("broken/3-undated", BrokenModLogs.Summary(
            [new BrokenMod("charlie", "c.log", Noon, "x"), new BrokenMod("Alpha", "a.log", Noon, "x"), new BrokenMod("bravo", "b.log", Noon, "x")], null) ?? "<null>");
    }

    [Fact]
    public void The_state_strip_says_exactly_what_it_said_before_L2()
    {
        var actual = string.Join("\n", All().Select(x => $"{x.Case}\t{x.Value}")) + "\n";
        var path = GoldenPath();
        if (Environment.GetEnvironmentVariable("MMB_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(path, actual);
            return;
        }
        Assert.True(File.Exists(path), $"Golden file missing: {path}. Generate it with MMB_UPDATE_GOLDEN=1.");
        Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), actual);
    }
}
```

- [ ] **Step 2: Generate the golden file from today's code**

Run (PowerShell): `$env:MMB_UPDATE_GOLDEN='1'; dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~StateStripEnglishSnapshotTests"; Remove-Item Env:MMB_UPDATE_GOLDEN`
Expected: PASS, and `tests/ModManager.Tests/Text/state-strip-english.golden.txt` exists.

- [ ] **Step 3: Read the golden file**

Open it and check by eye that each line carries a real sentence (no `<null>` where a chip should have text, the Patch
Day dates read `Nov 4`, the master chips name `A.esp` and `B.esm`). It is the contract for the rest of the PR.

- [ ] **Step 4: Run it as a check**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~StateStripEnglishSnapshotTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add tests/ModManager.Tests/Text/StateStripEnglishSnapshotTests.cs tests/ModManager.Tests/Text/state-strip-english.golden.txt
git commit -m "test(core-text): pin the state strip's English before L2 moves it"
```

The repo's `.gitattributes` decides the golden file's line endings; the test normalizes `\r\n` so either works.

---

### Task 2: `CoreText`, plurals and the test culture

**Files:**
- Create: `src/ModManager.Core/Text/CoreStrings.resx`
- Create: `src/ModManager.Core/Text/CoreText.cs`
- Create: `src/ModManager.Core/Text/Plurals.cs`
- Create: `tests/ModManager.Tests/Text/CultureTestEnvironment.cs`
- Create: `tests/ModManager.Tests/Text/PseudoTable.cs`
- Create: `tests/ModManager.Tests/Text/CoreTextTests.cs`

**Interfaces:**
- Produces (used by Tasks 3-7):
  - `public static class CoreText` in `ModManager.Core.Text`: `string Get(string key)`,
    `string Format(string key, params object?[] args)`, `string Plural(string key, long n, params object?[] args)`,
    `string FormatInvariant(string key, params object?[] args)`.
  - `internal interface ITextTable { string? Get(string key, CultureInfo culture); }`
  - `internal static IDisposable CoreText.UseTable(ITextTable table)` (async-local, for tests).
  - `public static class Plurals`: `string Category(CultureInfo culture, long count)`,
    `IReadOnlyDictionary<string, string[]> Required`.
  - Test helpers: `PseudoTable` (wraps every value in `[` `]` for any non-invariant culture), and the module
    initializer pinning `CultureInfo.DefaultThreadCurrentUICulture` to invariant.

- [ ] **Step 1: Write the failing tests**

`tests/ModManager.Tests/Text/CultureTestEnvironment.cs`:

```csharp
using System.Globalization;
using System.Runtime.CompilerServices;

namespace ModManager.Tests.Text;

/// <summary>Every test reads Core's sentences in the neutral (English) table, whatever language the machine runs.
/// Only the UI culture is pinned: number and date formatting stay as they were for every existing test.</summary>
internal static class CultureTestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }
}
```

`tests/ModManager.Tests/Text/PseudoTable.cs`:

```csharp
using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>The English table, wrapped in brackets for any culture but the invariant one. A surface that reads the
/// table comes back wrapped under a non-invariant culture; one that still writes a literal does not.</summary>
internal sealed class PseudoTable : ITextTable
{
    private readonly ITextTable _english = CoreText.DefaultTable;

    public string? Get(string key, CultureInfo culture)
    {
        var value = _english.Get(key, CultureInfo.InvariantCulture);
        if (value is null) return null;
        return culture.Equals(CultureInfo.InvariantCulture) ? value : "[" + value + "]";
    }
}

/// <summary>Sets this thread's UI culture and restores it.</summary>
internal sealed class UiCultureScope : IDisposable
{
    private readonly CultureInfo _was = CultureInfo.CurrentUICulture;
    public UiCultureScope(string name) => CultureInfo.CurrentUICulture = new CultureInfo(name);
    public void Dispose() => CultureInfo.CurrentUICulture = _was;
}
```

`tests/ModManager.Tests/Text/CoreTextTests.cs`:

```csharp
using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextTests
{
    [Fact]
    public void Get_reads_the_neutral_table()
        => Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));

    [Fact]
    public void Format_fills_the_arguments()
        => Assert.Equal("Probe with Alpha and 3.", CoreText.Format("CoreText_ProbeFormat", "Alpha", 3));

    [Theory]
    [InlineData(1, "1 probe")]
    [InlineData(0, "0 probes")]
    [InlineData(2, "2 probes")]
    [InlineData(21, "21 probes")]
    public void Plural_picks_the_English_form(long n, string expected)
        => Assert.Equal(expected, CoreText.Plural("CoreText_ProbeCount", n));

    [Fact]
    public void A_culture_with_no_table_gets_the_English_plural()
    {
        // Russian asks for _few at 3. No Russian table exists, so the English _other answers, never the key.
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal("3 probes", CoreText.Plural("CoreText_ProbeCount", 3));
        Assert.Equal("5 probes", CoreText.Plural("CoreText_ProbeCount", 5));
    }

    [Fact]
    public void A_culture_with_no_table_gets_the_English_sentence()
    {
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));
    }

    [Fact]
    public void FormatInvariant_is_English_whatever_the_culture()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal("[Probe with Alpha and 3.]", CoreText.Format("CoreText_ProbeFormat", "Alpha", 3));
        Assert.Equal("Probe with Alpha and 3.", CoreText.FormatInvariant("CoreText_ProbeFormat", "Alpha", 3));
    }

    [Fact]
    public void A_missing_key_throws_in_debug()
        => Assert.Throws<KeyNotFoundException>(() => CoreText.Get("CoreText_NoSuchKey"));

    [Fact]
    public async Task The_test_table_does_not_leak_out_of_its_scope()
    {
        using var _ = new UiCultureScope("de-DE");
        var other = Task.Run(() =>
        {
            using var c = new UiCultureScope("de-DE");
            Thread.Sleep(50);
            return CoreText.Get("CoreText_Probe");
        });
        using (CoreText.UseTable(new PseudoTable()))
            Assert.Equal("[Probe sentence for the table.]", CoreText.Get("CoreText_Probe"));
        Assert.Equal("Probe sentence for the table.", await other);
        Assert.Equal("Probe sentence for the table.", CoreText.Get("CoreText_Probe"));
    }

    [Theory]
    [InlineData("en-US", 1, "one")]
    [InlineData("en-US", 0, "other")]
    [InlineData("de-DE", 1, "one")]
    [InlineData("de-DE", 2, "other")]
    [InlineData("ru-RU", 1, "one")]
    [InlineData("ru-RU", 21, "one")]
    [InlineData("ru-RU", 11, "many")]
    [InlineData("ru-RU", 3, "few")]
    [InlineData("ru-RU", 14, "many")]
    [InlineData("ru-RU", 5, "many")]
    [InlineData("zh-Hans", 1, "other")]
    [InlineData("zh-Hans", 7, "other")]
    public void Plurals_follow_CLDR_for_the_wave_one_languages(string culture, long n, string expected)
        => Assert.Equal(expected, Plurals.Category(new CultureInfo(culture), n));
}
```

The `A_missing_key_throws_in_debug` test assumes the suite runs Debug (the default for `dotnet test`). If CI ever runs
the suite in Release, the test needs `#if DEBUG` around it.

- [ ] **Step 2: Run the tests to watch them fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreTextTests"`
Expected: build FAILS, `The type or namespace name 'Text' does not exist in the namespace 'ModManager.Core'`.

- [ ] **Step 3: Write the table and the code**

`src/ModManager.Core/Text/CoreStrings.resx` (the probe keys stay: the key fence in Task 6 exempts the `CoreText_`
prefix, and they are the table's own self-test):

```xml
<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <!-- Every sentence Core shows a person (L2, docs/superpowers/specs/2026-12-13-l2-core-text-design.md).
       Keys are <Surface>_<Thing>. Plural families are <Key>_one / <Key>_other, the count as {0}.
       No leading or trailing spaces in a value: compose with " " in code. -->
  <data name="CoreText_Probe" xml:space="preserve"><value>Probe sentence for the table.</value></data>
  <data name="CoreText_ProbeFormat" xml:space="preserve"><value>Probe with {0} and {1}.</value></data>
  <data name="CoreText_ProbeCount_one" xml:space="preserve"><value>{0} probe</value></data>
  <data name="CoreText_ProbeCount_other" xml:space="preserve"><value>{0} probes</value></data>
</root>
```

`src/ModManager.Core/Text/Plurals.cs`:

```csharp
using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>
/// CLDR cardinal plural categories for the shipped languages, integers only (counts here are never fractional).
/// Ported from RoRoRo's Plurals.cs (ROROROblox.App/Localization) and moved to Core so both Core and the App reach it.
/// A plural string is a family of keys, one per category a language needs; an unknown language uses English's split.
/// </summary>
public static class Plurals
{
    /// <summary>The categories each wave-one language must supply. Drives the L3 plural fence.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Required = new Dictionary<string, string[]>
    {
        ["en"] = ["one", "other"],
        ["de"] = ["one", "other"],
        ["ru"] = ["one", "few", "many"],
        ["zh"] = ["other"],
    };

    public static string Category(CultureInfo culture, long count)
    {
        var n = Math.Abs(count);
        var m10 = n % 10;
        var m100 = n % 100;
        return culture.TwoLetterISOLanguageName switch
        {
            "ru" => m10 == 1 && m100 != 11 ? "one"
                  : m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14) ? "few"
                  : "many",
            "zh" => "other",
            _ => n == 1 ? "one" : "other",
        };
    }
}
```

`src/ModManager.Core/Text/CoreText.cs`:

```csharp
using System.Globalization;
using System.Resources;

namespace ModManager.Core.Text;

/// <summary>Where Core's sentences come from: a table, by key, in the language the process asks for.</summary>
internal interface ITextTable
{
    string? Get(string key, CultureInfo culture);
}

internal sealed class ResourceTable : ITextTable
{
    private static readonly ResourceManager Manager =
        new("ModManager.Core.Text.CoreStrings", typeof(ResourceTable).Assembly);

    public string? Get(string key, CultureInfo culture) => Manager.GetString(key, culture);
}

/// <summary>
/// Every sentence Core shows a person, by key (L2 spec, docs/superpowers/specs/2026-12-13-l2-core-text-design.md).
/// The language is the process's <see cref="CultureInfo.CurrentUICulture"/>: the App sets it from the language
/// setting, the agent tool pins the invariant culture and so stays English from the same table.
/// </summary>
public static class CoreText
{
    internal static readonly ITextTable DefaultTable = new ResourceTable();
    private static readonly AsyncLocal<ITextTable?> Override = new();

    private static ITextTable Table => Override.Value ?? DefaultTable;

    public static string Get(string key) => Lookup(key, CultureInfo.CurrentUICulture);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Lookup(key, CultureInfo.CurrentUICulture), args);

    /// <summary>A plural family: <c>key_one</c>, <c>key_few</c>, … picked by the UI culture's rule, with the count
    /// as <c>{0}</c> and <paramref name="args"/> after it. When the culture's form is missing (no table for that
    /// language yet), English's rule picks the English form, so a Russian Windows never shows a key.</summary>
    public static string Plural(string key, long n, params object?[] args)
    {
        var ui = CultureInfo.CurrentUICulture;
        var value = Table.Get($"{key}_{Plurals.Category(ui, n)}", ui)
            ?? Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}", ui);
        return string.Format(CultureInfo.CurrentCulture, value, [n, .. args]);
    }

    /// <summary>The English sentence, whatever the culture: for logs, never for a person.</summary>
    public static string FormatInvariant(string key, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture, Lookup(key, CultureInfo.InvariantCulture), args);

    /// <summary>Tests only: read from <paramref name="table"/> on this async flow until disposed.</summary>
    internal static IDisposable UseTable(ITextTable table)
    {
        var was = Override.Value;
        Override.Value = table;
        return new Restore(() => Override.Value = was);
    }

    private static string Lookup(string key, CultureInfo culture)
    {
        if (Table.Get(key, culture) is { } value) return value;
#if DEBUG
        throw new KeyNotFoundException("CoreStrings has no key " + key); // not-prose
#else
        return key;
#endif
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
```

- [ ] **Step 4: Run the tests to watch them pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreTextTests"`
Expected: PASS, 24 tests (8 facts, 4 plural rows, 12 CLDR rows).

If `Get_reads_the_neutral_table` fails with `MissingManifestResourceException`, the embedded resource name differs
from `ModManager.Core.Text.CoreStrings`. Find the real name with
`[System.Reflection.Assembly]::LoadFrom('src/ModManager.Core/bin/Debug/net10.0/ModManager.Core.dll').GetManifestResourceNames()`
and set the `ResourceManager` base name to it. Ledger the ruling.

- [ ] **Step 5: Run the whole suite**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: PASS, nothing else changed (the module initializer touches only the UI culture).

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.Core/Text tests/ModManager.Tests/Text/CultureTestEnvironment.cs tests/ModManager.Tests/Text/PseudoTable.cs tests/ModManager.Tests/Text/CoreTextTests.cs
git commit -m "feat(core-text): CoreText reads Core's sentences from a table by key"
```

---

### Task 3: `CoreTextException` and the English error log

**Files:**
- Create: `src/ModManager.Core/Text/CoreTextException.cs`
- Modify: `src/ModManager.App/Services/AppDiagnostics.cs` (`Log(string source, Exception ex)`)
- Modify: `src/ModManager.Core/Text/CoreStrings.resx` (one probe key)
- Create: `tests/ModManager.Tests/Text/CoreTextExceptionTests.cs`

**Interfaces:**
- Consumes: `CoreText.Format`, `CoreText.FormatInvariant`, `CoreText.UseTable`, `PseudoTable`, `UiCultureScope` (Task 2).
- Produces: `public class CoreTextException : Exception` with `CoreTextException(string textKey, object?[] textArgs,
  Exception? inner = null)`, `string TextKey`, `IReadOnlyList<object?> TextArgs`, `string EnglishMessage`;
  `public sealed class CoreUserException : CoreTextException` (same constructor);
  `public static class CoreTextLog` with `string Describe(Exception ex)`. PR 2 converts the throws onto these.

- [ ] **Step 1: Write the failing tests**

Add to `CoreStrings.resx`, after the probes:

```xml
  <data name="CoreText_ProbeError" xml:space="preserve"><value>Couldn't probe {0}.</value></data>
```

`tests/ModManager.Tests/Text/CoreTextExceptionTests.cs`:

```csharp
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextExceptionTests
{
    [Fact]
    public void The_message_is_in_the_UI_language_and_the_log_copy_is_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var e = new CoreUserException("CoreText_ProbeError", ["Alpha"]);

        Assert.Equal("[Couldn't probe Alpha.]", e.Message);
        Assert.Equal("Couldn't probe Alpha.", e.EnglishMessage);
        Assert.Equal("CoreText_ProbeError", e.TextKey);
        Assert.Equal(new object?[] { "Alpha" }, e.TextArgs);
    }

    [Fact]
    public void The_log_line_names_the_type_the_English_and_the_key()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Exception thrown;
        try { throw new CoreUserException("CoreText_ProbeError", ["Alpha"], new IOException("disk")); }
        catch (Exception e) { thrown = e; }

        var line = CoreTextLog.Describe(thrown);

        Assert.StartsWith("ModManager.Core.Text.CoreUserException: Couldn't probe Alpha. [CoreText_ProbeError]", line);
        Assert.Contains("---> System.IO.IOException: disk", line);
        Assert.DoesNotContain("[Couldn't", line);
        Assert.Contains(nameof(The_log_line_names_the_type_the_English_and_the_key), line); // the stack trace rides along
    }

    [Fact]
    public void Any_other_exception_logs_as_it_always_did()
    {
        var e = new InvalidOperationException("plain");
        Assert.Equal(e.ToString(), CoreTextLog.Describe(e));
    }
}
```

- [ ] **Step 2: Run them to watch them fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreTextExceptionTests"`
Expected: build FAILS, `The type or namespace name 'CoreUserException' could not be found`.

- [ ] **Step 3: Write the exceptions**

`src/ModManager.Core/Text/CoreTextException.cs`:

```csharp
namespace ModManager.Core.Text;

/// <summary>An exception whose message a person reads. <see cref="Exception.Message"/> is in the UI language; the key
/// and arguments ride along so the error log can write <see cref="EnglishMessage"/> instead, keeping
/// app-errors.log English and searchable whatever language the user runs.</summary>
public class CoreTextException : Exception
{
    public CoreTextException(string textKey, object?[] textArgs, Exception? inner = null)
        : base(CoreText.Format(textKey, textArgs), inner)
    {
        TextKey = textKey;
        TextArgs = textArgs;
    }

    public string TextKey { get; }
    public IReadOnlyList<object?> TextArgs { get; }
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}

/// <summary>The general case: Core refuses or fails and says why, in a sentence a person reads. Replaces
/// <c>throw new InvalidOperationException("Couldn't …")</c> wherever that message reaches the screen.</summary>
public sealed class CoreUserException(string textKey, object?[] textArgs, Exception? inner = null)
    : CoreTextException(textKey, textArgs, inner);

/// <summary>How an exception is written to a log: English for a <see cref="CoreTextException"/>, unchanged otherwise.</summary>
public static class CoreTextLog
{
    public static string Describe(Exception ex)
    {
        if (ex is not CoreTextException c) return ex.ToString();
        var line = $"{c.GetType().FullName}: {c.EnglishMessage} [{c.TextKey}]";
        if (c.InnerException is { } inner) line += $"{Environment.NewLine} ---> {Describe(inner)}";
        if (c.StackTrace is { } stack) line += Environment.NewLine + stack;
        return line;
    }
}
```

- [ ] **Step 4: Run them to watch them pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreTextExceptionTests"`
Expected: PASS, 3 tests.

- [ ] **Step 5: Route the App's error log through it**

In `src/ModManager.App/Services/AppDiagnostics.cs`, replace

```csharp
    public static void Log(string source, Exception ex) => Write(source, ex.ToString());
```

with

```csharp
    /// <summary>Log an exception under a short source tag (e.g. "ui", "popular-pick"). A Core exception a person read
    /// in their language is logged in English (<see cref="ModManager.Core.Text.CoreTextLog"/>).</summary>
    public static void Log(string source, Exception ex) => Write(source, ModManager.Core.Text.CoreTextLog.Describe(ex));
```

and delete the old one-line summary above it. Build the App to prove it compiles (the App is not under test):

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -v q -nologo`
Expected: `Build succeeded`, 0 warnings. If ModManager.App is running, stop and say so rather than build over it.

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.Core/Text/CoreTextException.cs src/ModManager.Core/Text/CoreStrings.resx src/ModManager.App/Services/AppDiagnostics.cs tests/ModManager.Tests/Text/CoreTextExceptionTests.cs
git commit -m "feat(core-text): exceptions a person reads carry their key, and the error log stays English"
```

---

### Task 4: The agent tool pins English

**Files:**
- Create: `src/ModManager.Mcp/McpCulture.cs`
- Modify: `src/ModManager.Mcp/Program.cs` (first statement)
- Create: `tests/ModManager.Tests/Mcp/McpCultureTests.cs`

**Interfaces:**
- Consumes: nothing from earlier tasks (Task 7 adds the end-to-end proof).
- Produces: `public static class McpCulture { public static void Pin(); }` in `ModManager.Mcp`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Globalization;

namespace ModManager.Tests.Mcp;

public class McpCultureTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Mcp")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Pin_sets_the_invariant_UI_culture()
    {
        var was = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
            ModManager.Mcp.McpCulture.Pin();
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
            Assert.Equal(CultureInfo.InvariantCulture, CultureInfo.DefaultThreadCurrentUICulture);
        }
        finally
        {
            CultureInfo.CurrentUICulture = was;
        }
    }

    [Fact]
    public void The_agent_tool_pins_English_before_anything_else_runs()
    {
        var program = File.ReadAllLines(Path.Combine(RepoRoot(), "src", "ModManager.Mcp", "Program.cs"));
        var firstCode = program.Select(l => l.Trim())
            .First(l => l.Length > 0 && !l.StartsWith("//") && !l.StartsWith("using "));
        Assert.Equal("ModManager.Mcp.McpCulture.Pin();", firstCode);
    }
}
```

- [ ] **Step 2: Run them to watch them fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~McpCultureTests"`
Expected: build FAILS, `The type or namespace name 'McpCulture' does not exist`.

- [ ] **Step 3: Write it**

`src/ModManager.Mcp/McpCulture.cs`:

```csharp
using System.Globalization;

namespace ModManager.Mcp;

/// <summary>
/// The agent tool stays English (ruling D, 2026-12-13): agents read and parse its strings. Core's sentences come from
/// CoreStrings.resx in whatever UI culture the process has, so the tool pins the invariant one and gets the neutral
/// English, the same English the App shows, from the same file. Only the UI culture: numbers and dates in tool output
/// are unchanged.
/// </summary>
public static class McpCulture
{
    public static void Pin()
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }
}
```

In `src/ModManager.Mcp/Program.cs`, insert as the first statement, after the `using` lines and before the comment block
that starts `// The 626 Mod Launcher agent-access MCP server (stdio).`:

```csharp
// English, whatever language Windows runs: Core's sentences come from its table by UI culture (L2).
ModManager.Mcp.McpCulture.Pin();

```

- [ ] **Step 4: Run them to watch them pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~McpCultureTests"`
Expected: PASS, 2 tests.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Mcp/McpCulture.cs src/ModManager.Mcp/Program.cs tests/ModManager.Tests/Mcp/McpCultureTests.cs
git commit -m "feat(core-text): the agent tool pins English before it answers anything"
```

---

### Task 5: The prose fence, with today's baseline

**Files:**
- Create: `tests/ModManager.Tests/Text/CoreProseScanner.cs`
- Create: `tests/ModManager.Tests/Text/CoreProseFenceTests.cs`
- Create: `tests/ModManager.Tests/Text/core-prose-baseline.txt` (generated, then committed)

**Interfaces:**
- Consumes: nothing.
- Produces: `CoreProseScanner.LooksLikeProse(string body)`, `CoreProseScanner.Count(string source)`, the baseline file
  (one `path<TAB>count` line per Core file with prose, forward slashes, sorted ordinal). Every later surface PR lowers
  its files' counts in the same commit.

- [ ] **Step 1: Write the scanner and its tests**

`tests/ModManager.Tests/Text/CoreProseScanner.cs`:

```csharp
using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>
/// Finds English sentences written as literals in C# source, by SHAPE: RoRoRo's fence banned a member name
/// (string Message) and seven composers slipped past it. A literal counts as prose when, with its {holes} and escapes
/// removed, it holds at least two words of two or more letters and a space. Skipped: comment lines, attribute lines,
/// argument-exception throws (programmer errors), lines marked // not-prose, and raw """ strings (config templates).
/// </summary>
internal static class CoreProseScanner
{
    private static readonly Regex RawString = new("\"\"\"[\\s\\S]*?\"\"\"", RegexOptions.Compiled);
    private static readonly Regex Literal = new("(?:\\$@|@\\$|\\$|@)?\"((?:[^\"\\\\\\r\\n]|\\\\.)*)\"", RegexOptions.Compiled);
    private static readonly Regex Hole = new(@"\{[^{}]*\}", RegexOptions.Compiled);
    private static readonly Regex Escape = new(@"\\.", RegexOptions.Compiled);
    private static readonly Regex Word = new("[A-Za-z]{2,}", RegexOptions.Compiled);
    private static readonly Regex ArgumentThrow = new(@"\bArgument\w*Exception\b", RegexOptions.Compiled);

    public static bool LooksLikeProse(string body)
    {
        var text = Escape.Replace(Hole.Replace(body, " "), " ");
        return text.Contains(' ') && Word.Matches(text).Count >= 2;
    }

    public static int Count(string source)
    {
        var count = 0;
        foreach (var raw in RawString.Replace(source, "\"\"").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("//") || line.StartsWith("*") || line.StartsWith("/*") || line.StartsWith("[")) continue;
            if (line.Contains("// not-prose") || ArgumentThrow.IsMatch(line)) continue;
            foreach (Match m in Literal.Matches(line))
                if (LooksLikeProse(m.Groups[1].Value)) count++;
        }
        return count;
    }
}
```

`tests/ModManager.Tests/Text/CoreProseFenceTests.cs`:

```csharp
namespace ModManager.Tests.Text;

/// <summary>
/// The L2 fence (docs/superpowers/specs/2026-12-13-l2-core-text-design.md): Core never puts an English literal in a
/// sentence a person reads; it asks CoreText. The count of prose-shaped literals per Core file must EQUAL the
/// baseline: a new sentence fails the day it is written, and each surface PR lowers its files' counts in the same
/// commit. Exit: zero outside the exempt list. On a mismatch the actual counts are written next to the temp folder's
/// core-prose-baseline.actual.txt; copy the lines you meant to change, never the whole file blind.
/// </summary>
public class CoreProseFenceTests
{
    /// <summary>English on purpose, with the reason. Spec, "What stays English".</summary>
    private static readonly Dictionary<string, string> Exempt = new(StringComparer.Ordinal)
    {
        ["src/ModManager.Core/GameDefinitionPrompt.cs"] = "an LLM prompt, tuned in English",
        ["src/ModManager.Core/ThemePrompt.cs"] = "an LLM prompt, tuned in English",
        ["src/ModManager.Core/Agent/AgentWriteRules.cs"] = "agent-only text, ruling D",
        ["src/ModManager.Core/AgentTool/DataRootProbe.cs"] = "agent-only text, ruling D",
        ["src/ModManager.Core/AgentTool/AgentToolInstall.cs"] = "agent-only text and a .cmd shim, ruling D",
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string BaselinePath()
        => Path.Combine(RepoRoot(), "tests", "ModManager.Tests", "Text", "core-prose-baseline.txt");

    private static SortedDictionary<string, int> Actual(out int scanned)
    {
        var root = RepoRoot();
        var sep = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(Path.Combine(root, "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .ToList();
        scanned = files.Count;
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            var rel = Path.GetRelativePath(root, f).Replace('\\', '/');
            if (Exempt.ContainsKey(rel)) continue;
            var n = CoreProseScanner.Count(File.ReadAllText(f));
            if (n > 0) counts[rel] = n;
        }
        return counts;
    }

    [Theory]
    [InlineData("Modding this game for online play can get your account banned.", true)]
    [InlineData("{first.Plugin} needs {first.Master}, which isn't turned on.", true)]
    [InlineData("BAN RISK", true)]
    [InlineData("Turn on {first.Master}", true)]
    [InlineData("MMM d", false)]
    [InlineData("patch-day", false)]
    [InlineData("StateStrip_BanRiskDetail", false)]
    [InlineData("{0} {1}", false)]
    [InlineData("games-manifest.json", false)]
    public void The_scanner_knows_prose_by_shape(string body, bool prose)
        => Assert.Equal(prose, CoreProseScanner.LooksLikeProse(body));

    [Fact]
    public void The_scanner_skips_what_is_not_shown_to_a_person()
    {
        const string source = """
            // "A comment that reads like a sentence."
            [Description("An attribute that reads like a sentence")]
            throw new ArgumentException("A guard clause for programmers only.");
            var x = "Kept English on purpose, see why."; // not-prose
            var y = "This one counts as a sentence.";
            var z = $"And {y} so does this one.";
            """;
        Assert.Equal(2, CoreProseScanner.Count(source));
    }

    [Fact]
    public void Core_holds_exactly_the_baseline_of_English_sentences()
    {
        var actual = Actual(out var scanned);
        Assert.True(scanned >= 100, $"Scanned only {scanned} Core files; the walk is broken.");
        Assert.True(actual.Count > 0 || File.Exists(BaselinePath()), "Found no prose and no baseline; the scanner is broken.");

        var text = string.Join("\n", actual.Select(kv => $"{kv.Key}\t{kv.Value}")) + "\n";
        if (Environment.GetEnvironmentVariable("MMB_UPDATE_BASELINE") == "1")
        {
            File.WriteAllText(BaselinePath(), text);
            return;
        }

        var baseline = File.ReadAllLines(BaselinePath())
            .Where(l => l.Length > 0)
            .Select(l => l.Split('\t'))
            .ToDictionary(p => p[0], p => int.Parse(p[1]), StringComparer.Ordinal);

        var diffs = actual.Keys.Union(baseline.Keys)
            .Select(k => (k, now: actual.GetValueOrDefault(k), was: baseline.GetValueOrDefault(k)))
            .Where(d => d.now != d.was)
            .Select(d => $"{d.k}: baseline {d.was}, now {d.now}")
            .ToList();

        if (diffs.Count > 0)
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "core-prose-baseline.actual.txt"), text);

        Assert.True(diffs.Count == 0,
            "English sentences in Core changed. A new one belongs in CoreStrings.resx via CoreText; a converted one "
            + "lowers its line in tests/ModManager.Tests/Text/core-prose-baseline.txt. " + string.Join("; ", diffs));
    }

    [Fact]
    public void Every_exempt_file_exists()
    {
        foreach (var path in Exempt.Keys)
            Assert.True(File.Exists(Path.Combine(RepoRoot(), path)), $"Exempt file is gone, drop it from the list: {path}");
    }
}
```

- [ ] **Step 2: Run the scanner tests**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreProseFenceTests"`
Expected: the theory rows and `The_scanner_skips_what_is_not_shown_to_a_person` PASS;
`Core_holds_exactly_the_baseline_of_English_sentences` FAILS with `Could not find file ... core-prose-baseline.txt`.

If a theory row fails, fix `LooksLikeProse`, not the row: the rows are the definition.

- [ ] **Step 3: Generate the baseline from today's Core**

Run (PowerShell): `$env:MMB_UPDATE_BASELINE='1'; dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~Core_holds_exactly"; Remove-Item Env:MMB_UPDATE_BASELINE`
Expected: PASS, and the baseline file exists.

- [ ] **Step 4: Read the baseline**

Check that `src/ModManager.Core/GameStateStrip.cs`, `KnownGood.cs`, `BrokenModLogs.cs`, `PatchDay.cs`,
`ErrorRemedy.cs` and `RestorePoints/OffBoardingSheet.cs` are listed with nonzero counts, and that
`src/ModManager.Core/Text/CoreText.cs` is NOT (its one throw carries `// not-prose`). Record the total in the ledger:
the sum is the size of L2.

- [ ] **Step 5: Run the fence as a check**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreProseFenceTests"`
Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add tests/ModManager.Tests/Text/CoreProseScanner.cs tests/ModManager.Tests/Text/CoreProseFenceTests.cs tests/ModManager.Tests/Text/core-prose-baseline.txt
git commit -m "test(core-text): fence Core's English sentences by shape, at today's baseline"
```

---

### Task 6: The state strip and Patch Day read from the table

**Files:**
- Modify: `src/ModManager.Core/GameStateStrip.cs` (`For`, `PatchDayChip`, `LoadOrderPrefixChip`)
- Modify: `src/ModManager.Core/PatchDay.cs` (`LibraryLine`)
- Modify: `src/ModManager.Core/Text/CoreStrings.resx`
- Modify: `tests/ModManager.Tests/Text/core-prose-baseline.txt`
- Create: `tests/ModManager.Tests/Text/CoreTextKeyTests.cs`
- Create: `tests/ModManager.Tests/Text/StateStripReadsTheTableTests.cs`

**Interfaces:**
- Consumes: `CoreText.Get/Format/Plural`, `PseudoTable`, `UiCultureScope`, the golden file (Task 1), the baseline (Task 5).
- Produces: the `StateStrip_*` and `PatchDay_*` keys; `CoreTextKeyTests` (every key Core uses exists, no orphan keys).

- [ ] **Step 1: Write the failing tests**

`tests/ModManager.Tests/Text/StateStripReadsTheTableTests.cs`:

```csharp
using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Under the pseudo table every sentence on the strip comes back wrapped: proof it reads CoreStrings, not a
/// literal. Data the caller passes in (a game name, a plugin) is not wrapped on its own, only the sentence around it.</summary>
public class StateStripReadsTheTableTests
{
    [Fact]
    public void Every_fixed_chip_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var chips = GameStateStrip.For(new GameStateConditions
        {
            BanRisk = true, LaunchOptionsNeeded = true, MissingFrameworks = "UE4SS", SetupDrift = true,
            SteamUpdated = true, CoopLauncherMissing = true, HeldBackup = "12 mods", VortexReDeployed = true,
        });

        foreach (var chip in chips)
        {
            Assert.StartsWith("[", chip.Label);
            Assert.StartsWith("[", chip.Detail);
            if (chip.ActionLabel is not null) Assert.StartsWith("[", chip.ActionLabel);
        }
    }

    [Fact]
    public void The_missing_master_sentence_and_its_count_read_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var chip = GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = [new MissingMaster("A.esp", "B.esm", "B.esm"), new MissingMaster("C.esp", "B.esm", null)],
        }).Single();

        Assert.Equal("[A.esp needs B.esm, which isn't turned on. The game will switch A.esp off when it starts.] "
            + "[1 more plugin has the same problem.]", chip.Detail);
        Assert.Equal("[Turn on B.esm]", chip.ActionLabel);
    }

    [Fact]
    public void Patch_Day_reads_the_table()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var v = new PatchDayVerdict(PatchDayState.Patched, false, null, null, null, null, false);
        var chip = GameStateStrip.PatchDayChip(v, "Elden Ring", TimeZoneInfo.Utc);

        Assert.Equal("[PATCH DAY]", chip.Label);
        Assert.Equal("[Elden Ring updated.] [Your mod loader is from before that update and probably won't load yet.] "
            + "[If you launch from Steam, your mods load as they are.]", chip.Detail);
        Assert.Equal("[Play vanilla for now]", chip.ActionLabel);
        Assert.Equal("[Play modded anyway]", chip.SecondaryActionLabel);
        Assert.Equal("[Tell me when it's fixed]", chip.TertiaryActionLabel);
        Assert.Equal("[Updated since your last modded launch]",
            PatchDay.LibraryLine(new PatchDayRecord { BuildId = "2" }, LaunchMode.Modded));
    }
}
```

`tests/ModManager.Tests/Text/CoreTextKeyTests.cs`:

```csharp
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>Every key Core asks for exists in CoreStrings.resx, every plural family has its English forms, and the
/// table holds no key nobody asks for. A typo is a red test, not a key on someone's screen.</summary>
public class CoreTextKeyTests
{
    private static readonly Regex Call = new(@"CoreText\.(Get|Format|Plural)\(\s*""(\w+)""", RegexOptions.Compiled);
    private static readonly Regex Thrown = new(@"new\s+Core(?:User|Text)Exception\(\s*""(\w+)""", RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static HashSet<string> TableKeys()
        => XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.Core", "Text", "CoreStrings.resx"))
            .Root!.Elements("data").Select(d => (string)d.Attribute("name")!).ToHashSet(StringComparer.Ordinal);

    private static (HashSet<string> Plain, HashSet<string> Plural) UsedKeys()
    {
        var sep = Path.DirectorySeparatorChar;
        var plain = new HashSet<string>(StringComparer.Ordinal);
        var plural = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(Path.Combine(RepoRoot(), "src", "ModManager.Core"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}")))
        {
            var src = File.ReadAllText(f);
            foreach (Match m in Call.Matches(src))
                (m.Groups[1].Value == "Plural" ? plural : plain).Add(m.Groups[2].Value);
            foreach (Match m in Thrown.Matches(src)) plain.Add(m.Groups[1].Value);
        }
        return (plain, plural);
    }

    [Fact]
    public void Every_key_Core_uses_is_in_the_table()
    {
        var table = TableKeys();
        var (plain, plural) = UsedKeys();
        Assert.True(plain.Count + plural.Count >= 30, "Found too few CoreText calls; the scan is broken.");

        var missing = plain.Where(k => !table.Contains(k))
            .Concat(plural.SelectMany(k => new[] { k + "_one", k + "_other" }).Where(k => !table.Contains(k)))
            .ToList();
        Assert.True(missing.Count == 0, "Keys used in Core but missing from CoreStrings.resx: " + string.Join(", ", missing));
    }

    [Fact]
    public void The_table_holds_no_key_nobody_uses()
    {
        var (plain, plural) = UsedKeys();
        var used = plain.Concat(plural.SelectMany(k => new[] { k + "_one", k + "_other" })).ToHashSet(StringComparer.Ordinal);
        var orphans = TableKeys().Where(k => !k.StartsWith("CoreText_") && !used.Contains(k)).ToList();
        Assert.True(orphans.Count == 0, "Keys in CoreStrings.resx nothing asks for: " + string.Join(", ", orphans));
    }

    [Fact]
    public void No_value_starts_or_ends_with_a_space()
    {
        var doc = XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.Core", "Text", "CoreStrings.resx"));
        var padded = doc.Root!.Elements("data")
            .Where(d => d.Element("value")!.Value is { } v && v != v.Trim())
            .Select(d => (string)d.Attribute("name")!)
            .ToList();
        Assert.True(padded.Count == 0, "Values with leading or trailing spaces: " + string.Join(", ", padded));
    }
}
```

- [ ] **Step 2: Run them to watch them fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~StateStripReadsTheTableTests|FullyQualifiedName~CoreTextKeyTests"`
Expected: `StateStripReadsTheTableTests` FAIL (labels come back unwrapped, e.g. `Assert.StartsWith() Failure ... BAN RISK`);
`Every_key_Core_uses_is_in_the_table` FAILS on the `>= 30` floor (no calls yet).

- [ ] **Step 3: Add the keys**

Append to `CoreStrings.resx`, before `</root>`:

```xml
  <!-- State strip (GameStateStrip.For). Labels are the chip faces; keep them short. -->
  <data name="StateStrip_BanRiskLabel" xml:space="preserve"><value>BAN RISK</value></data>
  <data name="StateStrip_BanRiskDetail" xml:space="preserve"><value>Modding this game for online play can get your account banned.</value></data>
  <data name="StateStrip_MissingLabel" xml:space="preserve"><value>MISSING</value></data>
  <data name="StateStrip_MissingMasterLabel" xml:space="preserve"><value>MISSING MASTER</value></data>
  <data name="StateStrip_MissingMasterTurnedOff" xml:space="preserve"><value>{0} needs {1}, which isn't turned on, so the game switched {0} off.</value></data>
  <data name="StateStrip_MissingMasterWillTurnOff" xml:space="preserve"><value>{0} needs {1}, which isn't turned on. The game will switch {0} off when it starts.</value></data>
  <data name="StateStrip_MissingMasterMore_one" xml:space="preserve"><value>{0} more plugin has the same problem.</value></data>
  <data name="StateStrip_MissingMasterMore_other" xml:space="preserve"><value>{0} more plugins have the same problem.</value></data>
  <data name="StateStrip_MissingMasterAction" xml:space="preserve"><value>Turn on {0}</value></data>
  <data name="StateStrip_LaunchOptionLabel" xml:space="preserve"><value>LAUNCH OPTION</value></data>
  <data name="StateStrip_LaunchOptionDetail" xml:space="preserve"><value>This game needs a launch option set before any mod will load.</value></data>
  <data name="StateStrip_LaunchOptionAction" xml:space="preserve"><value>Show me</value></data>
  <data name="StateStrip_FrameworkLabel" xml:space="preserve"><value>FRAMEWORK</value></data>
  <data name="StateStrip_FrameworkDetail" xml:space="preserve"><value>{0} — mods that need it will not load.</value></data>
  <data name="StateStrip_FrameworkAction" xml:space="preserve"><value>Get it</value></data>
  <data name="StateStrip_SetupLabel" xml:space="preserve"><value>SETUP</value></data>
  <data name="StateStrip_SetupDetail" xml:space="preserve"><value>No mods found, and the folder this game is set to look in doesn't exist.</value></data>
  <data name="StateStrip_SetupAction" xml:space="preserve"><value>Check setup</value></data>
  <data name="StateStrip_UpdatedLabel" xml:space="preserve"><value>UPDATED</value></data>
  <data name="StateStrip_UpdatedDetail" xml:space="preserve"><value>Steam updated this game since you last modded it — your installed mods may need rechecking.</value></data>
  <data name="StateStrip_UpdatedAction" xml:space="preserve"><value>Mark as rechecked</value></data>
  <data name="StateStrip_OldLoaderLabel" xml:space="preserve"><value>OLD LOADER</value></data>
  <data name="StateStrip_OldLoaderAction" xml:space="preserve"><value>Mark as checked</value></data>
  <data name="StateStrip_BrokeOnUpdateLabel" xml:space="preserve"><value>BROKE ON UPDATE</value></data>
  <data name="StateStrip_BrokeOnUpdateAction" xml:space="preserve"><value>Set these aside</value></data>
  <data name="StateStrip_LastGoodLabel" xml:space="preserve"><value>LAST GOOD</value></data>
  <data name="StateStrip_EditedLabel" xml:space="preserve"><value>EDITED</value></data>
  <data name="StateStrip_CoopLabel" xml:space="preserve"><value>CO-OP</value></data>
  <data name="StateStrip_CoopDetail" xml:space="preserve"><value>Seamless Co-op is installed but its launcher is missing — co-op needs the full mod.</value></data>
  <data name="StateStrip_CoopAction" xml:space="preserve"><value>What to do</value></data>
  <data name="StateStrip_MpRiskLabel" xml:space="preserve"><value>MP RISK</value></data>
  <data name="StateStrip_LoadOrderLabel" xml:space="preserve"><value>LOAD ORDER</value></data>
  <data name="StateStrip_LoadOrderAction" xml:space="preserve"><value>Undo</value></data>
  <data name="StateStrip_BackupLabel" xml:space="preserve"><value>BACKUP</value></data>
  <data name="StateStrip_BackupDetail" xml:space="preserve"><value>{0} from an earlier backup are waiting for this game — nothing is put back until you say so.</value></data>
  <data name="StateStrip_BackupAction" xml:space="preserve"><value>Put it back</value></data>
  <data name="StateStrip_VortexLabel" xml:space="preserve"><value>VORTEX</value></data>
  <data name="StateStrip_VortexRedeployedDetail" xml:space="preserve"><value>Vortex re-deployed into a folder you took over.</value></data>
  <data name="StateStrip_VortexRedeployedAction" xml:space="preserve"><value>Take over again</value></data>
  <data name="StateStrip_VortexManagedDetail" xml:space="preserve"><value>Some folders here are managed by Vortex, so 626 leaves them alone.</value></data>
  <data name="StateStrip_VortexManagedAction" xml:space="preserve"><value>Take them over</value></data>

  <!-- Patch Day (GameStateStrip.PatchDayChip, PatchDay.LibraryLine). -->
  <data name="PatchDay_Label" xml:space="preserve"><value>PATCH DAY</value></data>
  <data name="PatchDay_ThisGame" xml:space="preserve"><value>This game</value></data>
  <data name="PatchDay_YourLoader" xml:space="preserve"><value>Your loader</value></data>
  <data name="PatchDay_BringBack" xml:space="preserve"><value>Bring my mods back</value></data>
  <data name="PatchDay_PlayVanilla" xml:space="preserve"><value>Play vanilla for now</value></data>
  <data name="PatchDay_PlayModded" xml:space="preserve"><value>Play modded anyway</value></data>
  <data name="PatchDay_GetUpdate" xml:space="preserve"><value>Get the update</value></data>
  <data name="PatchDay_Snooze" xml:space="preserve"><value>Tell me when it's fixed</value></data>
  <data name="PatchDay_VanillaDetail" xml:space="preserve"><value>Your mods are set aside since the patch. Bring them back any time.</value></data>
  <data name="PatchDay_UpdateAvailableDetail" xml:space="preserve"><value>{0} has an update since the patch.</value></data>
  <data name="PatchDay_LoaderUpdatedDetail" xml:space="preserve"><value>Your loader is newer than the game now. Bring your mods back?</value></data>
  <data name="PatchDay_ModdedDetail" xml:space="preserve"><value>You chose to play modded after the {0} update. Your loader may not load.</value></data>
  <data name="PatchDay_Updated" xml:space="preserve"><value>{0} updated.</value></data>
  <data name="PatchDay_UpdatedOn" xml:space="preserve"><value>{0} updated on {1}.</value></data>
  <data name="PatchDay_LoaderBeforeUpdate" xml:space="preserve"><value>Your mod loader is from before that update and probably won't load yet.</value></data>
  <data name="PatchDay_SteamLaunchNote" xml:space="preserve"><value>If you launch from Steam, your mods load as they are.</value></data>
  <data name="PatchDay_RestorePointFailed" xml:space="preserve"><value>Couldn't save a restore point: {0}.</value></data>
  <data name="PatchDay_LibraryVanilla" xml:space="preserve"><value>Playing vanilla since the patch</value></data>
  <data name="PatchDay_LibraryUpdated" xml:space="preserve"><value>Updated since your last modded launch</value></data>
```

- [ ] **Step 4: Convert `GameStateStrip.cs`**

Add `using ModManager.Core.Text;` at the top. Then replace each literal in `For`, keeping every comment, condition and
order exactly as it is. The full set of replacements:

```csharp
        if (c.BanRisk)
            chips.Add(new GameStateChip("ban-risk", GameStateSeverity.Danger, CoreText.Get("StateStrip_BanRiskLabel"),
                CoreText.Get("StateStrip_BanRiskDetail"),
                null, Dismissible: false));
```

```csharp
        if (c.MissingGameFile is { } missing)
            chips.Add(new GameStateChip("missing-game-file", GameStateSeverity.Danger, CoreText.Get("StateStrip_MissingLabel"),
                missing.Detail, missing.ActionLabel, Dismissible: false));
```

```csharp
        if (c.MissingMasters is { Count: > 0 } missingMasters)
        {
            var first = missingMasters[0];
            var more = missingMasters.Count - 1;
            var detail = first.TurnedOffByGame
                ? CoreText.Format("StateStrip_MissingMasterTurnedOff", first.Plugin, first.Master)
                : CoreText.Format("StateStrip_MissingMasterWillTurnOff", first.Plugin, first.Master);
            if (more > 0) detail += " " + CoreText.Plural("StateStrip_MissingMasterMore", more);
            chips.Add(new GameStateChip("missing-master", GameStateSeverity.Warning, CoreText.Get("StateStrip_MissingMasterLabel"), detail,
                first.OffRow is null ? null : CoreText.Format("StateStrip_MissingMasterAction", first.Master), Dismissible: false));
        }
```

```csharp
        if (c.LaunchOptionsNeeded && !c.SteppedAside)
            chips.Add(new GameStateChip("launch-options", GameStateSeverity.Danger, CoreText.Get("StateStrip_LaunchOptionLabel"),
                CoreText.Get("StateStrip_LaunchOptionDetail"),
                CoreText.Get("StateStrip_LaunchOptionAction"), Dismissible: false));
```

```csharp
        if (!string.IsNullOrWhiteSpace(c.MissingFrameworks))
            chips.Add(new GameStateChip("framework-missing", GameStateSeverity.Danger, CoreText.Get("StateStrip_FrameworkLabel"),
                CoreText.Format("StateStrip_FrameworkDetail", c.MissingFrameworks!.Trim()),
                CoreText.Get("StateStrip_FrameworkAction"), Dismissible: false));
```

```csharp
        if (c.SetupDrift)
            chips.Add(new GameStateChip("setup-drift", GameStateSeverity.Warning, CoreText.Get("StateStrip_SetupLabel"),
                CoreText.Get("StateStrip_SetupDetail"),
                CoreText.Get("StateStrip_SetupAction"), Dismissible: true));
```

```csharp
        if (c.SteamUpdated && patchDay is null)
            chips.Add(new GameStateChip("steam-updated", GameStateSeverity.Warning, CoreText.Get("StateStrip_UpdatedLabel"),
                string.IsNullOrWhiteSpace(c.SteamMessage)
                    ? CoreText.Get("StateStrip_UpdatedDetail")
                    : c.SteamMessage!.Trim(),
                // An ACTION, not a dismissal: it re-records the baseline. Keeping the distinction is
                // why the strip can state one dismiss rule and still keep this button.
                CoreText.Get("StateStrip_UpdatedAction"), Dismissible: false));
```

```csharp
        if (!string.IsNullOrWhiteSpace(c.StaleLoader) && patchDay is null)
            chips.Add(new GameStateChip("stale-loader", GameStateSeverity.Warning, CoreText.Get("StateStrip_OldLoaderLabel"),
                c.StaleLoader!.Trim(),
                // An ACTION like UPDATED's: it records the executable it was checked against, so the next
                // patch brings it back. A session dismissal would bring it back every launch instead.
                CoreText.Get("StateStrip_OldLoaderAction"), Dismissible: false));
```

```csharp
        if (!string.IsNullOrWhiteSpace(c.BrokenOnUpdate))
            chips.Add(new GameStateChip("broke-on-update", GameStateSeverity.Warning, CoreText.Get("StateStrip_BrokeOnUpdateLabel"),
                c.BrokenOnUpdate!.Trim(), CoreText.Get("StateStrip_BrokeOnUpdateAction"), Dismissible: true));
```

```csharp
        if (c.LastGood is { } lastGood && !c.SteppedAside)
            chips.Add(new GameStateChip("last-good", GameStateSeverity.Warning, CoreText.Get("StateStrip_LastGoodLabel"),
                lastGood.Detail, lastGood.ActionLabel, Dismissible: true));
```

```csharp
        if (c.EditedGameFile is { } edited && !c.SteppedAside)
            chips.Add(new GameStateChip("edited-game-file", GameStateSeverity.Info, CoreText.Get("StateStrip_EditedLabel"),
                edited.Detail, edited.ActionLabel, Dismissible: true));
```

```csharp
        if (c.CoopLauncherMissing)
            chips.Add(new GameStateChip("coop-launcher", GameStateSeverity.Warning, CoreText.Get("StateStrip_CoopLabel"),
                CoreText.Get("StateStrip_CoopDetail"),
                CoreText.Get("StateStrip_CoopAction"), Dismissible: false));
```

```csharp
        if (!string.IsNullOrWhiteSpace(c.MpWarning))
            chips.Add(new GameStateChip("mp-desync", GameStateSeverity.Warning, CoreText.Get("StateStrip_MpRiskLabel"),
                c.MpWarning!.Trim(), null, Dismissible: false));
```

```csharp
        if (!string.IsNullOrWhiteSpace(c.HeldBackup))
            chips.Add(new GameStateChip("backup-waiting", GameStateSeverity.Info, CoreText.Get("StateStrip_BackupLabel"),
                CoreText.Format("StateStrip_BackupDetail", c.HeldBackup!.Trim()),
                CoreText.Get("StateStrip_BackupAction"), Dismissible: true));
```

```csharp
        if (c.VortexReDeployed)
            chips.Add(new GameStateChip("vortex-redeployed", GameStateSeverity.Warning, CoreText.Get("StateStrip_VortexLabel"),
                CoreText.Get("StateStrip_VortexRedeployedDetail"),
                CoreText.Get("StateStrip_VortexRedeployedAction"), Dismissible: false));

        // 10. True, worth knowing, costs nothing.
        else if (c.VortexManaged)
            chips.Add(new GameStateChip("vortex-managed", GameStateSeverity.Info, CoreText.Get("StateStrip_VortexLabel"),
                CoreText.Get("StateStrip_VortexManagedDetail"),
                CoreText.Get("StateStrip_VortexManagedAction"), Dismissible: true));
```

`LoadOrderPrefixChip`:

```csharp
    private static GameStateChip LoadOrderPrefixChip(string sentence, GameStateSeverity severity, bool dismissible)
        => new("load-order-prefix", severity, CoreText.Get("StateStrip_LoadOrderLabel"), sentence.Trim(),
            CoreText.Get("StateStrip_LoadOrderAction"), dismissible);
```

`PatchDayChip`, the body from `var game = ...` down to the `return`:

```csharp
        var game = string.IsNullOrWhiteSpace(gameName) ? CoreText.Get("PatchDay_ThisGame") : gameName.Trim();
        string detail;
        (string Label, PatchDayAction Key) primary;
        (string Label, PatchDayAction Key)? secondary = null, tertiary = null;

        var bringBackLabel = CoreText.Get("PatchDay_BringBack");
        var vanillaLabel = CoreText.Get("PatchDay_PlayVanilla");

        switch (v.State)
        {
            case PatchDayState.PlayingVanilla:
                detail = CoreText.Get("PatchDay_VanillaDetail");
                primary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            case PatchDayState.UpdateAvailable:
                detail = CoreText.Format("PatchDay_UpdateAvailableDetail", v.Loader?.Name ?? CoreText.Get("PatchDay_YourLoader"));
                primary = (CoreText.Get("PatchDay_GetUpdate"), PatchDayAction.GetUpdate);
                secondary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            case PatchDayState.LoaderUpdated:
                detail = CoreText.Get("PatchDay_LoaderUpdatedDetail");
                primary = (bringBackLabel, PatchDayAction.BringBack);
                break;
            default: // Patched
                if (v.Choice == PatchDayChoice.Modded)
                {
                    detail = CoreText.Format("PatchDay_ModdedDetail", game);
                    primary = (vanillaLabel, PatchDayAction.PlayVanilla);
                    break;
                }
                // Invariant "MMM d" until L3 sets CurrentCulture from the UI language (ruling C).
                var when = (v.GameExeUtc ?? v.Record?.DetectedUtc) is { } stamp
                    ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(stamp, DateTimeKind.Utc), zone ?? TimeZoneInfo.Local)
                        .ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)
                    : null;
                detail = (when is null ? CoreText.Format("PatchDay_Updated", game) : CoreText.Format("PatchDay_UpdatedOn", game, when))
                    + " " + CoreText.Get("PatchDay_LoaderBeforeUpdate");
                // 626 can't intercept a launch from Steam; say so once, before a choice is made.
                if (v.Choice == PatchDayChoice.None)
                    detail += " " + CoreText.Get("PatchDay_SteamLaunchNote");
                primary = (vanillaLabel, PatchDayAction.PlayVanilla);
                secondary = (CoreText.Get("PatchDay_PlayModded"), PatchDayAction.PlayModded);
                tertiary = (CoreText.Get("PatchDay_Snooze"), PatchDayAction.Snooze);
                break;
        }

        if (!string.IsNullOrWhiteSpace(v.Record?.RestorePointError))
            detail += " " + CoreText.Format("PatchDay_RestorePointFailed", v.Record!.RestorePointError!.Trim().TrimEnd('.'));

        return new GameStateChip("patch-day", GameStateSeverity.Warning, CoreText.Get("PatchDay_Label"), detail,
            primary.Label, Dismissible: false,
            secondary?.Label, tertiary?.Label, primary.Key, secondary?.Key, tertiary?.Key);
```

- [ ] **Step 5: Convert `PatchDay.LibraryLine`**

In `src/ModManager.Core/PatchDay.cs` add `using ModManager.Core.Text;` and replace the method body:

```csharp
    public static string? LibraryLine(PatchDayRecord? record, LaunchMode mode) => record switch
    {
        null => null,
        { Choice: PatchDayChoice.Vanilla } => mode == LaunchMode.Vanilla ? CoreText.Get("PatchDay_LibraryVanilla") : null,
        _ => CoreText.Get("PatchDay_LibraryUpdated"),
    };
```

- [ ] **Step 6: Run the new tests and the golden file**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~StateStripReadsTheTableTests|FullyQualifiedName~StateStripEnglishSnapshotTests|FullyQualifiedName~GameStateStrip|FullyQualifiedName~PatchDay"`
Expected: PASS. The golden file passing is the byte-identical proof. If it fails, the diff names the case; fix the
conversion (a missing space, a dropped `.Trim()`), never the golden file.

- [ ] **Step 7: Lower the baseline**

Run (PowerShell): `$env:MMB_UPDATE_BASELINE='1'; dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~Core_holds_exactly"; Remove-Item Env:MMB_UPDATE_BASELINE`
Then `git diff tests/ModManager.Tests/Text/core-prose-baseline.txt`.
Expected: only the `GameStateStrip.cs` and `PatchDay.cs` lines change, both lower (`GameStateStrip.cs` should reach 0
and drop out). Any other line moving means the scanner or an unrelated file changed: stop and find out why.

- [ ] **Step 8: Run the whole suite**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: PASS, `CoreTextKeyTests` included (the strip and Patch Day use about 60 keys, over the floor of 30).

- [ ] **Step 9: Commit**

```bash
git add src/ModManager.Core/GameStateStrip.cs src/ModManager.Core/PatchDay.cs src/ModManager.Core/Text/CoreStrings.resx tests/ModManager.Tests/Text/CoreTextKeyTests.cs tests/ModManager.Tests/Text/StateStripReadsTheTableTests.cs tests/ModManager.Tests/Text/core-prose-baseline.txt
git commit -m "feat(core-text): the state strip and Patch Day read their sentences from the table"
```

---

### Task 7: KnownGood and BrokenModLogs, the two the agent shares

**Files:**
- Modify: `src/ModManager.Core/KnownGood.cs` (`KnownGoodDiff.Describe`, `KnownGood.Offer`, `KnownGood.List`)
- Modify: `src/ModManager.Core/BrokenModLogs.cs` (`Summary`)
- Modify: `src/ModManager.Core/Text/CoreStrings.resx`
- Modify: `tests/ModManager.Tests/Text/core-prose-baseline.txt`
- Create: `tests/ModManager.Tests/Text/SharedSurfacesStayEnglishForTheAgentTests.cs`

**Interfaces:**
- Consumes: everything from Tasks 2-6; `McpCulture.Pin` (Task 4).
- Produces: `KnownGood_*` and `BrokenMods_*` keys.

- [ ] **Step 1: Write the failing test**

```csharp
using System.Globalization;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>KnownGood and BrokenModLogs feed both the App's strip and the agent tool's get_what_changed. In the App's
/// process they follow the UI language; once the agent tool pins its culture they are plain English, from the same
/// table, even with the pseudo table in place.</summary>
public class SharedSurfacesStayEnglishForTheAgentTests
{
    private static readonly DateTime Noon = new(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);

    private static string Broken() => BrokenModLogs.Summary([new BrokenMod("Alpha", "a.log", Noon, "x")], Noon)!;
    private static string Changed() => new KnownGoodDiff(Noon, true, ["A"], [], []).Describe()!;

    [Fact]
    public void In_the_App_they_follow_the_UI_language()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        Assert.StartsWith("[", Broken());
        Assert.StartsWith("[", Changed());
    }

    [Fact]
    public void In_the_agent_tool_they_are_English()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        ModManager.Mcp.McpCulture.Pin();
        try
        {
            Assert.Equal("1 mod failed to start after the game's Nov 8 update: Alpha. They usually need a new release from their authors.", Broken());
            Assert.Equal("Since mods last loaded cleanly on Nov 8: the game updated; you turned on A.", Changed());
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture; // the test assembly's own pin
        }
    }
}
```

- [ ] **Step 2: Run it to watch it fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~SharedSurfacesStayEnglishForTheAgentTests"`
Expected: `In_the_App_they_follow_the_UI_language` FAILS (the sentences come back unwrapped);
`In_the_agent_tool_they_are_English` PASSES already (it is the guard that the conversion keeps it passing).

- [ ] **Step 3: Add the keys**

Append to `CoreStrings.resx`, before `</root>`:

```xml
  <!-- What broke (KnownGood) and broke on update (BrokenModLogs). Shared with the agent tool's get_what_changed. -->
  <data name="KnownGood_GameUpdated" xml:space="preserve"><value>the game updated</value></data>
  <data name="KnownGood_TurnedOn" xml:space="preserve"><value>you turned on {0}</value></data>
  <data name="KnownGood_TurnedOff" xml:space="preserve"><value>turned off {0}</value></data>
  <data name="KnownGood_Removed" xml:space="preserve"><value>removed {0}</value></data>
  <data name="KnownGood_PartSeparator" xml:space="preserve"><value>;</value></data>
  <data name="KnownGood_Since" xml:space="preserve"><value>Since mods last loaded cleanly on {0}: {1}.</value></data>
  <data name="KnownGood_LoaderDidNotRun" xml:space="preserve"><value>A mod loader didn't run on your last launch.</value></data>
  <data name="KnownGood_RemovedCantReturn_one" xml:space="preserve"><value>{1} was removed, so going back can't bring it back.</value></data>
  <data name="KnownGood_RemovedCantReturn_other" xml:space="preserve"><value>{1} were removed, so going back can't bring them back.</value></data>
  <data name="KnownGood_GameUpdatedSince" xml:space="preserve"><value>The game updated since, so going back may not be enough on its own.</value></data>
  <data name="KnownGood_GoBackAction" xml:space="preserve"><value>Go back to the {0} setup</value></data>
  <data name="KnownGood_ListSeparator" xml:space="preserve"><value>,</value></data>
  <data name="KnownGood_ListAnd" xml:space="preserve"><value>{0} and {1}</value></data>
  <data name="KnownGood_ListAndMore_one" xml:space="preserve"><value>{1} and {0} more</value></data>
  <data name="KnownGood_ListAndMore_other" xml:space="preserve"><value>{1} and {0} more</value></data>
  <data name="BrokenMods_Summary_one" xml:space="preserve"><value>{0} mod failed to start after the game's update: {1}. They usually need a new release from their authors.</value></data>
  <data name="BrokenMods_Summary_other" xml:space="preserve"><value>{0} mods failed to start after the game's update: {1}. They usually need a new release from their authors.</value></data>
  <data name="BrokenMods_SummaryOn_one" xml:space="preserve"><value>{0} mod failed to start after the game's {2} update: {1}. They usually need a new release from their authors.</value></data>
  <data name="BrokenMods_SummaryOn_other" xml:space="preserve"><value>{0} mods failed to start after the game's {2} update: {1}. They usually need a new release from their authors.</value></data>
```

The two separators are stored without their trailing space (`;` and `,`) and joined with `sep + " "` in code, so the
no-padding rule holds and a translator can still change the mark (Chinese uses `；` and `、`).

- [ ] **Step 4: Convert `KnownGood.cs`**

Add `using ModManager.Core.Text;`. `KnownGoodDiff.Describe`:

```csharp
    public string? Describe()
    {
        var parts = new List<string>();
        if (GameUpdated) parts.Add(CoreText.Get("KnownGood_GameUpdated"));
        if (TurnedOn.Count > 0) parts.Add(CoreText.Format("KnownGood_TurnedOn", KnownGood.List(TurnedOn)));
        if (TurnedOff.Count > 0) parts.Add(CoreText.Format("KnownGood_TurnedOff", KnownGood.List(TurnedOff)));
        if (Removed.Count > 0) parts.Add(CoreText.Format("KnownGood_Removed", KnownGood.List(Removed)));
        if (parts.Count == 0) return null;
        // Invariant "MMM d" until L3 sets CurrentCulture from the UI language (ruling C).
        var when = StampedUtc.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        return CoreText.Format("KnownGood_Since", when, string.Join(CoreText.Get("KnownGood_PartSeparator") + " ", parts));
    }
```

`KnownGood.Offer`, from `var detail = ...` to the `return`:

```csharp
        var sentences = new List<string> { CoreText.Get("KnownGood_LoaderDidNotRun") };
        if (diff.Describe() is { } changed) sentences.Add(changed);
        if (diff.Removed.Count > 0)
            sentences.Add(CoreText.Plural("KnownGood_RemovedCantReturn", diff.Removed.Count,
                diff.Removed.Count == 1 ? diff.Removed[0] : List(diff.Removed)));
        if (diff.GameUpdated)
            sentences.Add(CoreText.Get("KnownGood_GameUpdatedSince"));
        var when = then.StampedUtc.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        return new KnownGoodOffer(string.Join(" ", sentences), CoreText.Format("KnownGood_GoBackAction", when));
```

The old code built `"... launch. " + (describe ?? "")` and trimmed; joining whole sentences with `" "` gives the same
bytes in every case (no describe: one sentence, no trailing space). The golden file's `kg-offer-*` rows prove it.

`KnownGood.List`:

```csharp
    internal static string List(IReadOnlyList<string> names)
    {
        var sep = CoreText.Get("KnownGood_ListSeparator") + " ";
        if (names.Count <= ListMax)
            return names.Count == 1 ? names[0] : CoreText.Format("KnownGood_ListAnd", string.Join(sep, names.Take(names.Count - 1)), names[^1]);
        return CoreText.Plural("KnownGood_ListAndMore", names.Count - ListMax, string.Join(sep, names.Take(ListMax)));
    }
```

- [ ] **Step 5: Convert `BrokenModLogs.Summary`**

Add `using ModManager.Core.Text;` and replace the body:

```csharp
    public static string? Summary(IReadOnlyList<BrokenMod> broken, DateTime? exeUtc)
    {
        if (broken.Count == 0) return null;
        var names = string.Join(", ", broken.Select(b => b.RowName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
        // Invariant "MMM d" until L3 sets CurrentCulture from the UI language (ruling C).
        return exeUtc is { } e
            ? CoreText.Plural("BrokenMods_SummaryOn", broken.Count, names, e.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture))
            : CoreText.Plural("BrokenMods_Summary", broken.Count, names);
    }
```

The mod-name join keeps its literal `", "`: it joins data, and the fence does not count it (one word of punctuation).

- [ ] **Step 6: Run the surface's tests, the golden file and the shared-surface test**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~KnownGood|FullyQualifiedName~BrokenModLogs|FullyQualifiedName~StateStripEnglishSnapshotTests|FullyQualifiedName~SharedSurfacesStayEnglishForTheAgentTests"`
Expected: PASS, every existing `KnownGood*` and `BrokenModLogs*` test unchanged.

- [ ] **Step 7: Lower the baseline**

Same command as Task 6 Step 7. Expected: only `KnownGood.cs` and `BrokenModLogs.cs` change, both lower.

- [ ] **Step 8: Run the whole suite**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: PASS, including `Every_key_Core_uses_is_in_the_table` (now well over 30 keys) and
`The_table_holds_no_key_nobody_uses`, and `CorePurityTests`.

- [ ] **Step 9: Commit**

```bash
git add src/ModManager.Core/KnownGood.cs src/ModManager.Core/BrokenModLogs.cs src/ModManager.Core/Text/CoreStrings.resx tests/ModManager.Tests/Text/SharedSurfacesStayEnglishForTheAgentTests.cs tests/ModManager.Tests/Text/core-prose-baseline.txt
git commit -m "feat(core-text): what broke reads from the table, and stays English for the agent"
```

---

### Task 8: Say where things are

**Files:**
- Modify: `CLAUDE.md` (the *What's where* table)
- Create: `.claude/rules/core-text.md`
- Modify: `docs/roadmap.md` (the L2 entry)

**Interfaces:** none.

- [ ] **Step 1: Add the row to `CLAUDE.md`'s *What's where* table**, after the `src/ModManager.Core/Stores/` row:

```markdown
| `src/ModManager.Core/Text/` | Core's sentences (L2). `CoreText` reads `CoreStrings.resx` by key in the process's UI culture; `CoreTextException` carries the key so the error log stays English. A new user-facing sentence in Core goes here, never as a literal: `CoreProseFenceTests` counts them. |
```

- [ ] **Step 2: Write `.claude/rules/core-text.md`**

```markdown
# Rule: Core's sentences come from the table

Any sentence or label a person reads that Core produces goes through `CoreText` (`src/ModManager.Core/Text/`), by key,
from `CoreStrings.resx`. Never a literal. Spec: `docs/superpowers/specs/2026-12-13-l2-core-text-design.md`.

- Keys are `<Surface>_<Thing>`. Plurals are a family, `<Key>_one` / `<Key>_other`, count as `{0}`: `CoreText.Plural`.
- No leading or trailing spaces in a value. Join sentences with `" "` in code.
- A message a person reads from a throw: `throw new CoreUserException("Key", [args])`. Programmer-error guards
  (`ArgumentException`) stay plain English.
- Never persist a composed sentence. Store the kind and data; compose when shown.
- English on purpose (LLM prompts, agent-only text, a format string the fence mistakes for prose): mark the line
  `// not-prose`, or list the file in `CoreProseFenceTests.Exempt` with the reason.
- `CoreProseFenceTests` holds the per-file count at its baseline. Converting a surface lowers its line in
  `tests/ModManager.Tests/Text/core-prose-baseline.txt` in the same commit (`MMB_UPDATE_BASELINE=1`, then read the
  diff: only your files should move).
- The agent tool pins the invariant culture (`McpCulture.Pin`) and stays English from the same table.
```

- [ ] **Step 3: Mark progress in `docs/roadmap.md`**, appending to the end of the L2 entry's paragraph:

```markdown
    PR 1 (foundation and the state strip): `docs/superpowers/plans/2026-12-13-l2-pr1-core-text-foundation.md`.
```

- [ ] **Step 4: Run the whole suite once more**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add CLAUDE.md .claude/rules/core-text.md docs/roadmap.md
git commit -m "docs(core-text): where Core's sentences live, and the rule for new ones"
```
