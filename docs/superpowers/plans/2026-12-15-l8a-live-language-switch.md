# L8a: switch the language live, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Language picker in Settings that applies a language with no restart: 626 rebuilds the main window in the new language at the same place, on the same view, with the same filters, and says the held messages again in the new language.

**Architecture:** Core holds the pure parts: the language list and the names (`UiLanguage.NativeName`, `TableCultures`, `Listed`), the switch decision (`LanguageChange`), keyed exception messages composed when shown (`CoreTextLog.Shown`), the grouping id (`ModGrouping`), and library findings stored as keys and data (`FindingText`). The App holds `LanguageApply` (both halves of applying a language), `Loc.Reset`, `HeldText` (a message that keeps its composer), `Subscriptions` (handlers taken back on dispose), a per-window DI scope, `WindowState` (what the new window carries), and `LanguageSwitch.Run`, which builds window 2 and closes window 1. A smoke script and a `-SwitchFrom` mode of the layout harness prove it live.

**Tech Stack:** .NET 10, C#, WinUI 3, CommunityToolkit.Mvvm, xUnit, PowerShell 7 with `scripts/uia-lib.ps1`.

**Spec:** `docs/superpowers/specs/2026-12-15-l8a-live-language-switch-design.md` (approved by Este, 2026-12-15).

## Global Constraints

- Never run bare `dotnet build` or `dotnet test` at the repo root.
- The test command is `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. The settings tests are `dotnet test tests/ModManager.App.NexusValidate.Tests/ModManager.App.NexusValidate.Tests.csproj`.
- The App build is `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`.
- Delete the App's `obj/` and `bin/` after a XAML edit. Never build while `ModManager.App` runs.
- Never kill `ModManager.App`. Close it with UIA `WindowPattern.Close()`.
- No keystrokes in harnesses. Close a dialog through the probe's `close` action.
- Tests never touch the real `%APPDATA%` or `%LOCALAPPDATA%`. New settings tests use a temp path.
- Every new control gets an `AutomationId`.
- New sentences come from the tables, with their de-DE, ru-RU and zh-Hans translations in the same PR (fences 3 and 8).
- camelCase JSON on disk.
- Core stays pure (`CorePurityTests`).
- Commits are conventional, on branch `feat/l8a-live-language`, in worktree `C:/Users/estev/.cwt/626-l8a`, off `origin/master`. Trailer: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` (Sonnet workers: `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`).

## Review Focus

1. **Close-to-tray on during a switch.** Window 1 holds the tray icon and the instance key. Expected: window 1 lets go of both before window 2 is built, window 2 claims both, and window 1's `Closed` does not release the key that window 2 now holds. One tray icon before, one after. Turning close-to-tray off and on after the switch gives 0, then 1. Closing window 2 hides it to the tray. Task 11's smoke script counts the tray windows at each step. *Superseded in part (Task 11 Step 8): the instance key is never let go during a switch; WinAppSDK 2.1.3 cannot register it again in the same process, so the process holds it until it quits, and only the tray icon moves.*
2. **A second launch after a switch.** Expected: with close-to-tray on, a second start of the exe finds window 2 through the `main` key, shows it, and exits. One `ModManager.App` process remains. Task 11's smoke script starts the exe a second time and counts processes.
3. **A switch requested while busy.** The picker is disabled while `IsBusy` is true, with the busy line under it. If 626 turns busy between the pick and the hand-off, expected: no swap, the setting goes back to its previous value, and Settings reopens with the busy line. Task 1 pins `LanguageChange.Decide` returning `Busy` over a real change (`Busy_wins_over_a_real_change`), and Task 11 wires that result.
4. **A status line that read the earlier status back.** Expected: after a switch, both parts of a composed line (the earlier status, then the new part) read in the new language, since the later line composes from the earlier `HeldText`, not its text. Task 6 pins it (`A_read_back_recomposes_both_parts`).
5. **A culture with no table, chosen by hand in the setting file** (`"language": "fr-FR"`). Expected: 626 starts in the Windows language or in English, the picker shows Follow Windows selected, and nothing is written until the person picks. Task 1 pins it (`An_unlisted_setting_shows_follow_windows` and `An_unlisted_setting_resolves_past_itself`).

## Spec refinements (decided while planning)

- **Grouping values.** The spec says `ModGrouping.Category | Class | None`. The real modes are Source (the default), Class and Category, so the enum is `ModGrouping { Source, Class, Category }`.
- **`WindowState` lives in the App.** It holds `HeldText` and a WinRT `RectInt32`, so it cannot be Core. It is in memory only, so it needs no JSON test.
- **The switch is synchronous.** `LanguageSwitch.Run`, not `RunAsync`. A culture set inside an async method is undone when the method yields (the cultures ride an `AsyncLocal`). The run is posted with `DispatcherQueue.TryEnqueue` and runs to the end without an await. The new window reopens Settings itself.
- **Retire splits in two.** `ReleaseTray()` runs before window 2 is built, so window 2 can claim the tray and the key. `Retire()` runs after window 2 is built. If window 2's constructor throws, `ReclaimTray()` gives window 1 its tray back and the old language is applied again.
- **One DI scope per window.** Disposable transients resolved from the root provider stay referenced until the host is disposed. Each window resolves its view models from its own scope and disposes the scope in `Retire`.
- **The Debug language list.** The App tables compile into `resources.pri`, with no folder at run time. The Debug list reads the Core satellite folders beside the exe (those holding `ModManager.Core.resources.dll`). A test pins that the App and Core tables name the same cultures. Startup also resolves against this list, so a picked language survives a relaunch in Debug. Release is unchanged.
- **Keyed exceptions recompose.** Without it, every error status stays in the old language. `CoreTextLog.Shown` composes an `ICoreText` exception again from its key and arguments. `ErrorRemedy` and `CoreTextArg.MessageOf` use it.
- **The view model unhook test.** The view models cannot be built headless (`DispatcherQueue`, MRT). `Subscriptions` carries the behavior and is tested headless. A source scan proves each view model routes every singleton subscription through it.
- **A fixed status is dropped.** A status built from an opaque string (a refusal returned by a service) cannot be said again. After a switch it is dropped and the new window keeps its own load status, so no line shows in the old language.
- **The library check's two messages** are carried in `WindowState` as `HeldText`. The undo refusals are opaque, so they are fixed.

---

### Task 0: Worktree

- [ ] **Step 1:** `git -C C:/Users/estev/Projects/626-mod-launcher fetch origin && git -C C:/Users/estev/Projects/626-mod-launcher worktree add C:/Users/estev/.cwt/626-l8a -b feat/l8a-live-language origin/master`
- [ ] **Step 2:** `git -C C:/Users/estev/.cwt/626-l8a submodule update --init external/626-mod-plugins`
- [ ] **Step 3:** Copy the spec and this plan onto the branch from `docs/l8-spec`: `git -C C:/Users/estev/.cwt/626-l8a checkout docs/l8-spec -- docs/superpowers/specs/2026-12-15-l8a-live-language-switch-design.md docs/superpowers/plans/2026-12-15-l8a-live-language-switch.md`. Commit `docs(l8a): spec and plan`.
- [ ] **Step 4:** Baseline run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > <workspace>/baseline-suite.txt`. Expected: 0 failed. Record the passed count.

### Task 1: The language list and the switch decision

**Files:**
- Modify: `src/ModManager.Core/Text/UiLanguage.cs`
- Create: `src/ModManager.Core/Text/LanguageChange.cs`
- Create: `src/ModManager.App/Services/LanguageApply.cs`
- Modify: `src/ModManager.App/Program.cs:51-96` (`ApplyLanguage`, `SetResourceLanguage`, `WindowsLanguages` move out)
- Create: `tests/ModManager.Tests/Text/UiLanguageListTests.cs`
- Create: `tests/ModManager.Tests/Text/LanguageChangeTests.cs`

**Interfaces:**
- Produces (Core, `ModManager.Core.Text`):
  - `UiLanguage.NativeName(string tag) : string`, `UiLanguage.HasOwnName(string tag) : bool`
  - `UiLanguage.CoreSatellite` (const `"ModManager.Core.resources.dll"`)
  - `UiLanguage.TableCultures(IEnumerable<string> cultureFolders) : IReadOnlyList<string>`
  - `UiLanguage.TableCulturesIn(string baseDirectory) : IReadOnlyList<string>`
  - `UiLanguage.Listed(string? tag, IReadOnlyList<string> available) : string?`
  - `enum LanguageChangeKind { Busy, WriteOnly, Switch }`, `record LanguageChangeDecision(LanguageChangeKind Kind, string Tag)`
  - `LanguageChange.Decide(string? requested, string current, bool busy, IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> available) : LanguageChangeDecision`
  - `LanguageChange.PickerSelection(string? setting, IReadOnlyList<string> available) : string` (`""` is Follow Windows)
- Produces (App, `ModManager.App.Services`): `LanguageApply.Available()`, `LanguageApply.WindowsLanguages()`, `LanguageApply.Apply(string tag)`, `LanguageApply.SetResourceLanguage(string tag)`.

- [ ] **Step 1: Write the failing tests** in `tests/ModManager.Tests/Text/UiLanguageListTests.cs`:

```csharp
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class UiLanguageListTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Theory]
    [InlineData("en-US", "English")]
    [InlineData("de-DE", "Deutsch")]
    [InlineData("ru-RU", "Русский")]
    [InlineData("zh-Hans", "简体中文")]
    public void Each_table_culture_is_named_in_its_own_language(string tag, string name)
        => Assert.Equal(name, UiLanguage.NativeName(tag));

    [Fact]
    public void Every_culture_with_an_App_table_has_its_own_name()
    {
        foreach (var culture in Catalogs.AppCultures(RepoRoot()).Keys)
            Assert.True(UiLanguage.HasOwnName(culture), $"{culture} has no entry in UiLanguage.NativeName");
    }

    [Fact]
    public void The_table_list_puts_English_first_then_the_rest_in_order_and_skips_what_is_not_a_culture()
        => Assert.Equal(["en-US", "de-DE", "ru-RU", "zh-Hans"],
            UiLanguage.TableCultures(["zh-Hans", "de-DE", "runtimes", "ru-RU", "xx", ""]));

    [Fact]
    public void The_App_and_Core_tables_name_the_same_cultures()
    {
        var root = RepoRoot();
        Assert.Equal(Catalogs.AppCultures(root).Keys.Order(StringComparer.Ordinal),
                     Catalogs.CoreCultures(root).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_build_output_lists_every_culture_with_a_table()
    {
        // The test project references Core, so its output holds the same satellite folders the App's does.
        var expected = UiLanguage.TableCultures(Catalogs.CoreCultures(RepoRoot()).Keys);
        Assert.Equal(expected, UiLanguage.TableCulturesIn(AppContext.BaseDirectory));
    }

    [Fact]
    public void A_folder_that_cannot_be_read_gives_the_shipped_list()
        => Assert.Equal(UiLanguage.Shipped, UiLanguage.TableCulturesIn(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));

    [Theory]
    [InlineData("de", "de-DE")]
    [InlineData("de-AT", "de-DE")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-TW", null)]
    [InlineData("fr-FR", null)]
    [InlineData(null, null)]
    public void Listed_matches_a_tag_to_its_list_entry(string? tag, string? expected)
        => Assert.Equal(expected, UiLanguage.Listed(tag, ["en-US", "de-DE", "ru-RU", "zh-Hans"]));
}
```

  `tests/ModManager.Tests/Text/LanguageChangeTests.cs`:

```csharp
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class LanguageChangeTests
{
    private static readonly string[] All = ["en-US", "de-DE", "ru-RU", "zh-Hans"];
    private static readonly string[] EnglishWindows = ["en-US"];

    [Fact]
    public void A_new_language_is_a_switch()
    {
        var d = LanguageChange.Decide("de-DE", "en-US", busy: false, EnglishWindows, All);
        Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.Switch, "de-DE"), d);
    }

    [Fact]
    public void Busy_wins_over_a_real_change()
        => Assert.Equal(LanguageChangeKind.Busy, LanguageChange.Decide("de-DE", "en-US", busy: true, EnglishWindows, All).Kind);

    [Fact]
    public void Follow_Windows_on_an_English_Windows_from_English_only_writes()
    {
        var d = LanguageChange.Decide(null, "en-US", busy: false, EnglishWindows, All);
        Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.WriteOnly, "en-US"), d);
    }

    [Fact]
    public void Follow_Windows_on_a_German_Windows_from_English_switches()
        => Assert.Equal(new LanguageChangeDecision(LanguageChangeKind.Switch, "de-DE"),
            LanguageChange.Decide(null, "en-US", busy: false, ["de-DE", "en-US"], All));

    [Fact]
    public void An_unlisted_setting_resolves_past_itself()
        => Assert.Equal("en-US", UiLanguage.Resolve("fr-FR", EnglishWindows, All));

    [Fact]
    public void An_unlisted_setting_shows_follow_windows()
        => Assert.Equal("", LanguageChange.PickerSelection("fr-FR", All));

    [Theory]
    [InlineData(null, "")]
    [InlineData("de-DE", "de-DE")]
    [InlineData("ru", "ru-RU")]
    public void The_picker_shows_the_list_entry_a_setting_picks(string? setting, string expected)
        => Assert.Equal(expected, LanguageChange.PickerSelection(setting, All));
}
```

- [ ] **Step 2: Run them to see them fail.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~UiLanguageListTests|FullyQualifiedName~LanguageChangeTests"`. Expected: build FAIL, `NativeName`, `HasOwnName`, `TableCultures`, `TableCulturesIn`, `Listed` and `LanguageChange` do not exist.
- [ ] **Step 3: Write the Core code.** Add to `UiLanguage` (below `ParseOverride`):

```csharp
    /// <summary>The satellite each culture's Core table compiles to. A folder beside the exe that holds it is a culture
    /// with tables (the App's own tables compile into resources.pri and leave no folder).</summary>
    public const string CoreSatellite = "ModManager.Core.resources.dll"; // not-prose: file name

    // Each language named in its own language, the same in every table, so a person who cannot read the current
    // language can still find their own. Data, not table keys (L8a spec, "The picker").
    private static readonly Dictionary<string, string> OwnNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = "English", // not-prose: a language's own name
        ["de-DE"] = "Deutsch", // not-prose: a language's own name
        ["ru-RU"] = "Русский", // not-prose: a language's own name
        ["zh-Hans"] = "简体中文", // not-prose: a language's own name
    };

    public static bool HasOwnName(string tag) => OwnNames.ContainsKey(tag);

    /// <summary>The language's name in that language. A culture without an entry gives ICU's native name.</summary>
    public static string NativeName(string tag)
        => OwnNames.TryGetValue(tag, out var name) ? name : CultureInfo.GetCultureInfo(tag).NativeName;

    /// <summary>The cultures that have tables, from folder names: English first, then the rest in ordinal order. A name
    /// that is not a predefined culture is skipped.</summary>
    public static IReadOnlyList<string> TableCultures(IEnumerable<string> cultureFolders)
    {
        var rest = cultureFolders.Select(ParseOverride).OfType<string>()
            .Where(c => !string.Equals(c, Fallback, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal);
        return [Fallback, .. rest];
    }

    /// <summary><see cref="TableCultures"/> for the folders under <paramref name="baseDirectory"/> that hold
    /// <see cref="CoreSatellite"/>. A folder that cannot be read gives <see cref="Shipped"/>.</summary>
    public static IReadOnlyList<string> TableCulturesIn(string baseDirectory)
    {
        try
        {
            return TableCultures(Directory.EnumerateDirectories(baseDirectory)
                .Where(d => File.Exists(Path.Combine(d, CoreSatellite)))
                .Select(d => Path.GetFileName(d)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Shipped; }
    }

    /// <summary>The entry of <paramref name="available"/> that <paramref name="tag"/> picks, or null.</summary>
    public static string? Listed(string? tag, IReadOnlyList<string> available) => Match(tag, available);
```

  `ParseOverride("")` and `ParseOverride("runtimes")` return null, so both are skipped. Create `src/ModManager.Core/Text/LanguageChange.cs`:

```csharp
namespace ModManager.Core.Text;

public enum LanguageChangeKind { Busy, WriteOnly, Switch }

/// <summary>What a pick in the Language picker does, and the language it resolves to.</summary>
public sealed record LanguageChangeDecision(LanguageChangeKind Kind, string Tag);

/// <summary>The Language picker's decisions (L8a). Pure: the App passes the Windows languages and the list.</summary>
public static class LanguageChange
{
    /// <summary>Busy: no swap (a dialog or an operation holds window 1). WriteOnly: the setting changes and the language
    /// does not (Follow Windows on a Windows already in the current language). Switch: rebuild the window in Tag.</summary>
    public static LanguageChangeDecision Decide(string? requested, string current, bool busy,
        IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> available)
    {
        var tag = UiLanguage.Resolve(requested, windowsLanguages, available);
        if (busy) return new(LanguageChangeKind.Busy, tag);
        return string.Equals(tag, current, StringComparison.OrdinalIgnoreCase)
            ? new(LanguageChangeKind.WriteOnly, tag)
            : new(LanguageChangeKind.Switch, tag);
    }

    /// <summary>The picker entry a stored setting selects: its list entry, or "" (Follow Windows) for no setting or a
    /// language the list does not hold.</summary>
    public static string PickerSelection(string? setting, IReadOnlyList<string> available)
        => UiLanguage.Listed(setting, available) ?? "";
}
```

- [ ] **Step 4: Run the tests.** Same filter. Expected: PASS, 24 tests (15 in `UiLanguageListTests`, 9 in `LanguageChangeTests`).
- [ ] **Step 5: Move the App's half.** Create `src/ModManager.App/Services/LanguageApply.cs` with the code that `Program` holds today:

```csharp
using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Both halves of applying a language (L3b, L8a): the .NET cultures and the MRT override. Program runs it at
/// startup, and LanguageSwitch runs it on the UI thread for a live switch.</summary>
internal static class LanguageApply
{
    /// <summary>The languages the picker lists and startup resolves against. Release: UiLanguage.Shipped. Debug: every
    /// culture with tables beside the exe, so a switch can be tested before L8 widens Shipped.</summary>
    public static IReadOnlyList<string> Available()
    {
#if DEBUG
        return UiLanguage.TableCulturesIn(AppContext.BaseDirectory);
#else
        return UiLanguage.Shipped;
#endif
    }

    public static void Apply(string tag)
    {
        UiLanguage.Apply(tag);
        SetResourceLanguage(tag);
    }

    // The MRT half, which x:Uid and ResourceLoader resolve against. Packaged and unpackaged keep the override in
    // different places (L1 trap 2).
    public static void SetResourceLanguage(string tag)
    {
        if (AgentToolService.PackageFamilyName() is not null)
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
        else
            Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
    }

    public static IReadOnlyList<string> WindowsLanguages()
    {
        try { return Windows.System.UserProfile.GlobalizationPreferences.Languages.ToList(); }
        catch { return [System.Globalization.CultureInfo.CurrentUICulture.Name]; }
    }
}
```

  In `Program.ApplyLanguage`, the override branch calls `ModManager.App.Services.LanguageApply.Apply(forced)`. The normal branch becomes:

```csharp
            var setting = ModManager.Core.AppSettingsFile.Read(ModManager.App.Services.AppSettingsService.DefaultPath).Language;
            var tag = ModManager.Core.Text.UiLanguage.Resolve(setting, ModManager.App.Services.LanguageApply.WindowsLanguages(),
                ModManager.App.Services.LanguageApply.Available());
            ModManager.App.Services.LanguageApply.Apply(tag);
```

  The catch applies `Fallback` through `UiLanguage.Apply` and `LanguageApply.SetResourceLanguage`, each in its own `try`. Delete `Program.SetResourceLanguage` and `Program.WindowsLanguages`.
- [ ] **Step 6: Build the App.** `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`. Expected: 0 errors, 0 warnings.
- [ ] **Step 7: Run the suite.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > <workspace>/t1-suite.txt`. Expected: 0 failed. `CoreProseFenceTests` and `AppProseFenceTests` stay green (every new literal is marked).
- [ ] **Step 8: Commit.** `feat(l8a): the language list, native names and the switch decision`

### Task 2: `Loc.Reset`

**Files:**
- Create: `src/ModManager.App/Text/Resettable.cs`
- Modify: `src/ModManager.App/Text/Loc.cs:17` (the `Lazy` field) and add `Reset`
- Modify: `tests/ModManager.Tests/ModManager.Tests.csproj` (link `Resettable.cs`)
- Create: `tests/ModManager.Tests/Text/ResettableTests.cs`

**Interfaces:**
- Produces: `internal sealed class Resettable<T>(Func<T> create) { T Value { get; } void Reset(); }` in `ModManager.App.Text`; `public static void Loc.Reset()`.

- [ ] **Step 1: Link the file into the tests.** In `ModManager.Tests.csproj`, beside the `ModNameIndexSource.cs` link: `<Compile Include="..\..\src\ModManager.App\Text\Resettable.cs" Link="App\Resettable.cs" />`.
- [ ] **Step 2: Write the failing test** `tests/ModManager.Tests/Text/ResettableTests.cs`:

```csharp
using ModManager.App.Text;

namespace ModManager.Tests.Text;

public class ResettableTests
{
    [Fact]
    public void It_builds_once_until_reset_then_once_more()
    {
        var built = 0;
        var r = new Resettable<object>(() => { built++; return new object(); });
        var first = r.Value;
        Assert.Same(first, r.Value);
        Assert.Equal(1, built);

        r.Reset();
        Assert.NotSame(first, r.Value);
        Assert.Equal(2, built);
    }

    [Fact]
    public void A_failed_build_throws_on_every_touch_until_reset()
    {
        var fail = true;
        var r = new Resettable<string>(() => fail ? throw new InvalidOperationException("no table") : "table");
        Assert.Throws<InvalidOperationException>(() => r.Value);
        fail = false;
        Assert.Throws<InvalidOperationException>(() => r.Value); // the failure is cached, as Lazy did
        r.Reset();
        Assert.Equal("table", r.Value);
    }
}
```

- [ ] **Step 3: Run it to see it fail.** `--filter FullyQualifiedName~ResettableTests`. Expected: build FAIL, the file does not exist.
- [ ] **Step 4: Write `Resettable.cs`:**

```csharp
namespace ModManager.App.Text;

/// <summary>A Lazy that can be dropped and built again. Loc holds its ResourceLoader in one, so a language switch can make
/// the next lookup build a loader in the new language (L8a).</summary>
internal sealed class Resettable<T>(Func<T> create)
{
    private Lazy<T> _lazy = new(create);

    public T Value => Volatile.Read(ref _lazy).Value;

    public void Reset() => Volatile.Write(ref _lazy, new Lazy<T>(create));
}
```

  In `Loc.cs`, replace `private static readonly Lazy<ResourceLoader?> Loader = new(Create);` with `private static readonly Resettable<ResourceLoader?> Loader = new(Create);` and add:

```csharp
    /// <summary>Drop the loader, so the next lookup builds one in the language now applied (L8a). Call it on the UI
    /// thread, after LanguageApply.Apply.</summary>
    public static void Reset() => Loader.Reset();
```

  `TryGet` already reads `Loader.Value`, which keeps compiling.
- [ ] **Step 5: Run the test and build the App.** Expected: PASS, 2 tests. App build 0 errors.
- [ ] **Step 6: Commit.** `feat(l8a): Loc.Reset drops the cached resource loader`

### Task 3: Keyed exception messages compose when shown

**Files:**
- Modify: `src/ModManager.Core/Text/CoreTextException.cs` (`CoreTextLog`: add `Shown`)
- Modify: `src/ModManager.Core/ErrorRemedy.cs:45-71` (`Body`)
- Modify: `src/ModManager.Core/Text/CoreTextArg.cs:26-34` (`EmbeddedMessage`)
- Create: `tests/ModManager.Tests/Text/ShownMessageTests.cs`

**Interfaces:**
- Produces: `CoreTextLog.Shown(Exception ex) : string`. A keyed exception (`ICoreText`) composes again from `TextKey` and `TextArgs` under the current UI culture. A plural key (`<key>_<category>` with the count first) picks the current culture's form. Any other exception gives `Message`. Never throws.

- [ ] **Step 1: Write the failing tests** `tests/ModManager.Tests/Text/ShownMessageTests.cs`:

```csharp
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>A message thrown before a language switch reads in the new language when shown after it (L8a).</summary>
public class ShownMessageTests
{
    [Fact]
    public void A_keyed_exception_reads_in_the_language_it_is_shown_in()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]); // made in English
        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), CoreTextLog.Shown(e));
        Assert.NotEqual(e.Message, CoreTextLog.Shown(e));
    }

    [Fact]
    public void A_keyed_plural_picks_the_form_of_the_language_it_is_shown_in()
    {
        var e = CoreInvalidOperationException.Plural("LibraryCheck_MovedData", 3, []); // English stores the "other" form
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal(CoreText.Plural("LibraryCheck_MovedData", 3), CoreTextLog.Shown(e)); // Russian's "few" form
    }

    [Fact]
    public void A_plain_exception_gives_its_message()
        => Assert.Equal("disk on fire", CoreTextLog.Shown(new IOException("disk on fire")));

    [Fact]
    public void The_remedy_line_reads_in_the_language_it_is_shown_in()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        using var _ = new UiCultureScope("de-DE");
        Assert.Contains(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), ErrorRemedy.Describe(e));
    }

    [Fact]
    public void An_embedded_message_reads_in_the_language_it_is_shown_in()
    {
        var inner = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        using var _ = new UiCultureScope("de-DE");
        Assert.Contains(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"),
            CoreText.Format("LibraryCheck_Relink", "Game", CoreTextArg.MessageOf(inner)));
    }
}
```

- [ ] **Step 2: Run them to see them fail.** `--filter FullyQualifiedName~ShownMessageTests`. Expected: build FAIL, `CoreTextLog.Shown` does not exist.
- [ ] **Step 3: Write `Shown`** in `CoreTextLog`, below `English`:

```csharp
    private static readonly string[] PluralSuffixes = ["_zero", "_one", "_two", "_few", "_many", "_other"]; // not-prose: plural key suffixes

    /// <summary>The message in the current UI language. A keyed exception is composed again from its key and arguments,
    /// so a message made before a language switch reads in the new language (L8a). Any other exception gives its
    /// Message. Never throws.</summary>
    public static string Shown(Exception ex)
    {
        try
        {
            if (ex is not ICoreText t || !CoreText.Has(t.TextKey)) return ex.Message;
            var args = t.TextArgs.ToArray();
            if (PluralBase(t.TextKey) is { } key && args.Length > 0 && args[0] is long or int)
                return CoreText.Plural(key, Convert.ToInt64(args[0], System.Globalization.CultureInfo.InvariantCulture), args[1..]);
            return CoreText.Format(t.TextKey, args);
        }
        catch
        {
            try { return ex.Message; }
            catch { return ex.GetType().FullName ?? "Exception"; } // not-prose: type name fallback
        }
    }

    private static string? PluralBase(string key)
    {
        foreach (var s in PluralSuffixes)
            if (key.EndsWith(s, StringComparison.Ordinal)) return key[..^s.Length];
        return null;
    }
```

  In `ErrorRemedy.Body`, replace `e.Message` with `CoreTextLog.Shown(e)` in the five whole-sentence arms (`HeldCopyCollisionException`, `HeldFolderLeftException`, `PluginsTxtException`, `BaseGameFileException`, `OlderBuildOriginalException`), in the `CoreInvalidDataException` arm and in the default arm. `Mentions` keeps `e.Message`: it matches Windows' own text. In `EmbeddedMessage`:

```csharp
        public string ToString(string? format, IFormatProvider? provider)
            => Trim(provider is EnglishFormat ? CoreTextLog.English(inner) : CoreTextLog.Shown(inner));

        public override string ToString() => Trim(CoreTextLog.Shown(inner));
```

- [ ] **Step 4: Run the tests.** Expected: PASS, 5 tests.
- [ ] **Step 5: Run the suite.** `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > <workspace>/t3-suite.txt`. Expected: 0 failed. Under the invariant culture `Shown` equals `Message`, so every English pin holds.
- [ ] **Step 6: Commit.** `feat(l8a): keyed exception messages compose when shown`

### Task 4: The grouping gets an id

**Files:**
- Create: `src/ModManager.Core/ModGrouping.cs`
- Create: `src/ModManager.App/ViewModels/GroupingOption.cs`
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs:1455-1464` (`GroupModes`, `GroupMode`) and `:1490`, `:1500` (`SectionOf`)
- Modify: `src/ModManager.App/MainWindow.xaml:320-321`
- Create: `tests/ModManager.Tests/Text/ModGroupingLabelsTests.cs`

**Interfaces:**
- Produces: `enum ModGrouping { Source, Class, Category }` in `ModManager.Core`. `record GroupingOption(ModGrouping Id, string Label)` in `ModManager.App.ViewModels`. On `MainViewModel`: `GroupOptions`, `GroupOption`, `Grouping`, `SetGrouping(ModGrouping)`.

- [ ] **Step 1: Write the failing tests** `tests/ModManager.Tests/Text/ModGroupingLabelsTests.cs`:

```csharp
using System.Text.RegularExpressions;
using ModManager.Core;

namespace ModManager.Tests.Text;

/// <summary>The grouping is an id; its label is read from the table when shown (L8a). A label used as identity matched
/// nothing after a language change.</summary>
public class ModGroupingLabelsTests
{
    private static readonly string[] Keys = ["MainVm_GroupBySource", "MainVm_GroupByClass", "MainVm_GroupByCategory"];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void The_grouping_ids_are_source_class_category_in_that_order()
        => Assert.Equal([ModGrouping.Source, ModGrouping.Class, ModGrouping.Category], Enum.GetValues<ModGrouping>());

    [Fact]
    public void Every_culture_names_the_three_groupings_apart()
    {
        foreach (var (culture, table) in Catalogs.AppCultures(RepoRoot()))
        {
            var labels = Keys.Select(k => table[k]).ToList();
            Assert.True(labels.Distinct(StringComparer.Ordinal).Count() == 3, $"{culture} names two groupings alike");
        }
    }

    [Fact]
    public void The_view_model_compares_the_id_never_the_label()
    {
        var vm = File.ReadAllText(Path.Combine(RepoRoot(), "src", "ModManager.App", "ViewModels", "MainViewModel.cs"));
        Assert.DoesNotMatch(new Regex(@"==\s*Loc\.Get\(""MainVm_GroupBy"), vm);
        foreach (var (id, key) in new[] { ("Source", Keys[0]), ("Class", Keys[1]), ("Category", Keys[2]) })
            Assert.Contains($"ModGrouping.{id} => Loc.Get(\"{key}\")", vm);
    }
}
```

- [ ] **Step 2: Run them to see them fail.** `--filter FullyQualifiedName~ModGroupingLabelsTests`. Expected: build FAIL, `ModGrouping` does not exist.
- [ ] **Step 3: Write the code.** `src/ModManager.Core/ModGrouping.cs`:

```csharp
namespace ModManager.Core;

/// <summary>How the mod list is sectioned. An id, never a label: the label is read from the table when shown.</summary>
public enum ModGrouping { Source, Class, Category }
```

  `src/ModManager.App/ViewModels/GroupingOption.cs`:

```csharp
using ModManager.Core;

namespace ModManager.App.ViewModels;

/// <summary>One entry of the grouping picker: the id the list sections by, and its label in the current language.</summary>
public sealed record GroupingOption(ModGrouping Id, string Label)
{
    public override string ToString() => Label;
}
```

  In `MainViewModel`, replace `GroupModes`, `GroupMode` and `OnGroupModeChanged` with:

```csharp
    // View toggle: group the list by source (paks / UE4SS installed / bundled), by MP-safety class or by category.
    // The id is the identity; the label is read once per view model, in its language.
    public IReadOnlyList<GroupingOption> GroupOptions { get; } =
        [.. new[] { ModGrouping.Source, ModGrouping.Class, ModGrouping.Category }.Select(g => new GroupingOption(g, GroupingLabel(g)))];

    [ObservableProperty] public partial GroupingOption? GroupOption { get; set; }

    public ModGrouping Grouping => GroupOption?.Id ?? ModGrouping.Source;

    public void SetGrouping(ModGrouping id) => GroupOption = GroupOptions.First(o => o.Id == id);

    private static string GroupingLabel(ModGrouping g) => g switch
    {
        ModGrouping.Class => Loc.Get("MainVm_GroupByClass"),
        ModGrouping.Category => Loc.Get("MainVm_GroupByCategory"),
        ModGrouping.Source => Loc.Get("MainVm_GroupBySource"),
        _ => Loc.Get("MainVm_GroupBySource"),
    };

    partial void OnGroupOptionChanged(GroupingOption? value)
    {
        // Re-group from the STATE list, never the filtered render list — regrouping while a
        // filter is typed must not collapse _allRows (OrderAndStampSections reassigns it), or
        // Disable-all / play-vanilla silently act on the visible subset (F-015 close-out fix).
        if (_allRows.Count > 0) OrderAndStampSections(_allRows.ToList()); // re-group in place, no rescan
    }
```

  In the constructor, after `_appSettings = appSettings;`, add `GroupOption = GroupOptions[0];`. In `SectionOf`, `if (GroupMode == Loc.Get("MainVm_GroupByCategory"))` becomes `if (Grouping == ModGrouping.Category)`, and the class test becomes `if (Grouping == ModGrouping.Class)`. Update the comments at `:1078`, `:1472` and `:1485` from `GroupMode` to `Grouping`. In `MainWindow.xaml`, the `GroupModeCombo` binds `ItemsSource="{x:Bind ViewModel.GroupOptions}"` and `SelectedItem="{x:Bind ViewModel.GroupOption, Mode=TwoWay}"`.
- [ ] **Step 4: Run the tests.** Expected: PASS, 3 tests.
- [ ] **Step 5: Build the App clean.** Delete `src/ModManager.App/obj` and `src/ModManager.App/bin`, then build. Expected: 0 errors. If x:Bind reports that it cannot convert `object` to `GroupingOption` for the two-way `SelectedItem`, change the property to `public partial object? GroupOption` and read `Grouping` as `(GroupOption as GroupingOption)?.Id ?? ModGrouping.Source`.
- [ ] **Step 6: Live check.** Start the Debug App, open a game, pick each grouping through `GroupModeCombo` (`Expand-Node`, then `Select-Realized` on the item), and read the section header `TextBlock`s. Expected: the same headers as on `master` for each grouping. Close the App with `WindowPattern.Close()`.
- [ ] **Step 7: Run the suite and commit.** Expected: 0 failed. Commit `fix(l8a): the mod list grouping is an id, not its label`

### Task 5: Library findings store keys and data

**Files:**
- Create: `src/ModManager.Core/LibraryCheck/FindingText.cs`
- Modify: `src/ModManager.Core/LibraryCheck/LibraryFinding.cs`
- Modify: `src/ModManager.Core/LibraryCheck/LibraryChecker.cs:80-169` (the five constructors)
- Modify: `src/ModManager.App/Services/LibraryCheckService.cs:9`, `:68`, `:115`
- Modify: `tests/ModManager.Tests/LibraryCheck/LibraryCheckApplyTests.cs:28,73,100,102`, `LibraryCheckReviewFixTests.cs:48`, `tests/ModManager.Tests/Text/LibraryHomeEnglishPinsTests.cs:407`, `LibraryHomeReadsTheTableTests.cs:372`
- Create: `tests/ModManager.Tests/LibraryCheck/LibraryFindingRecomposesTests.cs`

**Interfaces:**
- Produces: `sealed record FindingText(IReadOnlyList<StoredText> Parts)` with `Of(string key, params string[] args)`, `And(StoredText part)` and `Show() : string`. `LibraryFinding(string GameId, string Kind, FindingText ProblemText, FindingText? FixText, LibraryFindingTier Tier, GameEntry? Proposed, string Fingerprint)` with computed `Problem` and `Fix`. `LibraryCheckNotice(AppliedFix Fix, string GameName, LibraryFinding? Finding)` with computed `Sentence`.

- [ ] **Step 1: Write the failing test** `tests/ModManager.Tests/LibraryCheck/LibraryFindingRecomposesTests.cs`:

```csharp
using ModManager.Core;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Manifest;
using ModManager.Core.Stores;
using ModManager.Core.Text;
using ModManager.Tests.Text;

namespace ModManager.Tests.LibraryCheck;

/// <summary>A finding made in one language reads in the language it is shown in (L8a, core-text: store the kind and
/// data, compose when shown).</summary>
public class LibraryFindingRecomposesTests
{
    [Fact]
    public void A_missing_game_found_in_English_reads_in_German()
    {
        var root = Path.Combine(Path.GetTempPath(), "l8a-missing-" + Guid.NewGuid().ToString("N")); // never created
        var reg = new GameRegistry { Games = [new GameEntry { Id = "g", GameName = "ELDEN RING", Engine = "custom", GameRoot = root }] };
        var f = Assert.Single(LibraryChecker.Find(reg, Array.Empty<GameManifestEntry>(), Array.Empty<InstalledGame>()));
        var english = f.Problem;

        using var _ = new UiCultureScope("de-DE");
        Assert.Equal(CoreText.Format("LibraryCheck_Missing", "ELDEN RING", root), f.Problem);
        Assert.NotEqual(english, f.Problem);
    }

    [Fact]
    public void A_two_part_fix_joins_its_parts_in_the_language_it_is_shown_in()
    {
        var fix = new FindingText([StoredText.Of("LibraryCheck_MovedFix", @"D:\Games\X"), StoredText.PluralOf("LibraryCheck_MovedData", 3)]);
        using var _ = new UiCultureScope("ru-RU");
        Assert.Equal(CoreText.Sentences(CoreText.Format("LibraryCheck_MovedFix", @"D:\Games\X"), CoreText.Plural("LibraryCheck_MovedData", 3)),
            fix.Show());
    }
}
```

  Check the `using` lines against the real namespaces of `GameRegistry`, `GameEntry` and `InstalledGame` (copy them from `LibraryCheckDiskKindsTests.cs`).
- [ ] **Step 2: Run it to see it fail.** `--filter FullyQualifiedName~LibraryFindingRecomposesTests`. Expected: build FAIL, `FindingText` does not exist.
- [ ] **Step 3: Write `FindingText.cs`:**

```csharp
using ModManager.Core.Text;

namespace ModManager.Core.LibraryCheck;

/// <summary>A finding's sentence as keys and data, joined as sentences and composed in the reader's language each time it
/// is read (L8a). In memory only: the check log stores the fingerprint and the change, never this text.</summary>
public sealed record FindingText(IReadOnlyList<StoredText> Parts)
{
    public static FindingText Of(string key, params string[] args) => new([StoredText.Of(key, args)]);

    public FindingText And(StoredText part) => new([.. Parts, part]);

    public string Show() => CoreText.Sentences([.. Parts.Select(Compose)]);

    private static string Compose(StoredText p)
    {
        var args = (p.Args ?? []).Cast<object?>().ToArray();
        return p.Count is { } n ? CoreText.Plural(p.Key, n, args) : CoreText.Format(p.Key, args);
    }
}
```

  Replace the record in `LibraryFinding.cs`:

```csharp
public sealed record LibraryFinding(
    string GameId,
    string Kind,
    FindingText ProblemText,
    FindingText? FixText,
    LibraryFindingTier Tier,
    GameEntry? Proposed,
    string Fingerprint)
{
    /// <summary>What is wrong, in the current UI language.</summary>
    public string Problem => ProblemText.Show();

    /// <summary>What the fix does, in the current UI language, or null when there is no fix.</summary>
    public string? Fix => FixText?.Show();
}
```

  In `LibraryChecker`, each `CoreText.Format(key, a, b)` becomes `FindingText.Of(key, a, b)` and each `CoreText.Get(key)` becomes `FindingText.Of(key)`: `StoreMismatch` (`:80`), `ManifestRelink` (`:104`), `LaunchStale` (`:120`) and `Missing`. `Moved` becomes:

```csharp
        var problem = FindingText.Of("LibraryCheck_Moved", game.GameName, game.GameRoot, hit.InstallDir);
        var fingerprint = string.Join("|", LibraryFindingKinds.Moved, game.GameRoot, hit.InstallDir);

        // The blockers read the disk, so they are composed now and carried as data: they stay in the pass's language
        // until the next check.
        if (!plan.CanSave)
            return new LibraryFinding(game.Id, LibraryFindingKinds.Moved,
                problem.And(StoredText.Of("LibraryCheck_MovedBlocked", CoreText.Sentences([.. plan.Blockers]))),
                null, LibraryFindingTier.Offered, null, fingerprint);

        var fix = FindingText.Of("LibraryCheck_MovedFix", hit.InstallDir);
        if (plan.DataDir is { } move) fix = fix.And(StoredText.PluralOf("LibraryCheck_MovedData", move.FileCount));
        return new LibraryFinding(game.Id, LibraryFindingKinds.Moved, problem, fix,
            LibraryFindingTier.Offered, proposed, fingerprint);
```

  `FileCount` is the count `CoreText.Plural` received before. If it is an `int`, `PluralOf` takes it as `long` with no cast.
- [ ] **Step 4: The notice.** In `LibraryCheckService.cs`:

```csharp
/// <summary>A quiet fix the check applied. <see cref="Sentence"/> is the finding's problem and fix, composed in the current
/// language when read; empty for a fix read back from the log (its sentence was never stored).</summary>
public sealed record LibraryCheckNotice(AppliedFix Fix, string GameName, LibraryFinding? Finding)
{
    public string Sentence => Finding is null ? ""
        : Finding.Fix is { Length: > 0 } fix ? CoreText.Sentences(Finding.Problem, fix) : Finding.Problem;
}
```

  `RecentQuiet` passes `null` for the third argument. `RunCore` (`:115`) becomes `applied.Add(new LibraryCheckNotice(fix, name, f));` and loses its `// not-prose` marker. `CoreText.Sentences` joins with `Sentence_Join`, which is one space in English, so the English is unchanged.
- [ ] **Step 5: The test sites.** Each `"p", "f"` pair becomes keys of the same kind: `StoreMismatch` sites take `FindingText.Of("LibraryCheck_StoreMismatch", "G"), FindingText.Of("LibraryCheck_StoreMismatchFix")`; `LaunchStale` takes `FindingText.Of("LibraryCheck_LaunchStale", "G"), FindingText.Of("LibraryCheck_LaunchStaleFix")`; `Moved` takes `FindingText.Of("LibraryCheck_Moved", "G", "a", "b"), FindingText.Of("LibraryCheck_MovedFix", "b")`; `Missing` takes `FindingText.Of("LibraryCheck_Missing", "G", "a"), null`. None of these tests asserts on `"p"` or `"f"`.
- [ ] **Step 6: Run the library tests.** `--filter "FullyQualifiedName~LibraryCheck|FullyQualifiedName~LibraryHome|FullyQualifiedName~LibraryFinding"`. Expected: PASS. `LibraryCheckDiskKindsTests` keeps its English pins, and `LibraryHomeReadsTheTableTests` reads its findings inside its `PseudoTable` scope.
- [ ] **Step 7: Run the suite, build the App, commit.** Expected: 0 failed, 0 errors. Commit `feat(l8a): library findings store keys and data and compose when read`

### Task 6: `HeldText`, the status API and the read-back sites

**Files:**
- Create: `src/ModManager.App/Text/HeldText.cs`
- Modify: `tests/ModManager.Tests/ModManager.Tests.csproj` (link `HeldText.cs`)
- Create: `tests/ModManager.Tests/Text/HeldTextTests.cs`
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs:166` (`StatusText`), `:299-309` (`AmbientStatus`, `AnswerStatus`), `:775-825` (`_outsideThemeStatus`), `:1900-1911`, `:3777-3891`, `:4049-4084`
- Modify: `src/ModManager.App/ViewModels/LibraryViewModel.cs:371-475` (`_checkMessage`, `_checkUndoMessage`)

**Interfaces:**
- Produces: `sealed class HeldText` (`ModManager.App.Text`): `static From(Func<string>)`, `static Fixed(string)`, `static Empty`, `Text`, `IsFixed`, `Compose()`, `Recompose() : HeldText?`.
- Produces on `MainViewModel`: `HeldText Status`, `string StatusText` (getter, setter kept until Task 7), `SetStatus(Func<string>)`, `ShowStatus(HeldText)`, `ShowFixedStatus(string)`, `AmbientStatus(Func<string>)`, `AnswerStatus(Func<string>)`.
- Produces on `LibraryViewModel`: `CheckMessages() : (HeldText Message, HeldText Undo)`, `RestoreCheckMessages(HeldText, HeldText)`.

- [ ] **Step 1: Link** `<Compile Include="..\..\src\ModManager.App\Text\HeldText.cs" Link="App\HeldText.cs" />` into `ModManager.Tests.csproj`.
- [ ] **Step 2: Write the failing tests** `tests/ModManager.Tests/Text/HeldTextTests.cs`. Each kind of status site recomposes under a new table. `PseudoTable` stands in for the new language, through `CoreText` (Loc cannot load headless; a `Loc` composer behaves the same way, since it reads the current table on every call).

```csharp
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class HeldTextTests
{
    [Fact]
    public void A_table_sentence_recomposes()
    {
        var held = HeldText.From(() => CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"));
        using var _ = CoreText.UseTable(new PseudoTable());
        var again = held.Recompose();
        Assert.NotNull(again);
        Assert.Equal(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), again!.Text);
        Assert.NotEqual(held.Text, again.Text);
    }

    [Fact]
    public void An_error_line_recomposes()
    {
        var e = new CoreInvalidOperationException("LibraryCheck_LaunchStale", ["ELDEN RING"]);
        var held = HeldText.From(() => ErrorRemedy.Describe(e));
        using var _ = CoreText.UseTable(new PseudoTable());
        Assert.Equal(ErrorRemedy.Describe(e), held.Recompose()!.Text);
        Assert.StartsWith("[", held.Recompose()!.Text);
    }

    [Fact]
    public void A_Core_composition_recomposes()
    {
        var held = HeldText.From(() => BulkSnapshot.Reassurance("Before update"));
        using var _ = CoreText.UseTable(new PseudoTable());
        Assert.Equal(BulkSnapshot.Reassurance("Before update"), held.Recompose()!.Text);
    }

    [Fact]
    public void A_read_back_recomposes_both_parts()
    {
        var earlier = HeldText.From(() => CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"));
        var later = HeldText.From(() => CoreText.Sentences(earlier.Compose(), CoreText.Get("ErrorRemedy_TryAgainSuffix")));
        using var _ = CoreText.UseTable(new PseudoTable());
        Assert.Equal(PseudoText.Sentences(CoreText.Format("LibraryCheck_LaunchStale", "ELDEN RING"), CoreText.Get("ErrorRemedy_TryAgainSuffix")),
            later.Recompose()!.Text);
    }

    [Fact]
    public void A_fixed_text_cannot_be_said_again()
    {
        var held = HeldText.Fixed("Nothing was moved.");
        Assert.True(held.IsFixed);
        Assert.Null(held.Recompose());
        Assert.Equal("Nothing was moved.", held.Compose());
    }

    [Fact]
    public void A_composer_that_throws_on_the_second_call_gives_no_recompose_and_keeps_its_text()
    {
        var calls = 0;
        var held = HeldText.From(() => ++calls == 1 ? "first" : throw new InvalidOperationException());
        Assert.Null(held.Recompose());
        Assert.Equal("first", held.Compose());
    }
}
```

  If `PseudoText.Sentences` does not match what `CoreText.Sentences` gives under `PseudoTable`, compute the expected text inside the `using` as `CoreText.Sentences(CoreText.Format(...), CoreText.Get(...))`. The point of the test is that both parts come back bracketed.
- [ ] **Step 3: Run them to see them fail.** `--filter FullyQualifiedName~HeldTextTests`. Expected: build FAIL.
- [ ] **Step 4: Write `HeldText.cs`:**

```csharp
namespace ModManager.App.Text;

/// <summary>A sentence 626 composed and keeps showing: the status line, the library check's lines (L8a). It keeps its
/// composer, so a language switch can say it again in the new language. A composer captures values, never the view
/// model, so it still works after the view model that made it is disposed.</summary>
public sealed class HeldText
{
    private readonly Func<string>? _compose;

    private HeldText(Func<string>? compose, string text)
    {
        _compose = compose;
        Text = text;
    }

    public static HeldText Empty { get; } = new(null, "");

    /// <summary>Compose now and keep the composer.</summary>
    public static HeldText From(Func<string> compose) => new(compose, compose());

    /// <summary>Text that cannot be composed again (an opaque refusal a service returned). Dropped after a switch.</summary>
    public static HeldText Fixed(string text) => new(null, text);

    public string Text { get; }

    public bool IsFixed => _compose is null;

    /// <summary>The text composed now, in the current language. The held text when there is no composer or it throws.</summary>
    public string Compose()
    {
        if (_compose is null) return Text;
        try { return _compose(); }
        catch { return Text; }
    }

    /// <summary>A copy composed under the current culture, or null when this text cannot be said again.</summary>
    public HeldText? Recompose()
    {
        if (_compose is null) return null;
        try { return new HeldText(_compose, _compose()); }
        catch { return null; }
    }
}
```

- [ ] **Step 5: Run the tests.** Expected: PASS, 6 tests.
- [ ] **Step 6: The status API.** In `MainViewModel`, replace `[ObservableProperty] public partial string StatusText { get; set; } = Loc.Get("MainVm_NoGame");` with:

```csharp
    private HeldText _status = HeldText.From(() => Loc.Get("MainVm_NoGame"));

    /// <summary>The status line as held text: what a language switch carries and says again (L8a).</summary>
    public HeldText Status => _status;

    /// <summary>The status line. Bound by AppStatusText. The setter goes in L8a Task 7; until then a set is fixed text.</summary>
    public string StatusText
    {
        get => _status.Text;
        set => ShowStatus(HeldText.Fixed(value));
    }

    /// <summary>Compose a status line and keep the composer. The composer captures locals, never a field or this.</summary>
    public void SetStatus(Func<string> compose) => ShowStatus(HeldText.From(compose));

    /// <summary>A status line that cannot be composed again. Each call site says why, with a "// fixed:" comment.</summary>
    public void ShowFixedStatus(string text) => ShowStatus(HeldText.Fixed(text));

    public void ShowStatus(HeldText held)
    {
        var changed = !string.Equals(_status.Text, held.Text, StringComparison.Ordinal);
        _status = held;
        if (changed) OnPropertyChanged(nameof(StatusText));
    }
```

  `AmbientStatus(Func<string> compose)` calls `SetStatus(compose)` inside its gate. `AnswerStatus(Func<string> compose)` calls `SetStatus(compose)` and then holds. Change their 14 callers from `AmbientStatus(x)` to `AmbientStatus(() => x)`, copying any field the expression reads into a local first.
- [ ] **Step 7: The theme note.** `_outsideThemeStatus` becomes `private HeldText? _outsideThemeStatus;`. Line 775 becomes `SetStatus(() => <the same expression, with savedId and showing.Name copied to locals first>); _outsideThemeStatus = Status;`. Line 824 becomes `if (_outsideThemeStatus is not null && ReferenceEquals(Status, _outsideThemeStatus)) { var name = value.Name; SetStatus(() => Loc.Format("MainVm_ThemeApplied", name)); }`.
- [ ] **Step 8: The read-back sites.** Each one reads the `HeldText`, not the string.
  - `:1906-1911` (bulk refusals):

```csharp
        if (saved is not null) { var profile = saved; SetStatus(() => BulkSnapshot.Reassurance(profile)); }
        // The rest went through; the ones that refused are named, with the reason 626 gave for each.
        if (directRefused.Count > 0)
        {
            var head = saved is not null ? Status : null;
            var refused = directRefused.ToList();
            var turningOn = on;
            SetStatus(() => CoreText.Sentences(head?.Compose() ?? "",
                turningOn
                    ? Loc.Format("MainVm_BulkRefusedOn", refused.Count, CoreText.Sentences([.. refused.Select(r => Loc.Format("MainVm_NameError", r.Name, r.Error))]))
                    : Loc.Format("MainVm_BulkRefusedOff", refused.Count, CoreText.Sentences([.. refused.Select(r => Loc.Format("MainVm_NameError", r.Name, r.Error))]))));
        }
```

  - `:3777-3891` (identify run): `sweptNote`, `searchNote`, `adoptionNote` and `identifyNote` become `HeldText?`. `sweptNote = StatusText` becomes `sweptNote = Status`, and the same for the other three captures. `sweptNote = DiscoveryNameSearch.Note(swept, auto: false)` becomes `{ var s = swept; sweptNote = HeldText.From(() => DiscoveryNameSearch.Note(s, auto: false)); }`. Both `IdentifyRunReport.Summarize` calls become `SetStatus(() => IdentifyRunReport.Summarize(new IdentifyRunOutcome { ..., AdoptionNote = adoptionNote?.Compose(), IdentifyNote = identifyNote?.Compose(), NameSearchNote = sweptNote?.Compose(), NothingHappenedLine = searchNote?.Compose() }))`. Copy `written.Count`, `named`, `filled`, `dropped`, `stopped` and `downloadsNote` into locals first. `named` and `filled` are reassigned earlier, so the copies must come after their last write.
  - `:4049-4084` (discovery sweep): `var before = StatusText;` becomes `var before = Status;`, and `if (auto) StatusText = before;` becomes `if (auto) ShowStatus(before);`. `searchNote` becomes `HeldText?`, set as `{ var s = swept; var a = auto; searchNote = HeldText.From(() => DiscoveryNameSearch.Note(s, a)); }`. `SayWhatTheSearchLeft` becomes:

```csharp
        void SayWhatTheSearchLeft()
        {
            if (searchNote is null) return;
            var prior = Status;
            var note = searchNote;
            SetStatus(() =>
            {
                var p = prior.Compose();
                return string.IsNullOrWhiteSpace(p) ? note.Compose() : CoreText.Sentences(p, note.Compose());
            });
        }
```

  `CoreText.Sentences` joins with one space in English, the same as `+ " " +`, and with no space in zh-Hans.
- [ ] **Step 9: The library messages.** In `LibraryViewModel`, `_checkMessage` and `_checkUndoMessage` become `HeldText` fields, initialised to `HeldText.Empty`. `CheckMessage` returns `_checkMessage.Text`, and the visibility tests read `.Text.Length`. The writes become:

```csharp
        _checkMessage = HeldText.Empty;
        _checkUndoMessage = HeldText.Empty;
        ...
                _checkMessage = HeldText.From(() => Loc.Get("Library_CheckMatches"));
        ...
            var failure = e;
            _checkMessage = HeldText.From(() => ErrorRemedy.Describe(failure, Loc.Get("Library_CheckFailed")));
        ...
        _checkUndoMessage = HeldText.Fixed(CoreText.Sentences([.. refusals])); // the undo log composes these refusals
```

  Add:

```csharp
    /// <summary>The check's two lines, for a language switch to carry (L8a).</summary>
    internal (HeldText Message, HeldText Undo) CheckMessages() => (_checkMessage, _checkUndoMessage);

    /// <summary>Say the carried lines again in this view model's language. A fixed line is dropped.</summary>
    internal void RestoreCheckMessages(HeldText message, HeldText undo)
    {
        _checkMessage = message.Recompose() ?? HeldText.Empty;
        _checkUndoMessage = undo.Recompose() ?? HeldText.Empty;
        RefreshCheck();
    }
```

- [ ] **Step 10: Build the App and run the suite.** Expected: 0 errors, 0 failed. `AppProseFenceTests`, `AppLocKeysTests` and fence 9 stay green, since every key stays a literal inside its lambda.
- [ ] **Step 11: Commit.** `feat(l8a): HeldText keeps the status line's composer`

### Task 7: Every status set keeps its composer

**Files:**
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs` (every remaining `StatusText =`, about 165 sites)
- Modify: `src/ModManager.App/MainWindow.xaml.cs:1042,1156,1752,2064,2068,2255,2261,2351`
- Modify: `src/ModManager.App/Tools/ToolsPanel.xaml.cs:148,185,191`
- Create: `tests/ModManager.Tests/Text/StatusLineFenceTests.cs`

**Interfaces:**
- Consumes: Task 6's status API.
- Produces: `StatusText` becomes get-only. The fence `StatusLineFenceTests`.

- [ ] **Step 1: Write the failing fence** `tests/ModManager.Tests/Text/StatusLineFenceTests.cs`:

```csharp
using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>Every status line keeps a composer that a language switch can run again (L8a). A composer captures values,
/// never a field or the view model; a line that cannot be composed again says why.</summary>
public class StatusLineFenceTests
{
    private static readonly string[] Files =
    [
        "src/ModManager.App/ViewModels/MainViewModel.cs",
        "src/ModManager.App/MainWindow.xaml.cs",
        "src/ModManager.App/Tools/ToolsPanel.xaml.cs",
    ];

    private static readonly string[] Composers = ["SetStatus", "AmbientStatus", "AnswerStatus"];

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static IEnumerable<(string File, int Line, string Text)> Lines()
    {
        foreach (var f in Files)
        {
            var lines = File.ReadAllLines(Path.Combine(RepoRoot(), f));
            for (var i = 0; i < lines.Length; i++) yield return (f, i + 1, lines[i]);
        }
    }

    // The argument of each composer call that starts with "() =>", from its open parenthesis to the matching close.
    internal static IEnumerable<(string File, int Line, string Body)> ComposerBodies()
    {
        foreach (var f in Files)
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot(), f));
            foreach (var name in Composers)
            {
                var at = 0;
                while ((at = text.IndexOf(name + "(() =>", at, StringComparison.Ordinal)) >= 0)
                {
                    var open = at + name.Length;
                    var depth = 0;
                    var i = open;
                    for (; i < text.Length; i++)
                    {
                        if (text[i] == '(') depth++;
                        else if (text[i] == ')' && --depth == 0) break;
                    }
                    yield return (f, text[..at].Count(c => c == '\n') + 1, text[open..Math.Min(i + 1, text.Length)]);
                    at = i;
                }
            }
        }
    }

    [Fact]
    public void Nothing_assigns_the_status_text()
        => Assert.Empty(Lines().Where(l => Regex.IsMatch(l.Text, @"\bStatusText\s*=(?![=>])") && !l.Text.TrimStart().StartsWith("//"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_fixed_status_says_why()
        => Assert.Empty(Lines().Where(l => l.Text.Contains("ShowFixedStatus(", StringComparison.Ordinal)
                && !l.Text.Contains("void ShowFixedStatus", StringComparison.Ordinal)
                && !Regex.IsMatch(l.Text, @"//\s*fixed:\s*\S"))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}"));

    [Fact]
    public void A_composer_captures_no_field_and_not_the_view_model()
        => Assert.Empty(ComposerBodies().Where(b => Regex.IsMatch(b.Body, @"(?<![\w.""])_[a-z]\w*|\bthis\."))
            .Select(b => $"{b.File}:{b.Line}: {b.Body}"));
}
```

- [ ] **Step 2: Run it to see it fail.** `--filter FullyQualifiedName~StatusLineFenceTests`. Expected: FAIL. `Nothing_assigns_the_status_text` lists about 165 lines.
- [ ] **Step 3: Convert every site.** Apply these rules, one file at a time:

| The set today | It becomes |
|---|---|
| `StatusText = Loc.Get("K");` | `SetStatus(() => Loc.Get("K"));` |
| `StatusText = Loc.Format("K", a, b);` | `SetStatus(() => Loc.Format("K", a, b));` |
| `StatusText = Loc.Plural("K", n, a);` | `SetStatus(() => Loc.Plural("K", n, a));` |
| `StatusText = ErrorRemedy.Describe(e);` | `SetStatus(() => ErrorRemedy.Describe(e));` |
| `StatusText = e.Message;` (`:2445`, `:2457`) | `SetStatus(() => CoreTextLog.Shown(e));` |
| A Core composer: `BulkSnapshot.Reassurance(x)`, `LaunchStatus.Launched(...)`, `ModListEmptyState.NoModLane`, `PluginsTxtWriteCheck.RedirectedMessage`, `SaveWritePolicy.Refusal(...)`, `IdentifyRunReport.Summarize(...)`, `DamagedFiles.Sentence(...)` | `SetStatus(() => <the same call>);` |
| An opaque value: `r.Error`, `result.Refusal`, a `status` or `line` local built from opaque parts, `dialog.StatusMessage`, the return of `UninstallFramework` | `ShowFixedStatus(x); // fixed: <what composed it and why it cannot be composed again>` |
| `StatusText = cond ? A : B;` | `SetStatus(() => cond ? A : B);`, with `cond` copied to a local first |

  - **Copy before you capture.** A field (`_ctx`, `_allRows`, `_lastSaveOfferSnapshot`) or a property of the view model read inside the composer is copied to a local first: `var name = _ctx!.Game.GameName; SetStatus(() => Loc.Format("K", name));`. A local that is written again after the set is copied to a new local too.
  - **Instance helpers.** Two helpers read fields, and a text copied out of them would freeze. Turn each into a static method over the value it reads:

```csharp
    private static string NexusUnavailableMessageFor(bool configured) =>
        !configured ? Loc.Get("MainVm_NexusFinalizing") : Loc.Get("MainVm_NexusConnectFirst");

    private static string CopiedNoteFor(string? snapshot) =>
        snapshot is { } snap ? Loc.Format("MainVm_SaveAlreadyCopiedUndo", snap) : "";
```

    A site then reads `var configured = _oauth.Config.IsConfigured; SetStatus(() => NexusUnavailableMessageFor(configured));`, and the same for `var snap = _lastSaveOfferSnapshot;` with `CopiedNoteFor(snap)`. Delete the old instance forms once no site uses them. `NexusNotConnectedMessage` is static and can be called inside the composer as it is.
  - **Outside the view model.** `MainWindow` and `ToolsPanel` call `ViewModel.SetStatus(() => ...)` and `ViewModel.ShowFixedStatus(...)` with the same rules. `:2351`'s `CoreTextArg.MessageOf(ex)` goes inside the composer as it is.
- [ ] **Step 4: Remove the setter.** `StatusText` becomes `public string StatusText => _status.Text;`. Build the App. Expected: 0 errors. A compile error is a site Step 3 missed: convert it.
- [ ] **Step 5: Run the fence and the suite.** Expected: the fence PASSES (3 tests). The suite: 0 failed. `AppProseFenceTests` keeps its baseline (a `// fixed:` comment is not a literal), `AppLocKeysTests` and fence 9 stay green.
- [ ] **Step 6: The English is unchanged.** Start the Debug App. Take `scripts/walk-surface-text.ps1 -Surface MainWindow -Out <workspace>/t7-walk-main.txt` and the same for `LibraryView`. Compare them with the same walks taken on `origin/master` before this task (take those first, at Step 0 of this task, with the same active game). Expected: identical. Close the App with `WindowPattern.Close()`.
- [ ] **Step 7: Commit.** `refactor(l8a): every status line keeps its composer`

### Task 8: Handlers come back on dispose, one scope per window

**Files:**
- Create: `src/ModManager.App/Services/Subscriptions.cs`
- Modify: `tests/ModManager.Tests/ModManager.Tests.csproj` (link `Subscriptions.cs`)
- Create: `tests/ModManager.Tests/Text/SubscriptionsTests.cs`
- Create: `tests/ModManager.Tests/Text/ViewModelUnhookTests.cs`
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs:54`, `:722`, `:737`, `:745`, `:3332-3340`
- Modify: `src/ModManager.App/ViewModels/LibraryViewModel.cs:249`, `:546`, `:554-557`
- Modify: `src/ModManager.App/MainWindow.xaml.cs:38`, `:77` (resolve from the window's scope)

**Interfaces:**
- Produces: `sealed class Subscriptions : IDisposable` (`ModManager.App.Services`): `Add<THandler>(THandler handler, Action<THandler> subscribe, Action<THandler> unsubscribe)`, `Guard(EventHandler)`, `Guard(Action)`, `Guard<T1, T2>(Action<T1, T2>)`, `IsDisposed`, `Dispose()`. `MainViewModel : IDisposable`, `LibraryViewModel : IDisposable`. `MainWindow` holds `IServiceScope _scope`.

- [ ] **Step 1: Link** `<Compile Include="..\..\src\ModManager.App\Services\Subscriptions.cs" Link="App\Subscriptions.cs" />`.
- [ ] **Step 2: Write the failing tests** `tests/ModManager.Tests/Text/SubscriptionsTests.cs`:

```csharp
using ModManager.App.Services;

namespace ModManager.Tests.Text;

public class SubscriptionsTests
{
    private sealed class Source
    {
        public event EventHandler? Changed;
        public event Action<string, int>? Settled;
        public int Handlers => (Changed?.GetInvocationList().Length ?? 0) + (Settled?.GetInvocationList().Length ?? 0);
        public void Raise() { Changed?.Invoke(this, EventArgs.Empty); Settled?.Invoke("g", 1); }
    }

    [Fact]
    public void Dispose_takes_back_every_handler()
    {
        var src = new Source();
        var hooks = new Subscriptions();
        var seen = 0;
        hooks.Add(hooks.Guard((_, _) => seen++), h => src.Changed += h, h => src.Changed -= h);
        hooks.Add(hooks.Guard<string, int>((_, _) => seen++), h => src.Settled += h, h => src.Settled -= h);
        src.Raise();
        Assert.Equal(2, seen);
        Assert.Equal(2, src.Handlers);

        hooks.Dispose();
        Assert.Equal(0, src.Handlers);
        src.Raise();
        Assert.Equal(2, seen);
    }

    [Fact]
    public void A_guarded_handler_a_source_still_holds_does_nothing_after_dispose()
    {
        var hooks = new Subscriptions();
        var seen = 0;
        var kept = hooks.Guard((_, _) => seen++);
        hooks.Dispose();
        kept(null, EventArgs.Empty);
        Assert.Equal(0, seen);
        Assert.True(hooks.IsDisposed);
    }

    [Fact]
    public void Add_after_dispose_throws_and_dispose_twice_is_safe()
    {
        var hooks = new Subscriptions();
        hooks.Dispose();
        hooks.Dispose();
        Assert.Throws<ObjectDisposedException>(() => hooks.Add<EventHandler>((_, _) => { }, _ => { }, _ => { }));
    }

    [Fact]
    public void An_unsubscribe_that_throws_does_not_stop_the_rest()
    {
        var src = new Source();
        var hooks = new Subscriptions();
        hooks.Add(hooks.Guard((_, _) => { }), h => src.Changed += h, h => src.Changed -= h);
        hooks.Add<EventHandler>((_, _) => { }, _ => { }, _ => throw new InvalidOperationException());
        hooks.Dispose();
        Assert.Equal(0, src.Handlers);
    }
}
```

- [ ] **Step 3: Run them to see them fail.** `--filter FullyQualifiedName~SubscriptionsTests`. Expected: build FAIL.
- [ ] **Step 4: Write `Subscriptions.cs`:**

```csharp
namespace ModManager.App.Services;

/// <summary>The handlers an object hung on longer-lived services, so Dispose can take every one back (L8a). A handler
/// wrapped by Guard does nothing once the set is disposed, so a callback already in flight lands on nothing.</summary>
public sealed class Subscriptions : IDisposable
{
    private readonly List<Action> _undo = [];
    private bool _disposed;

    public bool IsDisposed => Volatile.Read(ref _disposed);

    /// <summary>Subscribe now and remember how to unsubscribe.</summary>
    public void Add<THandler>(THandler handler, Action<THandler> subscribe, Action<THandler> unsubscribe) where THandler : Delegate
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        subscribe(handler);
        lock (_undo) _undo.Add(() => unsubscribe(handler));
    }

    public EventHandler Guard(EventHandler handler) => (s, e) => { if (!IsDisposed) handler(s, e); };

    public Action Guard(Action handler) => () => { if (!IsDisposed) handler(); };

    public Action<T1, T2> Guard<T1, T2>(Action<T1, T2> handler) => (a, b) => { if (!IsDisposed) handler(a, b); };

    public void Dispose()
    {
        if (IsDisposed) return;
        Volatile.Write(ref _disposed, true);
        List<Action> undo;
        lock (_undo) { undo = [.. _undo]; _undo.Clear(); }
        for (var i = undo.Count - 1; i >= 0; i--)
        {
            try { undo[i](); }
            catch { /* one service refusing must not keep the rest hooked */ }
        }
    }
}
```

- [ ] **Step 5: Run the tests.** Expected: PASS, 4 tests.
- [ ] **Step 6: Write the failing source fence** `tests/ModManager.Tests/Text/ViewModelUnhookTests.cs`:

```csharp
using System.Text.RegularExpressions;

namespace ModManager.Tests.Text;

/// <summary>A view model or window that hangs a handler on a singleton takes it back on dispose (L8a). Every such
/// subscription goes through Subscriptions, guarded, so a language switch leaves nothing hooked.</summary>
public class ViewModelUnhookTests
{
    // The singletons these files subscribe to, by the name each file holds them under.
    private const string Singletons = "_hints|_patchDay|appSettings|_appSettings|_check|feed|launcherService|_svc";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Theory]
    [InlineData("src/ModManager.App/ViewModels/MainViewModel.cs")]
    [InlineData("src/ModManager.App/ViewModels/LibraryViewModel.cs")]
    [InlineData("src/ModManager.App/MainWindow.xaml.cs")]
    public void Every_singleton_subscription_is_taken_back(string file)
    {
        var text = File.ReadAllText(Path.Combine(RepoRoot(), file));
        var subs = Regex.Matches(text, $@"\b(?<obj>{Singletons})\.(?<evt>[A-Z]\w*)\s*\+=\s*(?<rhs>[^;),]+)");
        var bad = new List<string>();
        foreach (Match m in subs)
        {
            var (obj, evt, rhs) = (m.Groups["obj"].Value, m.Groups["evt"].Value, m.Groups["rhs"].Value.Trim());
            if (rhs != "h") bad.Add($"{obj}.{evt} += {rhs} (subscribe through _hooks.Add)");
            else if (!text.Contains($"h => {obj}.{evt} -= h", StringComparison.Ordinal)) bad.Add($"{obj}.{evt} has no -= h");
        }
        Assert.Empty(bad);
        var adds = Regex.Matches(text, @"_hooks\.Add(<[^>]+>)?\(").Count;
        var guarded = Regex.Matches(text, @"_hooks\.Add(<[^>]+>)?\(\s*_hooks\.Guard").Count;
        Assert.Equal(adds, guarded);
        Assert.True(adds >= subs.Count);
    }
}
```

- [ ] **Step 7: Run it to see it fail.** Expected: FAIL on all three files (bare `+=` lambdas).
- [ ] **Step 8: The view models.** `MainViewModel` becomes `public sealed partial class MainViewModel : ObservableObject, IDisposable` with `private readonly Subscriptions _hooks = new();`. The constructor's three subscriptions become:

```csharp
        _hooks.Add(_hooks.Guard((_, _) => RefreshHint()), h => _hints.Changed += h, h => _hints.Changed -= h);
        ...
        _hooks.Add(_hooks.Guard<string, PatchDayRecord?>(OnPatchDayRestorePointSettled),
            h => _patchDay.RestorePointSettled += h, h => _patchDay.RestorePointSettled -= h);
        ...
        _hooks.Add(_hooks.Guard((_, _) => _dispatcherQueue?.TryEnqueue(() => { if (!_hooks.IsDisposed) OnThemeSavedElsewhere(); })),
            h => appSettings.ThemeSavedElsewhere += h, h => appSettings.ThemeSavedElsewhere -= h);
```

  `WirePluginFeed` has no caller today. Convert its `feed.PluginLoaded += (_, _) => { ... };` the same way (`_hooks.Add(_hooks.Guard((_, _) => { ... }), h => feed.PluginLoaded += h, h => feed.PluginLoaded -= h);`), so a future caller cannot leak. Add:

```csharp
    /// <summary>Take back every handler this view model hung on a singleton (L8a). Late callbacks land on nothing.</summary>
    public void Dispose() => _hooks.Dispose();
```

  `LibraryViewModel` becomes `IDisposable` the same way:

```csharp
        _hooks.Add(_hooks.Guard((_, _) => RefreshHint()), h => _hints.Changed += h, h => _hints.Changed -= h);
        ...
        // The check raises Changed on a worker thread; everything below touches bound state.
        _hooks.Add(_hooks.Guard((_, _) =>
        {
            if (_dispatcher is null) RefreshCheck();
            else _dispatcher.TryEnqueue(() => { if (!_hooks.IsDisposed) OnCheckChanged(); });
        }), h => _check.Changed += h, h => _check.Changed -= h);
```

```csharp
    /// <summary>Take back the singleton handlers and drop the window's handlers on this view model's own events (L8a).</summary>
    public void Dispose()
    {
        _hooks.Dispose();
        GameOpened = null;
        GameOpenedToAskPatchDay = null;
        GameOpenedToLaunch = null;
        AddGameRequested = null;
        UpdatesRequested = null;
        LibraryRefreshRequested = null;
        LibraryCheckReloadRequested = null;
    }
```

- [ ] **Step 9: One scope per window.** In `MainWindow.xaml.cs`, add the field `private readonly IServiceScope _scope = App.AppHost.Services.CreateScope();` (`using Microsoft.Extensions.DependencyInjection;` is already there for `GetRequiredService`). `:38` becomes `ViewModel = _scope.ServiceProvider.GetRequiredService<MainViewModel>();`, and `:77` becomes `_libraryVm = _scope.ServiceProvider.GetRequiredService<LibraryViewModel>();`. The scope owns both view models and disposes them with itself (Task 9 disposes it). The view models stay `AddTransient`.
- [ ] **Step 10: The window's own subscriptions.** Add `private readonly Services.Subscriptions _hooks = new();` to `MainWindow`. `:180` becomes `_hooks.Add(_hooks.Guard((_, _) => ApplyBackdrop(appSettings.Backdrop)), h => appSettings.BackdropChanged += h, h => appSettings.BackdropChanged -= h);`, `:185` the same for `CloseToTrayChanged` with `ApplyCloseToTray(appSettings.CloseToTray)`. Move the `RegistryChanged` subscription at the end of `OnFirstActivated` into a method:

```csharp
    // After load: wire registry-changed so Safe Clear / Restore cause the mod list to repaint.
    private void HookRegistryChanged()
    {
        var launcherService = App.AppHost.Services.GetRequiredService<Services.LauncherService>();
        _hooks.Add(_hooks.Guard(() => DispatcherQueue.TryEnqueue(async () => await ViewModel.RefreshAsync())),
            h => launcherService.RegistryChanged += h, h => launcherService.RegistryChanged -= h);
    }
```

  and call `HookRegistryChanged();` where the subscription was.
- [ ] **Step 11: Run the fence, build, run the suite.** Expected: `ViewModelUnhookTests` PASS (3), App 0 errors, suite 0 failed.
- [ ] **Step 12: Live check.** Start the Debug App. Open Settings, change the backdrop to Mica and back to Solid, tick close-to-tray and untick it. Expected: the backdrop and the tray icon follow each change, as on `master`. Close the App with `WindowPattern.Close()`.
- [ ] **Step 13: Commit.** `feat(l8a): view models take their handlers back on dispose, one scope per window`

### Task 9: The main window carries its state and retires

**Files:**
- Create: `src/ModManager.App/WindowState.cs`
- Modify: `src/ModManager.App/MainWindow.xaml.cs` (constructor `:34-196`, `ApplyCloseToTray` `:215`, `OnFirstActivated` `:285-378`, `HideLibraryForGame` `:543`, `ShowSettingsAsync` `:1569-1587`)
- Modify: `src/ModManager.App/MainWindow.xaml:793` (`AppStatusText` gets its `AutomationId`)
- Modify: `src/ModManager.App/App.xaml.cs:23`, `:161-223`
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs` (`ChipState`, `RestoreChips`, `RebuildStateChips` `:642-655`)
- Modify: `src/ModManager.App/ViewModels/LibraryViewModel.cs` (`Filters`, `RestoreFilters`)
- Modify: `src/ModManager.App/Services/Bloom.cs` (`Mark`, `DetachBefore`)
- Modify: `src/ModManager.App/Diagnostics/LayoutProbe.cs:55-58` (re-attach)
- Modify: `src/ModManager.App/LibraryView.xaml.cs`, `src/ModManager.App/Tools/ToolsPanel.xaml.cs` (`StopBindings`)

**Interfaces:**
- Produces: `enum ShellView { Library, Game, Updates }` and `sealed record WindowState(...)` (`ModManager.App`). On `MainWindow`: `MainWindow(WindowState? carried)`, `CaptureState()`, `ReleaseTray()`, `ReclaimTray()`, `Retire()`, `CloseForSwap()`, `ReopenSettings()`. On `App`: `SetMainWindow(Window)`. On `Bloom`: `Mark`, `DetachBefore(int)`.
- Consumes: Tasks 4, 6, 8.

- [ ] **Step 1: The record.** `src/ModManager.App/WindowState.cs`:

```csharp
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Library;

namespace ModManager.App;

/// <summary>Which surface the main window shows. The Nexus catalog counts as Game: it is built fresh on each open.</summary>
internal enum ShellView { Library, Game, Updates }

/// <summary>What a language switch carries from the old main window to the new one (L8a). In memory only, never written.</summary>
internal sealed record WindowState(
    Windows.Graphics.RectInt32 Bounds,
    bool Maximized,
    ShellView View,
    string ModFilterText,
    string LibrarySearch,
    string? SourceFilter,
    EngineTier? TierFilter,
    bool BanRiskOnly,
    string ActiveMode,
    bool LoadOrderMode,
    ModGrouping Grouping,
    string? ChipsGameId,
    string? ExpandedChip,
    IReadOnlyList<string> DismissedChips,
    bool SuppressOwnedToggleWarning,
    HeldText Status,
    HeldText CheckMessage,
    HeldText CheckUndoMessage,
    bool ReopenSettings);
```

  Check `EngineTier`'s namespace against `LibraryViewModel.cs:309` and fix the `using` if it differs.
- [ ] **Step 2: What the view models hand over and take back.** `MainViewModel`:

```csharp
    /// <summary>The strip's per-game choices, for a language switch to carry (L8a).</summary>
    internal (string? GameId, string? Expanded, IReadOnlyList<string> Dismissed) ChipState()
        => (_chipsGameId, ExpandedChip?.Id, [.. _dismissedChips]);

    private string? _carriedExpanded;

    /// <summary>Put back the carried dismissals and expansion, only for the game they were made on.</summary>
    internal void RestoreChips(string? gameId, IReadOnlyList<string> dismissed, string? expanded)
    {
        if (gameId is null || !string.Equals(gameId, _ctx?.Game.Id, StringComparison.Ordinal)) return;
        _chipsGameId = gameId;
        _dismissedChips.UnionWith(dismissed);
        _carriedExpanded = expanded;
        RebuildStateChips();
    }
```

  In `RebuildStateChips`, `var keepExpanded = sameGame ? ExpandedChip?.Id : null;` becomes:

```csharp
        // A carried expansion (a language switch) counts as the user's choice, once, and still yields to a worse chip.
        var keepExpanded = sameGame ? ExpandedChip?.Id ?? _carriedExpanded : null;
        _carriedExpanded = null;
```

  `LibraryViewModel`:

```csharp
    internal (string Search, string? Source, EngineTier? Tier, bool BanRiskOnly) Filters()
        => (SearchText, SourceFilter, TierFilter, BanRiskOnly);

    internal void RestoreFilters(string search, string? source, EngineTier? tier, bool banRiskOnly)
    {
        SourceFilter = source;
        TierFilter = tier;
        BanRiskOnly = banRiskOnly;
        SearchText = search;
    }
```

- [ ] **Step 3: Bloom.** Add to `Bloom`:

```csharp
    /// <summary>How many attachments exist. A window about to be replaced reads it before its successor attaches (L8a).</summary>
    public static int Mark => Attachments.Count;

    /// <summary>Drop the attachments made before <paramref name="mark"/>: their window is closing, and theme changes must
    /// stop reaching them. UI thread only, like every other member.</summary>
    public static void DetachBefore(int mark)
    {
        var n = Math.Min(mark, Attachments.Count);
        for (var i = 0; i < n; i++)
        {
            try { Attachments[i].Shadow.Dispose(); Attachments[i].Sprite.Dispose(); }
            catch { /* already gone with its compositor */ }
        }
        Attachments.RemoveRange(0, n);
    }
```

  Update the comment at `:28` ("never pruned") to say a language switch prunes the old window's attachments.
- [ ] **Step 4: Bindings.** Add `public void StopBindings() => Bindings?.StopTracking();` to `LibraryView.xaml.cs` and `ToolsPanel.xaml.cs`. If the build says `Bindings` does not exist for one of them (no page-level `x:Bind`), delete that one method: its templates bind to rows the control owns, and the call site in Step 7 drops with it.
- [ ] **Step 5: The constructor.** In `MainWindow.xaml.cs`:
  - Add the fields `private readonly WindowState? _carried;` and `private bool _swapping;`.
  - `public MainWindow()` becomes `public MainWindow() : this(null) { }`, and the body moves to `internal MainWindow(WindowState? carried)`. The body starts with `_carried = carried;` and is wrapped in `try { ... } catch { _hooks.Dispose(); _scope.Dispose(); throw; }`, so a constructor that fails takes back what it hooked.
  - Replace `if (System.IO.File.Exists(BundledIconPath)) AppWindow.SetIcon(BundledIconPath);` with `ApplyIcon();`:

```csharp
    // The window's icon: the user's avatar when there is one, else the bundled icon. At startup and after Settings.
    private void ApplyIcon()
    {
        var avatars = App.AppHost.Services.GetRequiredService<Services.AvatarService>();
        var iconPath = System.IO.File.Exists(avatars.AvatarIcoPath) ? avatars.AvatarIcoPath : BundledIconPath;
        if (System.IO.File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
    }
```

  `ShowSettingsAsync`'s `Changed` branch keeps `RefreshThemes` and `NotifyAppIconChanged` and calls `ApplyIcon()` in place of its four icon lines.
  - The `Closing` handler's first line becomes `if (_quitting || _swapping || _tray is not { IsAdded: true }) return;`. The `Closed` handler becomes `Closed += (_, _) => { if (!_swapping) ReleaseInstanceKey(); _tray?.Dispose(); _tray = null; };`. The key belongs to window 2 after a swap.
  - Before `Activated += OnFirstActivated;`, add `WireLibraryCheck();` and `if (carried is not null) ApplyBounds(carried);`:

```csharp
    // The library check runs on a singleton and asks whichever window is current. Assigned per window, so a language
    // switch hands both to the new one (L8a). Moved from App.RunLibraryCheckAsync.
    private void WireLibraryCheck()
    {
        var check = App.AppHost.Services.GetRequiredService<Services.LibraryCheckService>();
        var repair = App.AppHost.Services.GetRequiredService<Services.RegistrationRepairService>();
        check.OperationInProgress = () => ViewModel.IsBusy;
        // A moved game goes through Game setup's own save (refuses while busy, holds busy through the move,
        // reloads after), on the UI thread where that view model lives.
        check.MoveExecutor = (stored, proposed) =>
        {
            var done = new TaskCompletionSource<bool>();
            if (!DispatcherQueue.TryEnqueue(async () =>
                {
                    try { done.SetResult(await ViewModel.SaveRegistrationAsync(repair, stored, proposed, moveDataDir: true)); }
                    catch (Exception e) { done.SetException(e); }
                }))
                done.SetResult(false);
            return done.Task;
        };
    }

    // Before Activate, so the new window opens where the old one was and does not jump.
    private void ApplyBounds(WindowState s)
    {
        AppWindow.MoveAndResize(s.Bounds);
        if (s.Maximized && AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter p) p.Maximize();
    }
```

  In `App.RunLibraryCheckAsync`, delete the `OperationInProgress` and `MoveExecutor` assignments and the `repair` local. Keep `TryEnqueue(check.LoadRecent)`, the delay and `RunAsync`.
- [ ] **Step 6: Capture, release, retire.** Add to `MainWindow`:

```csharp
    /// <summary>What the new window needs to look like this one (L8a).</summary>
    internal WindowState CaptureState()
    {
        var pos = AppWindow.Position;
        var size = AppWindow.Size;
        var view = UpdatesHost.Visibility == Visibility.Visible ? ShellView.Updates
            : LibraryHost.Visibility == Visibility.Visible ? ShellView.Library
            : ShellView.Game;
        var chips = ViewModel.ChipState();
        var filters = _libraryVm.Filters();
        var check = _libraryVm.CheckMessages();
        return new WindowState(
            new Windows.Graphics.RectInt32(pos.X, pos.Y, size.Width, size.Height),
            AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Maximized },
            view, ViewModel.ModFilterText, filters.Search, filters.Source, filters.Tier, filters.BanRiskOnly,
            ViewModel.ActiveMode, ViewModel.IsLoadOrderMode, ViewModel.Grouping,
            chips.GameId, chips.Expanded, chips.Dismissed,
            _suppressOwnedToggleWarning, ViewModel.Status, check.Message, check.Undo,
            ReopenSettings: true);
    }

    /// <summary>Let go of the tray icon and the instance key before the new window is built, so it can claim both.</summary>
    internal void ReleaseTray()
    {
        _swapping = true;
        _tray?.Dispose();
        _tray = null;
        ReleaseInstanceKey();
    }

    /// <summary>The new window failed: this one stays, and takes its tray back.</summary>
    internal void ReclaimTray()
    {
        _swapping = false;
        ApplyCloseToTray(App.AppHost.Services.GetRequiredService<Services.AppSettingsService>().CloseToTray);
    }

    /// <summary>After the new window is built: close open popups, take back every handler, stop the bindings and
    /// dispose the view models (through the scope).</summary>
    internal void Retire()
    {
        _swapping = true;
        foreach (var popup in Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Content.XamlRoot))
            popup.IsOpen = false;
        _hooks.Dispose();
        Bindings.StopTracking();
        _libraryView.StopBindings();
        ToolsRow.StopBindings();
        _scope.Dispose();
    }

    /// <summary>Close for a swap: no hide to the tray, and the key stays with the new window.</summary>
    internal void CloseForSwap()
    {
        _swapping = true;
        Close();
    }

    /// <summary>Open Settings at the Language row. A failure is logged, never thrown into the dispatcher.</summary>
    internal async void ReopenSettings()
    {
        try { await ShowSettingsAsync(focusLanguage: true); }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
    }
```

  `ShowSettingsAsync` takes `bool focusLanguage = false` and passes it to the `SettingsDialog` constructor. Task 10 adds that parameter, so until then pass nothing and keep the parameter unused.
- [ ] **Step 7: The light attach path.** Split the game chrome out of `HideLibraryForGame`:

```csharp
    // The game view's chrome, with no load: the caller has loaded or will load.
    private void ShowGameChrome()
    {
        HideUpdates();
        LibraryHost.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        // In a game's mod view — surface the game-context title-bar controls (name, More, Play).
        GameTitleControls.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        LaunchSplitButton.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
    }

    private async void HideLibraryForGame()
    {
        ShowGameChrome();
        await ViewModel.LoadAsync();
    }
```

  `OnFirstActivated` takes the carried path after the probe line:

```csharp
#if DEBUG
        // L7: the layout harness's probe. Does nothing unless MMB_LAYOUT_PROBE names a folder. After a language
        // switch it answers from this window.
        Diagnostics.LayoutProbe.Start(this);
#endif
        if (_carried is { } carried) { await AttachCarriedAsync(carried); return; }
```

```csharp
    // A language switch built this window (L8a). The once-only startup (interrupted clear and restore, move recovery,
    // the Nexus legacy-key notice) already ran in the first window, so this only loads and puts the carried state back.
    private async Task AttachCarriedAsync(WindowState s)
    {
        try
        {
            await ViewModel.LoadAsync();
            ViewModel.SetGrouping(s.Grouping);
            await ViewModel.SetModeCommand.ExecuteAsync(s.ActiveMode);
            ViewModel.ModFilterText = s.ModFilterText;
            // An unapplied drag arrangement is not carried: load-order mode reopens on the saved order.
            if (s.LoadOrderMode) await ViewModel.EnterLoadOrderAsync();
            ViewModel.RestoreChips(s.ChipsGameId, s.DismissedChips, s.ExpandedChip);
            _suppressOwnedToggleWarning = s.SuppressOwnedToggleWarning;
            switch (s.View)
            {
                case ShellView.Game: ShowGameChrome(); break;
                case ShellView.Updates: ShowLibrary(); ShowUpdates(); break;
                default: ShowLibrary(); break;
            }
            _libraryVm.RestoreFilters(s.LibrarySearch, s.SourceFilter, s.TierFilter, s.BanRiskOnly);
            _libraryVm.RestoreCheckMessages(s.CheckMessage, s.CheckUndoMessage);
            // Last, so nothing above writes over it. A fixed line cannot be said again and is dropped.
            if (s.Status.Recompose() is { } status) ViewModel.ShowStatus(status);
        }
        catch (Exception e) { Services.AppDiagnostics.Log("language", e); } // not-prose: log category
        HookRegistryChanged();
        if (s.ReopenSettings) ReopenSettings();
    }
```

  `SetModeCommand` is the `IAsyncRelayCommand` the toolkit generates for `[RelayCommand] private Task SetMode(string mode)`.
- [ ] **Step 8: The statics.** In `App.xaml.cs`:

```csharp
    /// <summary>Point at the window a language switch built (L8a).</summary>
    internal static void SetMainWindow(Window window) => MainWindow = window;
```

  `OnLaunched`'s `Activated` handler reads the current window, not the first one:

```csharp
        Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().Activated += (_, _) =>
        {
            if (MainWindow is global::ModManager.App.MainWindow current)
                current.DispatcherQueue.TryEnqueue(current.ShowFromTray);
        };
```

  `_window` stays the first window: nothing reads it after `OnLaunched`. In `LayoutProbe.Start`, the first line becomes:

```csharp
        // A language switch built a new main window: answer from it with the same watcher (L8a).
        if (_watcher is not null) { _window = window; return; }
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (string.IsNullOrWhiteSpace(folder)) return;
```

- [ ] **Step 9: The status line's id.** In `MainWindow.xaml:793`, add `AutomationProperties.AutomationId="AppStatusText"` to the `AppStatusText` `TextBlock` (matching its `x:Name`).
- [ ] **Step 10: Build clean.** Delete `src/ModManager.App/obj` and `bin`, then build. Expected: 0 errors, 0 warnings. Run the suite. Expected: 0 failed, `ViewModelUnhookTests` included.
- [ ] **Step 11: Live check, first window only.** Start the Debug App. Expected: it opens on the library as before, `AppStatusText` is in the UIA tree with its text, the avatar icon shows if one is set, Refresh repaints the list, and the library check runs (its line or none, as on `master`). Close it with `WindowPattern.Close()`.
- [ ] **Step 12: Commit.** `feat(l8a): the main window captures, carries and retires its state`

### Task 10: The Language picker

**Files:**
- Modify: `src/ModManager.App/Services/AppSettingsService.cs` (`Language`, `SetLanguage`, a path constructor)
- Create: `tests/ModManager.App.NexusValidate.Tests/AppSettingsLanguageTests.cs`
- Modify: `src/ModManager.App/SettingsDialog.xaml` (after the backdrop panel, `:87-96`)
- Modify: `src/ModManager.App/SettingsDialog.xaml.cs` (fields `:62`, constructor `:737`, seeding `:780`)
- Modify: `src/ModManager.App/Strings/en-US/Resources.resw`
- Modify: `docs/l10n/{de-DE,ru-RU,zh-Hans}/app.json` and, through `generate`, their `Resources.resw`
- Modify: `docs/l10n/{de-DE,ru-RU,zh-Hans}/reviewed.json` (through `apply`)

**Interfaces:**
- Produces: `AppSettingsService.Language : string?`, `AppSettingsService.SetLanguage(string?)`, `internal AppSettingsService(string path)`. On `SettingsDialog`: constructor parameter `bool focusLanguage = false`, `LanguageChangeRequested : bool`, `RequestedLanguage : string?`, `LanguageBefore : string?`.
- New keys: `SettingsLanguageHeading.Text` ("Language"), `SettingsLanguage.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name` ("Language"), `Settings_LanguageFollowWindows` ("Follow Windows"), `Settings_LanguageBusy` ("626 is busy. Pick a language when it finishes.").
- New ids: `SettingsLanguage`, `SettingsLanguageBusy`, `SettingsLanguageItem.follow-windows`, `SettingsLanguageItem.<tag>`.

- [ ] **Step 1: Write the failing test** `tests/ModManager.App.NexusValidate.Tests/AppSettingsLanguageTests.cs`. It uses a temp file, never the real `%APPDATA%`:

```csharp
using ModManager.App.Services;

namespace ModManager.App.NexusValidate.Tests;

public class AppSettingsLanguageTests
{
    [Fact]
    public void Language_round_trips_as_camelCase_and_null_means_follow_windows()
    {
        var dir = Path.Combine(Path.GetTempPath(), "l8a-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "app-settings.json");
        try
        {
            File.WriteAllText(path, """{ "closeToTray": true }""");
            using (var svc = new AppSettingsService(path))
            {
                Assert.Null(svc.Language);
                svc.SetLanguage("de-DE");
            }
            var json = File.ReadAllText(path);
            Assert.Contains("\"language\"", json);
            Assert.DoesNotContain("\"Language\"", json);
            Assert.Contains("\"closeToTray\": true", json);

            using (var svc = new AppSettingsService(path))
            {
                Assert.Equal("de-DE", svc.Language);
                svc.SetLanguage(null);
            }
            Assert.Contains("\"language\": null", File.ReadAllText(path));
            using (var svc = new AppSettingsService(path)) Assert.Null(svc.Language);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
```

  If `WriteKey` writes the JSON without a space after the colon, assert on the text it does write: read one existing key line from the file first and copy its spacing.
- [ ] **Step 2: Run it to see it fail.** `dotnet test tests/ModManager.App.NexusValidate.Tests/ModManager.App.NexusValidate.Tests.csproj --filter FullyQualifiedName~AppSettingsLanguageTests`. Expected: build FAIL.
- [ ] **Step 3: Write the code.** In `AppSettingsService`, the public constructor becomes `public AppSettingsService() : this(DefaultPath) { }`, and its body moves to `internal AppSettingsService(string path)`, which starts `Path = path;` and also reads `_language = snapshot.Language;`. Add:

```csharp
    private string? _language;

    /// <summary>The UI language the person picked, or null to follow Windows (L8a). Read at startup by Program.</summary>
    public string? Language => _language;

    public void SetLanguage(string? tag)
    {
        if (string.Equals(_language, tag, StringComparison.Ordinal)) return;
        _language = tag;
        Save("language", tag is null ? null : JsonValue.Create(tag));
    }
```

  The `language` key's camelCase round-trip is in `AppSettingsFileTests` already; this test adds the service's half. Add `language` to the `AppSettingsService` line of `.claude/rules/camelcase-json-on-disk.md`: "written by L8a's picker (`AppSettingsLanguageTests`)".
- [ ] **Step 4: Run the test.** Expected: PASS.
- [ ] **Step 5: The English keys.** Add the four keys above to `src/ModManager.App/Strings/en-US/Resources.resw`, beside the other `Settings*` keys.
- [ ] **Step 6: The XAML.** After the backdrop `StackPanel`:

```xml
                <!-- Language (L8a). Hidden when the build lists one language. Applies at once: the window is
                     rebuilt in the new language and Settings reopens here. -->
                <StackPanel x:Name="LanguagePanel" Orientation="Vertical" Spacing="2" Margin="0,8,0,0">
                    <TextBlock x:Uid="SettingsLanguageHeading" FontWeight="SemiBold" FontSize="{StaticResource BodyFontSize}" Foreground="{StaticResource ThemeInkSoft}" />
                    <ComboBox x:Uid="SettingsLanguage" AutomationProperties.AutomationId="SettingsLanguage" x:Name="SettingsLanguage" SelectionChanged="OnLanguageChanged" />
                    <TextBlock x:Name="SettingsLanguageBusy" AutomationProperties.AutomationId="SettingsLanguageBusy" TextWrapping="Wrap" Visibility="Collapsed" Foreground="{StaticResource ThemeInkSoft}" />
                </StackPanel>
```

- [ ] **Step 7: The code-behind.** Add the fields and properties:

```csharp
    private bool _suppressLanguageChange = true; // ignore the SelectionChanged that seeding raises
    private IReadOnlyList<string> _languages = [];

    /// <summary>Set when a pick needs the window rebuilt. MainWindow reads it after Hide() (L8a hand-off).</summary>
    public bool LanguageChangeRequested { get; private set; }
    /// <summary>The picked setting: a tag, or null for Follow Windows.</summary>
    public string? RequestedLanguage { get; private set; }
    /// <summary>The setting before the pick, so a switch refused at the hand-off can put it back.</summary>
    public string? LanguageBefore { get; private set; }
```

  The constructor takes `bool focusLanguage = false` last. After the backdrop seeding (`_suppressBackdropChange = false;`), call `SeedLanguage(focusLanguage);`:

```csharp
    private void SeedLanguage(bool focus)
    {
        _languages = LanguageApply.Available();
        if (_languages.Count < 2) { LanguagePanel.Visibility = Visibility.Collapsed; return; }
        LanguageBefore = _appSettings.Language;

        var follow = new ComboBoxItem { Content = Loc.Get("Settings_LanguageFollowWindows"), Tag = "" };
        AutomationProperties.SetAutomationId(follow, "SettingsLanguageItem.follow-windows"); // not-prose: automation id
        SettingsLanguage.Items.Add(follow);
        foreach (var tag in _languages)
        {
            // Named in its own language, and marked as that language for a screen reader.
            var item = new ComboBoxItem { Content = UiLanguage.NativeName(tag), Tag = tag, Language = tag };
            AutomationProperties.SetAutomationId(item, "SettingsLanguageItem." + tag); // not-prose: automation id
            SettingsLanguage.Items.Add(item);
        }
        SelectLanguageItem(LanguageChange.PickerSelection(LanguageBefore, _languages));
        _suppressLanguageChange = false;

        ShowLanguageBusy();
        _vm.PropertyChanged += OnVmBusyChanged;
        Closed += (_, _) => _vm.PropertyChanged -= OnVmBusyChanged;
        if (focus)
            Opened += (_, _) =>
            {
                LanguagePanel.StartBringIntoView();
                SettingsLanguage.Focus(FocusState.Programmatic);
            };
    }

    private void OnVmBusyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsBusy)) DispatcherQueue.TryEnqueue(ShowLanguageBusy);
    }

    private void SelectLanguageItem(string tag)
    {
        _suppressLanguageChange = true;
        SettingsLanguage.SelectedItem = SettingsLanguage.Items.OfType<ComboBoxItem>()
            .First(i => string.Equals((string)i.Tag, tag, StringComparison.Ordinal));
        _suppressLanguageChange = false;
    }

    // A dialog or an operation awaiting a delegate holds this window's XamlRoot, so a swap mid-operation would strand
    // it. The picker waits, and says why.
    private void ShowLanguageBusy()
    {
        var busy = _vm.IsBusy;
        SettingsLanguage.IsEnabled = !busy;
        SettingsLanguageBusy.Text = busy ? Loc.Get("Settings_LanguageBusy") : "";
        SettingsLanguageBusy.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageChange) return;
        if (SettingsLanguage.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        string? setting = tag.Length == 0 ? null : tag;
        var decision = LanguageChange.Decide(setting, CultureInfo.CurrentUICulture.Name, _vm.IsBusy,
            LanguageApply.WindowsLanguages(), _languages);
        switch (decision.Kind)
        {
            case LanguageChangeKind.Busy:
                SelectLanguageItem(LanguageChange.PickerSelection(LanguageBefore, _languages));
                ShowLanguageBusy();
                return;
            case LanguageChangeKind.WriteOnly:
                _appSettings.SetLanguage(setting);
                LanguageBefore = setting;
                return;
            default:
                _appSettings.SetLanguage(setting);
                RequestedLanguage = setting;
                LanguageChangeRequested = true;
                Hide();
                return;
        }
    }
```

  Add the `using`s the file lacks: `System.Globalization`, `Microsoft.UI.Xaml.Automation`, `ModManager.App.Services`, `ModManager.Core.Text`.
- [ ] **Step 8: Build clean and run the fences.** Delete `obj/` and `bin`, build, then `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~Fence|FullyQualifiedName~SettingsHasNoEnglish|FullyQualifiedName~AppLocKeys|FullyQualifiedName~XUidKeyProperty"`. Expected: fences 1, 2, 7, 9, `AppLocKeysTests` and `SettingsHasNoEnglishTests` PASS. Fences 3 and 8 FAIL: the four keys have no de-DE, ru-RU or zh-Hans translation yet.
- [ ] **Step 9: Translate.** For each culture `<c>` in de-DE, ru-RU, zh-Hans:
  - `dotnet run --project tools/L10n/L10n.csproj -c Release --artifacts-path bin/art-tool -- todo --culture <c> --surface Settings --out dist/l10n/work/<c>-l8a.json`. Expected: 4 items, the four keys.
  - Translate the four `text` fields following `docs/l10n/worker-brief.md`, `docs/l10n/glossary.json` and `docs/l10n/voice.md`. "Windows" and "626" stay as written (fence 6). The language names in the picker are not keys and are not translated.
  - `dotnet run --project tools/L10n/L10n.csproj -c Release --artifacts-path bin/art-tool -- merge --culture <c> --in dist/l10n/work/<c>-l8a.json`, then `dotnet run --project tools/L10n/L10n.csproj -c Release --artifacts-path bin/art-tool -- generate --culture <c>`.
- [ ] **Step 10: Independent review.** `dotnet run --project tools/L10n/L10n.csproj -c Release --artifacts-path bin/art-tool -- export --culture <c>` for each culture. Expected: 4 fields each. Stop and report: the controller dispatches one independent reviewer (implementers cannot dispatch) with the three export files and `docs/l10n/review-rules.md`. It writes one verdict file per culture to `dist/l10n/work/<c>-l8a-verdicts.json` in this shape: `{ "sourceCommit": "l8a", "results": [ { "language": "de", "field": "app:<Key>", "verdict": "approve", "issues": [] } ], "summary": { "de": "..." } }`. Fix any rejected field through `merge` and `generate`, and review it again. Then `dotnet run --project tools/L10n/L10n.csproj -c Release --artifacts-path bin/art-tool -- apply --culture <c> --verdicts <file> --write`. Expected: `export` then writes 0 fields for each culture.
- [ ] **Step 11: Run the suite.** Expected: 0 failed. Fences 3 and 8 PASS.
- [ ] **Step 12: Live check in English.** Start the Debug App and open Settings. Expected: `SettingsLanguage` lists Follow Windows, English, Deutsch, Русский, 简体中文 (`Get-ItemsInOrder`), and its selection (`Get-Selection`) is Follow Windows, or the language set in `app-settings.json`. Do not pick a language yet (Task 11 wires the hand-off). Close Settings through the probe's `close` action, and close the App with `WindowPattern.Close()`.
- [ ] **Step 13: Commit.** `feat(l8a): the Language picker in Settings, translated`

### Task 11: The switch, end to end

**Files:**
- Create: `src/ModManager.App/Services/LanguageSwitch.cs`
- Modify: `src/ModManager.App/MainWindow.xaml.cs` (`ShowSettingsAsync`, after the `RestoreHappened` line)
- Modify: `src/ModManager.App/Diagnostics/LayoutProbe.cs:48`, `:104-110` (the `status` action)
- Create: `scripts/language-switch-lib.ps1`
- Create: `scripts/smoke-language-switch.ps1`

**Interfaces:**
- Produces: `LanguageSwitch.Run(MainWindow old, string? setting, string? previousSetting)`. The probe action `{ "action": "status" }`. The script `pwsh scripts/smoke-language-switch.ps1 -Exe <Debug exe> -Out <folder>`; exit 0 pass, 1 fail, 2 refused to start.
- Consumes: Tasks 1, 2, 6, 9, 10.

- [ ] **Step 1: `LanguageSwitch.cs`:**

```csharp
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using ModManager.App.Text;
using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Switch the language live (L8a): apply it, build a new main window in it with the old window's state, then
/// close the old window. Synchronous on purpose: post it with DispatcherQueue.TryEnqueue and never await inside it. The
/// cultures ride an AsyncLocal, so a culture set inside an async method is undone when the method yields.</summary>
internal static class LanguageSwitch
{
    public static void Run(MainWindow old, string? setting, string? previousSetting)
    {
        var appSettings = App.AppHost.Services.GetRequiredService<AppSettingsService>();
        var before = CultureInfo.CurrentUICulture.Name;
        var decision = LanguageChange.Decide(setting, before, old.ViewModel.IsBusy,
            LanguageApply.WindowsLanguages(), LanguageApply.Available());
        if (decision.Kind != LanguageChangeKind.Switch)
        {
            // 626 turned busy between the pick and this hand-off: put the setting back, so the disk says what the
            // screen shows, and reopen Settings with its busy line.
            if (decision.Kind == LanguageChangeKind.Busy) appSettings.SetLanguage(previousSetting);
            old.ReopenSettings();
            return;
        }

        LanguageApply.Apply(decision.Tag);
        Loc.Reset();
        var state = old.CaptureState();
        var bloomMark = Bloom.Mark;
        old.ReleaseTray();

        MainWindow fresh;
        try { fresh = new MainWindow(state); }
        catch (Exception e)
        {
            // The old window stays, whole and in its own language. The setting stays written: the next launch applies it.
            AppDiagnostics.Log("language", e); // not-prose: log category
            try { LanguageApply.Apply(before); Loc.Reset(); old.ReclaimTray(); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            return;
        }

        try
        {
            old.Retire();
            Bloom.DetachBefore(bloomMark);
        }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category

        try
        {
            App.SetMainWindow(fresh);
            fresh.Activate();
        }
        catch (Exception e)
        {
            // Never close the last window that could show: WinUI exits when the last window closes.
            AppDiagnostics.Log("language", e); // not-prose: log category
            App.SetMainWindow(old);
            return;
        }

        try { old.CloseForSwap(); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
    }
}
```

- [ ] **Step 2: The hand-off.** In `ShowSettingsAsync`, after `if (dialog.RestoreHappened) await ViewModel.RefreshAsync();`:

```csharp
        // L8a: a language pick. Settings has hidden, so no dialog is open on this window. Posted, never awaited: the
        // switch runs to its end on the UI thread with no await, so the culture it applies stays applied.
        if (dialog.LanguageChangeRequested)
        {
            var requested = dialog.RequestedLanguage;
            var previous = dialog.LanguageBefore;
            DispatcherQueue.TryEnqueue(() => Services.LanguageSwitch.Run(this, requested, previous));
            return;
        }
```

- [ ] **Step 3: The probe's status action.** In `LayoutProbe`, beside `CloseAction`, add `private const string StatusAction = "status"; // not-prose: developer diagnostics`. In `Run`, at the top of the `if (req?.Action is { } action)` block:

```csharp
                // L8a: a status line composed from the table, so the switch check can read it in the new language.
                if (string.Equals(action, StatusAction, StringComparison.Ordinal))
                {
                    if (_window is MainWindow main) main.ViewModel.SetStatus(() => Text.Loc.Format("MainVm_EnabledCount", 9001, 9002));
                    AppendLog(string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:O} status: set")); // not-prose: developer diagnostics
                    return;
                }
```

- [ ] **Step 4: Build clean and run the suite.** Expected: 0 errors, 0 failed.
- [ ] **Step 5: The helper library** `scripts/language-switch-lib.ps1`:

```powershell
# L8a: helpers for driving and checking a live language switch. Dot-source after uia-lib.ps1.

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class L8aTrayWindows
{
    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    public static int Count(int pid, string className)
    {
        var n = 0;
        EnumWindows((h, l) =>
        {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == (uint)pid)
            {
                var sb = new StringBuilder(256);
                GetClassName(h, sb, 256);
                if (sb.ToString() == className) n++;
            }
            return true;
        }, IntPtr.Zero);
        return n;
    }
}
'@

$script:SettingsPath = Join-Path $env:APPDATA 'ModManagerBuilder\app-settings.json'

function Get-TrayWindowCount([int]$ProcessId) {
    # TrayIcon makes one hidden top-level window of this class per icon (src/ModManager.App/Services/TrayIcon.cs).
    [L8aTrayWindows]::Count($ProcessId, 'ModManager.App.TrayIcon')
}

function Get-ReswValue([string]$Culture, [string]$Key) {
    $file = Join-Path $PSScriptRoot "..\src\ModManager.App\Strings\$Culture\Resources.resw"
    $node = ([xml](Get-Content -LiteralPath $file -Raw -Encoding UTF8)).root.data | Where-Object { $_.name -eq $Key }
    if (-not $node) { throw "no key $Key in $Culture" }
    return [string]$node.value
}

function Save-SettingsFile([string]$To) {
    if (Test-Path -LiteralPath $script:SettingsPath) { Copy-Item -LiteralPath $script:SettingsPath -Destination $To -Force; return $true }
    return $false
}

function Restore-SettingsFile([string]$From, [bool]$Existed) {
    # Put the person's settings back as they were: the run changed language and closeToTray. Temp then move.
    if ($Existed) {
        $tmp = "$($script:SettingsPath).l8a-tmp"
        Copy-Item -LiteralPath $From -Destination $tmp -Force
        Move-Item -LiteralPath $tmp -Destination $script:SettingsPath -Force
    }
    elseif (Test-Path -LiteralPath $script:SettingsPath) { Remove-Item -LiteralPath $script:SettingsPath -Force }
}

function Send-ProbeAction([string]$ProbeFolder, [string]$Action) {
    $tmp = Join-Path $ProbeFolder 'request.tmp'
    [System.IO.File]::WriteAllText($tmp, "{ `"action`": `"$Action`" }", (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -LiteralPath $tmp -Destination (Join-Path $ProbeFolder 'request.json') -Force
}

function Wait-For([scriptblock]$Test, [int]$TimeoutSec = 20) {
    $end = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $end) { $v = & $Test; if ($v) { return $v }; Start-Sleep -Milliseconds 300 }
    return $null
}

function Open-Settings($Root) {
    Invoke-Node (Find-ById (Get-Tree $Root) 'SettingsButton')
    if (-not (Wait-For { Test-ModalOpen -Root $Root })) { throw 'Settings did not open' }
}

function Select-Language($Root, [string]$Tag) {
    $box = Wait-For { Find-ById (Get-Tree $Root) 'SettingsLanguage' }
    if (-not $box) { throw 'SettingsLanguage not found' }
    Expand-Node $box; Wait-Idle 800
    $p = $box.GetCurrentPattern([System.Windows.Automation.ItemContainerPattern]::Pattern)
    $item = $p.FindItemByProperty($null, [System.Windows.Automation.AutomationElement]::AutomationIdProperty, "SettingsLanguageItem.$Tag")
    if (-not $item) { throw "no language item $Tag" }
    Select-Realized $item
}

function Switch-Language($Process, $Root, [string]$Tag) {
    # Pick through the picker, then wait for the new window: a new handle, and Settings reopened on it.
    $old = $Process.MainWindowHandle
    Select-Language $Root $Tag
    $hwnd = Wait-For { $Process.Refresh(); if ($Process.MainWindowHandle -ne 0 -and $Process.MainWindowHandle -ne $old) { $Process.MainWindowHandle } } 30
    if (-not $hwnd) { throw "no new window after picking $Tag" }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    if (-not (Wait-For { Test-ModalOpen -Root $root } 20)) { throw "Settings did not reopen after picking $Tag" }
    return $root
}
```

- [ ] **Step 6: The smoke script** `scripts/smoke-language-switch.ps1`. It writes a fresh en-US and de-DE walk, then one run that switches en-US to de-DE to en-US with close-to-tray on:

```powershell
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Out
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/uia-lib.ps1"
. "$PSScriptRoot/language-switch-lib.ps1"

if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'Close 626 first.'; exit 2 }
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$failures = [System.Collections.Generic.List[string]]::new()
function Check([string]$Name, [bool]$Ok) { if ($Ok) { Write-Host "PASS $Name" } else { Write-Host "FAIL $Name"; $failures.Add($Name) } }

$backup = Join-Path $Out 'app-settings.backup.json'
$existed = Save-SettingsFile $backup

function Start-App([string]$Culture) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $Exe
    $psi.UseShellExecute = $false
    $psi.WorkingDirectory = Split-Path -Parent $Exe
    if ($Culture) { $psi.Environment['MMB_UI_LANGUAGE'] = $Culture }
    $psi.Environment['MMB_LAYOUT_PROBE'] = $Out
    $p = [System.Diagnostics.Process]::Start($psi)
    $hwnd = Wait-For { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { $p.MainWindowHandle } } 60
    if (-not $hwnd) { throw 'the App showed no window' }
    $root = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr]$hwnd)
    [void](Wait-For { Find-ById (Get-Tree $root) 'LibrarySearchBox' } 40)
    [void](Wait-Ready $root)
    return @{ Process = $p; Root = $root }
}

function Close-App($App) {
    if (Test-ModalOpen -Root $App.Root) { Send-ProbeAction $Out 'close'; [void](Wait-For { -not (Test-ModalOpen -Root $App.Root) } 10) }
    $App.Root.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    if (-not $App.Process.WaitForExit(30000)) { throw "the App (pid $($App.Process.Id)) did not exit; close it by hand" }
}

function Walk([string]$Name, $Root) {
    # The status line is the one line allowed to differ: record what it read, so the compare can drop it from each side.
    $status = Get-Text (Find-ById (Get-Tree $Root) 'AppStatusText')
    [System.IO.File]::WriteAllText((Join-Path $Out "$Name-status.txt"), [string]$status, (New-Object System.Text.UTF8Encoding($false)))
    foreach ($s in 'MainWindow', 'LibraryView') {
        & pwsh -NoProfile -File "$PSScriptRoot/walk-surface-text.ps1" -Surface $s -Out (Join-Path $Out "$Name-$s.txt")
    }
}

function Read-Walk([string]$Name, [string]$Surface) {
    $status = Get-Content -LiteralPath (Join-Path $Out "$Name-status.txt") -Raw
    Get-Content (Join-Path $Out "$Name-$Surface.txt") | Where-Object { -not $status -or $_ -notlike "*$status*" }
}

function Same-Walk([string]$A, [string]$B) {
    foreach ($s in 'MainWindow', 'LibraryView') {
        if (Compare-Object @(Read-Walk $A $s) @(Read-Walk $B $s)) { return $false }
    }
    return $true
}

try {
    foreach ($c in 'de-DE', 'en-US') { $app = Start-App $c; Walk "fresh-$c" $app.Root; Close-App $app }

    $app = Start-App 'en-US'
    $pid0 = $app.Process.Id
    Open-Settings $app.Root
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    if ((Get-ToggleState $tray) -ne 'On') { Set-Toggle $tray }
    Check 'one tray icon before the switch' ((Wait-For { (Get-TrayWindowCount $pid0) -eq 1 } 5) -eq $true)
    Send-ProbeAction $Out 'close'; [void](Wait-For { -not (Test-ModalOpen -Root $app.Root) } 10)

    Send-ProbeAction $Out 'status'
    $enStatus = [string]::Format((Get-ReswValue 'en-US' 'MainVm_EnabledCount'), 9001, 9002)
    Check 'status set in English' ([bool](Wait-For { (Get-Text (Find-ById (Get-Tree $app.Root) 'AppStatusText')) -eq $enStatus } 10))
    $bounds = $app.Root.Current.BoundingRectangle

    Open-Settings $app.Root
    $app.Root = Switch-Language $app.Process $app.Root 'de-DE'
    $deStatus = [string]::Format((Get-ReswValue 'de-DE' 'MainVm_EnabledCount'), 9001, 9002)
    Check 'one process after the switch' (@(Get-Process ModManager.App).Count -eq 1)
    Check 'one tray icon after the switch' ((Get-TrayWindowCount $pid0) -eq 1)
    $nb = $app.Root.Current.BoundingRectangle
    Check 'bounds kept' ([math]::Abs($nb.X - $bounds.X) -le 1 -and [math]::Abs($nb.Y - $bounds.Y) -le 1 -and
                         [math]::Abs($nb.Width - $bounds.Width) -le 1 -and [math]::Abs($nb.Height - $bounds.Height) -le 1)
    Check 'Settings reads German' ((Find-ById (Get-Tree $app.Root) 'SettingsLanguage').Current.Name -eq
        (Get-ReswValue 'de-DE' 'SettingsLanguage.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'))

    # Close-to-tray off then on, on the new window: no second icon (a CloseToTrayChanged handler left on window 1 would add one).
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    Set-Toggle $tray; Check 'no tray icon with close-to-tray off' ([bool](Wait-For { (Get-TrayWindowCount $pid0) -eq 0 } 5))
    Set-Toggle $tray; Check 'one tray icon with close-to-tray on again' ([bool](Wait-For { (Get-TrayWindowCount $pid0) -eq 1 } 5))
    Send-ProbeAction $Out 'close'; [void](Wait-For { -not (Test-ModalOpen -Root $app.Root) } 10)
    Check 'the status line reads German' ((Get-Text (Find-ById (Get-Tree $app.Root) 'AppStatusText')) -eq $deStatus)

    # A second launch finds the running instance through the key window 2 holds.
    $second = Start-Process -FilePath $Exe -PassThru
    Check 'a second launch exits' ($second.WaitForExit(15000))
    Check 'one process after a second launch' (@(Get-Process ModManager.App).Count -eq 1)

    Walk 'switched-de-DE' $app.Root
    Check 'German walks match a fresh German launch' (Same-Walk 'fresh-de-DE' 'switched-de-DE')

    Open-Settings $app.Root
    $app.Root = Switch-Language $app.Process $app.Root 'en-US'
    $tray = Find-ById (Get-Tree $app.Root) 'CloseToTrayCheck'
    if ((Get-ToggleState $tray) -eq 'On') { Set-Toggle $tray }   # off, so WindowPattern.Close() closes rather than hides
    Send-ProbeAction $Out 'close'; [void](Wait-For { -not (Test-ModalOpen -Root $app.Root) } 10)
    Walk 'switched-en-US' $app.Root
    Check 'English walks match a fresh English launch' (Same-Walk 'fresh-en-US' 'switched-en-US')
    Close-App $app
}
catch { $failures.Add("stopped: $($_.Exception.Message)"); Write-Host "FAIL stopped: $($_.Exception.Message)" }
finally {
    if (@(Get-Process ModManager.App -ErrorAction SilentlyContinue).Count -eq 0) { Restore-SettingsFile $backup $existed }
    else { Write-Host "The App is still running; settings not restored. Backup: $backup" }
}
if ($failures.Count -gt 0) { exit 1 }
Write-Host 'OK'; exit 0
```

  Check the toggle state's printed form (`Get-ToggleState` returns the `ToggleState` enum; compare with `'On'`) on the first run, and the walk files' names from `walk-surface-text.ps1 -Out`.
- [ ] **Step 7: Run it.** Build Debug with `-p:Version=0.31.0`, then `pwsh scripts/smoke-language-switch.ps1 -Exe <Debug exe> -Out <workspace>/l8a-smoke`. Expected: exit 0, every line PASS, `app-settings.json` byte-identical to the backup afterwards (`Get-FileHash` on both).
- [ ] **Step 8: Fix what fails.** A failure is a bug in Tasks 6 to 11: fix it with a test where one can be headless, rebuild clean, rerun. Two failures to read for first:
  - The status line or the chips read English after the switch: the culture did not stay applied on the UI thread. Check that `Run` is posted and has no `await`, and that `LanguageApply.Apply` runs inside it.
  - Two tray icons: a `CloseToTrayChanged` handler survived on window 1. Check `_hooks` in `MainWindow`.
- [ ] **Step 9: A Refresh after the switch.** With the App in de-DE, open a game and invoke the Refresh button by its id. Expected: the status line after the refresh reads German (a worker thread reads the process default culture, which `Apply` set).
- [ ] **Step 10: Commit.** `feat(l8a): switch the language live`

### Task 12: The layout lane switches

**Files:**
- Modify: `scripts/measure-layout.ps1` (parameters `:52-61`, the per-culture loop `:421-509`)

**Interfaces:**
- Produces: `pwsh scripts/measure-layout.ps1 -SwitchFrom <culture> [-ParityWith <folder>] -Out <folder>`. One App process starts in `-SwitchFrom`, then each culture in `-Cultures` is reached through the picker and measured. `-ParityWith` compares each report's findings with a launch-per-culture run. Exit codes as before.
- Consumes: `language-switch-lib.ps1` (Task 11).

- [ ] **Step 1: Split the loop.** Move the body that measures one culture in a running App (from `$scale = ...` to the end of the `foreach ($size ...)` loop) into `function Measure-Culture($Root, [IntPtr]$Hwnd, [string]$Culture, [string]$CultureDir)`. The launch-per-culture path calls it, and behaves as before. Rerun `-Cultures en-US -Sizes 1280x800` and compare the report with the last L7 run's. Expected: same findings.
- [ ] **Step 2: Add the switch path.** Parameters `[string]$SwitchFrom` and `[string]$ParityWith`. When `$SwitchFrom` is set:
  - Dot-source `language-switch-lib.ps1` and save the settings file (`Save-SettingsFile`).
  - Start the App once with `MMB_UI_LANGUAGE = $SwitchFrom` and the probe folder.
  - For each culture in `$Cultures`: if it is not the running culture, `Open-Settings`, `Switch-Language`, then close Settings through the probe's `close` action. Clear `<Out>/<culture>/` and call `Measure-Culture` with the new root and handle.
  - The probe names each report folder after the UI thread's culture. A report under the old culture's folder means the culture did not stay applied: fail the run with "culture <c> did not take after the switch".
  - In the `finally`: close any modal through the probe, `WindowPattern.Close()` the App, wait for it to exit, then `Restore-SettingsFile`.
- [ ] **Step 3: Parity.** When `$ParityWith` is set, for each `<culture>/<surface>.<size>.json` under `$Out`, read the same file under `$ParityWith`. Compare the sets of `kind` plus `id` over `findings`. Print each difference as `parity <culture> <surface> <size>: only after switch <kind> <id>` or `only after launch ...`, and count each as a failure.
- [ ] **Step 4: Run it.** First `pwsh scripts/measure-layout.ps1 -Out <workspace>/l8a-launch`, then `pwsh scripts/measure-layout.ps1 -SwitchFrom en-US -Cultures de-DE,ru-RU,zh-Hans,en-US -ParityWith <workspace>/l8a-launch -Out <workspace>/l8a-switch`. Expected: both exit 0, and no `parity` line. A difference is a culture or a rebuilt surface that did not follow the switch: fix it in the App and rerun.
- [ ] **Step 5: Commit.** `feat(l8a): the layout lane measures after a live switch`

### Task 13: Docs and the record

- [ ] **Step 1:** Create `.claude/rules/language-switch.md` and force-add it (`git add -f`). It says:
  - A status line goes through `SetStatus(() => ...)`. The composer captures locals, never a field or the view model. An opaque line is `ShowFixedStatus(x); // fixed: <why>`. `StatusLineFenceTests` holds all three.
  - A sentence a surface keeps showing is a `HeldText`, carried in `WindowState` and recomposed by the new window.
  - A singleton subscription goes through `Subscriptions` (`_hooks.Add(_hooks.Guard(...), h => X.E += h, h => X.E -= h)`). `ViewModelUnhookTests` holds it.
  - Anything per-window that a singleton or a static holds (`App.MainWindow`, `LibraryCheckService.OperationInProgress` and `MoveExecutor`, the probe) is assigned by the window, not by `App.OnLaunched`.
  - The switch is synchronous and posted (the `AsyncLocal` reason), and the order is fixed: apply, capture, release the tray, build, retire, activate, close.
  - How to run the smoke script and the switching lane.
- [ ] **Step 2:** `.claude/rules/automation-ids.md`: add the new ids (`SettingsLanguage`, `SettingsLanguageBusy`, `SettingsLanguageItem.follow-windows`, `SettingsLanguageItem.<tag>`, `AppStatusText`) and say which ones the Task 11 smoke walked live.
- [ ] **Step 3:** `.claude/rules/app-text.md`: one line pointing at `language-switch.md` for status lines. `.claude/rules/core-text.md`: one line saying a message shown from a keyed exception goes through `CoreTextLog.Shown`, and that `LibraryFinding` is the reference for a Core record composed when read.
- [ ] **Step 4:** `docs/smoke-tests/pending.md`: an entry "Switch the language live (L8a)" with both commands and the expected exit 0, plus the manual checks the script cannot make: the window does not visibly jump, and the screen reader announces each language name in its own language.
- [ ] **Step 5:** `docs/roadmap.md`: mark L8a done with one line (what landed, and the known limits: scroll position, an unapplied drag arrangement and the restore size of a maximized window are not carried; disk-derived blocker sentences stay in the pass's language until the next check).
- [ ] **Step 6:** Release suite: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path <scratch>/rel-suite > <workspace>/final-suite.txt`. Expected: 0 failed. `dotnet test tests/ModManager.App.NexusValidate.Tests/ModManager.App.NexusValidate.Tests.csproj`. Expected: 0 failed. Clean Debug App build with `-p:Version=0.31.0`. Expected: 0 errors. A Release App build: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0 -c Release`. Expected: 0 errors, and `LanguageApply.Available()` returns `Shipped`, so the picker is hidden in Release (one language).
- [ ] **Step 7: Commit.** `docs(l8a): language switch rule, ids, smoke entry and roadmap`
- [ ] **Step 8:** Log one decision to the 626Labs Dashboard (`manage_decisions` action `log`, the bound project id): the live switch swaps the window rather than refreshing it in place, the switch is synchronous because the cultures ride an `AsyncLocal`, and keyed exceptions and library findings now compose when shown.

---

## Self-review

- **Spec coverage.** Picker (Task 10), list and native names (Task 1), busy gate (Tasks 1, 10, 11), `SetLanguage` (Task 10), the seven switch steps (Tasks 1, 2, 9, 11), failure handling (Task 11), view models dispose (Task 8), grouping id (Task 4), held messages: status line (Tasks 6, 7), library messages (Tasks 6, 9), findings (Task 5), tray tooltip (rebuilt by the new window's `ApplyCloseToTray` after `Loc.Reset`, Task 11). Testing: Core (Tasks 1, 3, 4, 5), App headless (Tasks 2, 6, 7, 8, 10), live (Task 11), lane (Task 12). Out of scope stays out: `Shipped` is unchanged and the Release build hides the picker.
- **Type consistency.** `WindowState` fields match `CaptureState` and `AttachCarriedAsync` in order and type. `HeldText` members match their use in Tasks 6, 7, 9 and 11. `LanguageChangeDecision(Kind, Tag)` matches Tasks 1, 10 and 11. `LibraryCheckNotice(Fix, GameName, Finding)` matches Task 5's two call sites.
- **Review Focus.** Each item names its pinning test and the task that owns it.
