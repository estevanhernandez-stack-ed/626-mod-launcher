# Onboarding (teach in place) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** First-run guidance that lives in the real UI (one hint slot per surface, dismissible for good) plus a six-page guide in `docs/guide/` with `GETTING-STARTED.md` rewritten Store-first as its index.

**Architecture:** Hint copy, ids, the picker and the guide URLs are pure Core (`FirstRunHints.cs`); dismissal state is one camelCase key in `app-settings.json`, read and written by a Core `HintsSeenFile` over `AppSettingsFile.WriteKey`. The App adds one `HintBar` control used in two slots (Library, main window), a Help menu item, an empty-list guide link and a Settings reset button. The docs are plain markdown, guarded by a test that every in-app link resolves to a real file.

**Tech Stack:** .NET 10, C#, WinUI 3, xUnit, System.Text.Json (`JsonNode`).

**Spec:** `docs/superpowers/specs/2026-12-07-onboarding-design.md`

## Global Constraints

- Never a tour, a modal, or anything that blocks the window. Every hint can be dismissed and brought back.
- One hint slot per surface; at most one hint visible per slot. Never place a hint inside a row template.
- Hint ids, exactly: `library-found-games`, `ban-risk`, `loader`, `first-enable`.
- Main-window priority: `ban-risk`, then `loader`, then `first-enable`.
- Persisted key: `hintsSeen` (JSON array of strings) in `app-settings.json`, written only through `AppSettingsFile.WriteKey`. Unknown ids are kept. Missing or malformed reads as empty.
- `GuideLinks.Base` = `https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/`; `GuideLinks.Index` = `https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/GETTING-STARTED.md`.
- No WinUI / WinRT types in `src/ModManager.Core/` (`CorePurityTests`).
- Automation ids ship in the same commit as their controls; ids go on `TextBlock`s and buttons, never on panels.
- Copy: second person, sentence case, periods at the end of microcopy, no corporate speak, no emoji.
- Never run bare `dotnet test` / `dotnet build` at the repo root. Core: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. App: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`.
- After any XAML edit, stop the app and delete `src/ModManager.App/obj` and `bin` before building (stale codegen crashes at `Connect()`).

## Review Focus

1. A hint dismissed in one window while a second window (or the agent's `apply_theme`) writes another settings key: both keys must survive. Pinned in Task 2 (`Dismiss_keeps_every_other_setting`).
2. A `hintsSeen` value written by a newer build with ids this build does not know: dismissing a known id must not drop them. Pinned in Task 2 (`Dismiss_keeps_ids_this_build_does_not_know`).
3. A ban-risk game whose loader is also listed and a mod was just enabled: only the ban-risk hint shows, and after it is dismissed the loader hint shows next, never two at once. Pinned in Task 1 (`Dismissing_the_lead_hint_reveals_the_next_one_only`).
4. A user who adds a game without ever pressing "Got it" on the Library hint: it must not keep explaining what they already did. Pinned in Task 1 (`Library_hint_clears_itself_once_a_game_is_managed`).
5. A guide page renamed or deleted in a later PR: the app must not ship a link to a 404. Pinned in Task 4 (`Every_guide_link_resolves_to_a_file_in_the_repo`).

---

### Task 1: Core hint catalogue, picker and guide links

**Files:**
- Create: `src/ModManager.Core/FirstRunHints.cs`
- Test: `tests/ModManager.Tests/FirstRunHintsTests.cs`

**Interfaces:**
- Produces:
  - `public static class HintIds { const string LibraryFoundGames = "library-found-games", BanRisk = "ban-risk", Loader = "loader", FirstEnable = "first-enable"; }`
  - `public sealed record FirstRunHint(string Id, string Text, string? GuidePage);`
  - `public sealed record HintContext { int ManagedGames; int FoundGames; bool HasBanRiskChip; string? LoaderName; bool JustEnabled; }` (init-only properties)
  - `public static class HintPicker { FirstRunHint? ForLibrary(HintContext ctx, IReadOnlySet<string> seen); FirstRunHint? ForMain(HintContext ctx, IReadOnlySet<string> seen); }`
  - `public static class GuideLinks { const string Base, Index; string For(string page); IReadOnlyList<string> Pages; }`

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core;

namespace ModManager.Tests;

public class FirstRunHintsTests
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();
    private static IReadOnlySet<string> Seen(params string[] ids) => new HashSet<string>(ids);

    private static HintContext Main(bool banRisk = false, string? loader = null, bool justEnabled = false) =>
        new() { ManagedGames = 1, FoundGames = 0, HasBanRiskChip = banRisk, LoaderName = loader, JustEnabled = justEnabled };

    [Fact]
    public void Library_hint_shows_on_a_machine_with_found_games_and_nothing_managed()
    {
        var h = HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, None);
        Assert.Equal(HintIds.LibraryFoundGames, h?.Id);
        Assert.Equal("626 found these games on your PC. Add one to start managing its mods.", h!.Text);
        Assert.Equal("adding-a-game.md", h.GuidePage);
    }

    [Fact]
    public void Library_hint_clears_itself_once_a_game_is_managed()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 1, FoundGames = 3 }, None));

    [Fact]
    public void Library_hint_never_shows_with_nothing_found()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 0 }, None));

    [Fact]
    public void Library_hint_stays_gone_once_seen()
        => Assert.Null(HintPicker.ForLibrary(new HintContext { ManagedGames = 0, FoundGames = 3 }, Seen(HintIds.LibraryFoundGames)));

    [Fact]
    public void Ban_risk_leads_when_every_main_hint_applies()
        => Assert.Equal(HintIds.BanRisk, HintPicker.ForMain(Main(true, "dinput8.dll", true), None)?.Id);

    [Fact]
    public void Dismissing_the_lead_hint_reveals_the_next_one_only()
    {
        var ctx = Main(true, "dinput8.dll", true);
        Assert.Equal(HintIds.Loader, HintPicker.ForMain(ctx, Seen(HintIds.BanRisk))?.Id);
        Assert.Equal(HintIds.FirstEnable, HintPicker.ForMain(ctx, Seen(HintIds.BanRisk, HintIds.Loader))?.Id);
        Assert.Null(HintPicker.ForMain(ctx, Seen(HintIds.BanRisk, HintIds.Loader, HintIds.FirstEnable)));
    }

    [Fact]
    public void Loader_hint_names_the_loader()
    {
        var h = HintPicker.ForMain(Main(loader: "dinput8.dll"), None);
        Assert.Equal("dinput8.dll is the mod loader. Turning it off turns every mod for this game off at once.", h!.Text);
        Assert.Equal("loaders.md", h.GuidePage);
    }

    [Fact]
    public void First_enable_hint_says_nothing_is_deleted()
    {
        var h = HintPicker.ForMain(Main(justEnabled: true), None);
        Assert.Equal("Turned on. Turning it off moves its files to a holding folder; nothing is deleted.", h!.Text);
        Assert.Equal("turning-mods-off.md", h.GuidePage);
    }

    [Fact]
    public void Ban_risk_hint_says_626_asks_first()
    {
        var h = HintPicker.ForMain(Main(banRisk: true), None);
        Assert.Equal("This game has anti-cheat. 626 asks before turning mods on here, and never decides for you.", h!.Text);
        Assert.Equal("ban-risk.md", h.GuidePage);
    }

    [Fact]
    public void No_main_hint_when_nothing_applies()
        => Assert.Null(HintPicker.ForMain(Main(), None));

    [Fact]
    public void Guide_links_build_from_one_base()
    {
        Assert.Equal("https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/ban-risk.md",
            GuideLinks.For("ban-risk.md"));
        Assert.Equal("https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/GETTING-STARTED.md", GuideLinks.Index);
        Assert.Equal(6, GuideLinks.Pages.Count);
    }
}
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~FirstRunHintsTests`
Expected: build FAIL, `The name 'HintPicker' does not exist in the current context`.

- [ ] **Step 3: Implement `src/ModManager.Core/FirstRunHints.cs`**

```csharp
namespace ModManager.Core;

// Onboarding, taught in place (docs/superpowers/specs/2026-12-07-onboarding-design.md). The copy lives
// here, beside ModListEmptyState, because it is the same habit: say what is true at the moment it
// matters. One slot per surface, one hint at a time, each dismissed for good.

/// <summary>Stable hint keys. Persisted in <c>hintsSeen</c> and used as automation fact ids
/// (<c>Hint.&lt;id&gt;</c>), so they never change and are never display copy.</summary>
public static class HintIds
{
    public const string LibraryFoundGames = "library-found-games";
    public const string BanRisk = "ban-risk";
    public const string Loader = "loader";
    public const string FirstEnable = "first-enable";
}

/// <param name="GuidePage">A file name under <c>docs/guide/</c>, or null when the hint needs no page.</param>
public sealed record FirstRunHint(string Id, string Text, string? GuidePage);

/// <summary>Plain facts the view models already hold. Nothing here is UI.</summary>
public sealed record HintContext
{
    public int ManagedGames { get; init; }
    public int FoundGames { get; init; }
    public bool HasBanRiskChip { get; init; }
    public string? LoaderName { get; init; }
    public bool JustEnabled { get; init; }
}

public static class HintPicker
{
    /// <summary>The Library slot. Clears itself once a game is managed, dismissed or not: a hint that
    /// keeps explaining what you already did is noise.</summary>
    public static FirstRunHint? ForLibrary(HintContext ctx, IReadOnlySet<string> seen)
    {
        if (ctx.FoundGames <= 0 || ctx.ManagedGames > 0 || seen.Contains(HintIds.LibraryFoundGames)) return null;
        return new FirstRunHint(HintIds.LibraryFoundGames,
            "626 found these games on your PC. Add one to start managing its mods.", "adding-a-game.md");
    }

    /// <summary>The main-window slot. The first unseen hint that applies, in the order that matters
    /// most to a first-timer: being told about anti-cheat, then the switch that turns everything off,
    /// then the reassurance that nothing was deleted.</summary>
    public static FirstRunHint? ForMain(HintContext ctx, IReadOnlySet<string> seen)
    {
        if (ctx.HasBanRiskChip && !seen.Contains(HintIds.BanRisk))
            return new FirstRunHint(HintIds.BanRisk,
                "This game has anti-cheat. 626 asks before turning mods on here, and never decides for you.", "ban-risk.md");
        if (!string.IsNullOrWhiteSpace(ctx.LoaderName) && !seen.Contains(HintIds.Loader))
            return new FirstRunHint(HintIds.Loader,
                $"{ctx.LoaderName} is the mod loader. Turning it off turns every mod for this game off at once.", "loaders.md");
        if (ctx.JustEnabled && !seen.Contains(HintIds.FirstEnable))
            return new FirstRunHint(HintIds.FirstEnable,
                "Turned on. Turning it off moves its files to a holding folder; nothing is deleted.", "turning-mods-off.md");
        return null;
    }
}

/// <summary>Where the guide lives. Moving it to 626labs.dev changes <see cref="Base"/> and
/// <see cref="Index"/> and nothing else.</summary>
public static class GuideLinks
{
    public const string Base = "https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/";
    public const string Index = "https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/GETTING-STARTED.md";

    /// <summary>Every page the app may link. A test checks each one exists in the repo.</summary>
    public static IReadOnlyList<string> Pages { get; } = new[]
    {
        "adding-a-game.md", "your-first-mod.md", "turning-mods-off.md",
        "getting-your-files-back.md", "ban-risk.md", "loaders.md",
    };

    public static string For(string page) => Base + page;
}
```

- [ ] **Step 4: Run to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~FirstRunHintsTests`
Expected: 11 passed.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/FirstRunHints.cs tests/ModManager.Tests/FirstRunHintsTests.cs
git commit -m "feat(onboarding): hint catalogue, one-at-a-time picker and guide links in Core"
```

---

### Task 2: Persisted dismissals (`hintsSeen`)

**Files:**
- Create: `src/ModManager.Core/HintsSeenFile.cs`
- Test: `tests/ModManager.Tests/HintsSeenFileTests.cs`
- Modify: `.claude/rules/camelcase-json-on-disk.md` (append a surface bullet)

**Interfaces:**
- Consumes: `AppSettingsFile.WriteKey(string path, string key, JsonNode? value)` (existing, `src/ModManager.Core/AppSettingsFile.cs:109`); `AppSettingsFile.PathIn(string dataRoot)`.
- Produces:
  - `public static class HintsSeenFile { const string Key = "hintsSeen"; IReadOnlySet<string> Read(string path); void Dismiss(string path, string id); void Reset(string path); }`

Ruling to carry: `hintsSeen` is deliberately NOT added to the positional `AppSettingsSnapshot` record. The agent tool's `get_app_settings` reads that record, and changing its shape is an ABI break for no gain. `HintsSeenFile` reads its one key itself.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text.Json.Nodes;
using ModManager.Core;

namespace ModManager.Tests;

public class HintsSeenFileTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-hints-");
    private string SettingsPath => AppSettingsFile.PathIn(_root);
    public void Dispose() { try { Directory.Delete(_root, recursive: true); } catch { } }

    [Fact]
    public void A_missing_file_reads_as_nothing_seen()
        => Assert.Empty(HintsSeenFile.Read(SettingsPath));

    [Fact]
    public void A_malformed_value_reads_as_nothing_seen()
    {
        File.WriteAllText(SettingsPath, "{\"hintsSeen\": \"not-a-list\"}");
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
        File.WriteAllText(SettingsPath, "{ torn");
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
    }

    [Fact]
    public void Dismiss_round_trips_as_camelCase()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.FirstEnable);
        var json = File.ReadAllText(SettingsPath);
        Assert.Contains("\"hintsSeen\"", json);
        Assert.DoesNotContain("\"HintsSeen\"", json);
        Assert.Contains(HintIds.FirstEnable, HintsSeenFile.Read(SettingsPath));
    }

    [Fact]
    public void Dismissing_twice_records_the_id_once()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.Loader);
        HintsSeenFile.Dismiss(SettingsPath, HintIds.Loader);
        var arr = JsonNode.Parse(File.ReadAllText(SettingsPath))!["hintsSeen"]!.AsArray();
        Assert.Single(arr);
    }

    [Fact]
    public void Dismiss_keeps_ids_this_build_does_not_know()
    {
        File.WriteAllText(SettingsPath, "{\"hintsSeen\": [\"from-a-newer-build\"]}");
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        var seen = HintsSeenFile.Read(SettingsPath);
        Assert.Contains("from-a-newer-build", seen);
        Assert.Contains(HintIds.BanRisk, seen);
    }

    [Fact]
    public void Dismiss_keeps_every_other_setting()
    {
        AppSettingsFile.WriteKey(SettingsPath, "themeId", "neon");
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        Assert.Equal("neon", AppSettingsFile.Read(SettingsPath).ThemeId);
    }

    [Fact]
    public void Reset_brings_every_hint_back()
    {
        HintsSeenFile.Dismiss(SettingsPath, HintIds.BanRisk);
        HintsSeenFile.Reset(SettingsPath);
        Assert.Empty(HintsSeenFile.Read(SettingsPath));
    }
}
```

- [ ] **Step 2: Run to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~HintsSeenFileTests`
Expected: build FAIL, `The name 'HintsSeenFile' does not exist`.

- [ ] **Step 3: Implement `src/ModManager.Core/HintsSeenFile.cs`**

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModManager.Core;

/// <summary>
/// The onboarding hints a person has dismissed: <c>"hintsSeen": [ids]</c> in <c>app-settings.json</c>.
/// Kept out of <see cref="AppSettingsSnapshot"/> on purpose: that positional record is what the agent's
/// <c>get_app_settings</c> reports, and this key is nobody's business but the hint slots. Writes go
/// through <see cref="AppSettingsFile.WriteKey"/>, so the lock, the atomic rename and every other key
/// are kept. Ids this build does not know are carried forward, so an older build never erases a newer
/// one's dismissals. Never throws on read.
/// </summary>
public static class HintsSeenFile
{
    public const string Key = "hintsSeen";

    public static IReadOnlySet<string> Read(string path)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(path)) return seen;
            string text;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs)) text = r.ReadToEnd();
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty(Key, out var arr)
                || arr.ValueKind != JsonValueKind.Array) return seen;
            foreach (var e in arr.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String && e.GetString() is { Length: > 0 } id) seen.Add(id);
        }
        catch { /* torn or unreadable: nothing seen, so the hints show again rather than vanish */ }
        return seen;
    }

    public static void Dismiss(string path, string id)
    {
        var seen = Read(path);
        if (seen.Contains(id)) return;
        var arr = new JsonArray();
        foreach (var s in seen.Append(id)) arr.Add(s);
        AppSettingsFile.WriteKey(path, Key, arr);
    }

    public static void Reset(string path) => AppSettingsFile.WriteKey(path, Key, new JsonArray());
}
```

Note for the executor: `Dismiss` reads then writes outside one lock. If Step 4 shows `WriteKey` already serialises the whole merge, that is enough for this key (one writer: the app). If you want it airtight, wrap the read + write in `AppSettingsFile.WithLock(path, ...)` only if `WriteKey` does not itself take that lock (check `AppSettingsFile.cs:109-130` first; taking a non-reentrant lock twice would deadlock until the 2 s timeout). Ledger whichever you choose as a Ruling.

- [ ] **Step 4: Run to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~HintsSeenFileTests`
Expected: 7 passed.

- [ ] **Step 5: Add the surface to the camelCase rule**

Append to the surface list in `.claude/rules/camelcase-json-on-disk.md`, before "If you're adding a new on-disk shape":

```markdown
- `hintsSeen` in app-settings.json (`src/ModManager.Core/HintsSeenFile.cs` — the onboarding hints a person
  dismissed, a string array merged in by `AppSettingsFile.WriteKey`; unknown ids kept; covered by
  `HintsSeenFileTests.Dismiss_round_trips_as_camelCase`)
```

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.Core/HintsSeenFile.cs tests/ModManager.Tests/HintsSeenFileTests.cs .claude/rules/camelcase-json-on-disk.md
git commit -m "feat(onboarding): persist dismissed hints as hintsSeen in app-settings.json"
```

---

### Task 3: App surfaces and automation ids

**Files:**
- Create: `src/ModManager.App/Services/HintsService.cs`
- Create: `src/ModManager.App/Controls/HintBar.xaml`, `src/ModManager.App/Controls/HintBar.xaml.cs` (if `Controls/` does not exist, put both beside `LibraryView.xaml` and use the root namespace)
- Modify: `src/ModManager.App/App.xaml.cs:65` (register the service)
- Modify: `src/ModManager.App/ViewModels/LibraryViewModel.cs` (Library hint)
- Modify: `src/ModManager.App/LibraryView.xaml` (Library slot, above the `AllGamesVisibility` StackPanel at ~line 231)
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs` (main hint, `JustEnabled`, empty-list guide link)
- Modify: `src/ModManager.App/MainWindow.xaml` (main slot under `GameStateStripHost`, Help menu item, empty-list link)
- Modify: `src/ModManager.App/MainWindow.xaml.cs` (Help click handler)
- Modify: `src/ModManager.App/SettingsDialog.xaml` + `.xaml.cs` (Show tips again)
- Modify: `.claude/rules/automation-ids.md` (record the new ids)
- Modify: `docs/smoke-tests/pending.md` (smoke entry)

**Interfaces:**
- Consumes: `HintPicker.ForLibrary/ForMain`, `HintContext`, `FirstRunHint`, `HintIds`, `GuideLinks.For/Index` (Task 1); `HintsSeenFile.Read/Dismiss/Reset` (Task 2); `AppSettingsService.Path` (existing).
- Produces:
  - `public sealed class HintsService { IReadOnlySet<string> Seen { get; } void Dismiss(string id); void Reset(); event EventHandler? Changed; }`
  - `HintBar` dependency properties: `Hint` (`FirstRunHint?`), `SlotName` (`string`, used as the automation-id prefix), event `Dismissed(string id)`.
  - VM properties: `LibraryViewModel.LibraryHint` and `MainViewModel.MainHint` (`FirstRunHint?`, observable); `MainViewModel.ModListEmptyGuideVisibility` (`Visibility`).

- [ ] **Step 1: `HintsService`**

```csharp
using ModManager.Core;

namespace ModManager.App.Services;

/// <summary>App-side holder for the dismissed-hint set. One instance (DI singleton) so both slots and
/// Settings see the same state; <see cref="Changed"/> tells the view models to re-pick.</summary>
public sealed class HintsService
{
    private readonly string _path;
    public HintsService(AppSettingsService settings) { _path = settings.Path; Seen = HintsSeenFile.Read(_path); }

    public IReadOnlySet<string> Seen { get; private set; }
    public event EventHandler? Changed;

    public void Dismiss(string id)
    {
        try { HintsSeenFile.Dismiss(_path, id); } catch { /* best-effort persist; the in-memory set still hides it */ }
        Seen = new HashSet<string>(Seen) { id };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        try { HintsSeenFile.Reset(_path); } catch { }
        Seen = new HashSet<string>();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
```

Register beside `AppSettingsService` in `App.xaml.cs`: `services.AddSingleton<HintsService>();`

- [ ] **Step 2: `HintBar` control**

`HintBar.xaml` (a `UserControl`; ids are set in code-behind from `SlotName` because a UserControl used twice cannot carry static ids):

```xml
<UserControl x:Class="ModManager.App.Controls.HintBar"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <Grid x:Name="Root" Visibility="Collapsed" Background="{StaticResource ThemePanel}"
          BorderBrush="{StaticResource ThemeBorder}" BorderThickness="0,0,0,1" Padding="12,8" ColumnSpacing="12">
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" />
            <ColumnDefinition Width="Auto" />
            <ColumnDefinition Width="Auto" />
        </Grid.ColumnDefinitions>
        <TextBlock x:Name="HintText" Grid.Column="0" TextWrapping="Wrap" VerticalAlignment="Center"
                   Foreground="{StaticResource ThemeInk}" />
        <HyperlinkButton x:Name="GuideLink" Grid.Column="1" Content="Learn more" Click="OnGuide" />
        <Button x:Name="DismissButton" Grid.Column="2" Content="Got it" Click="OnDismiss" />
    </Grid>
</UserControl>
```

`HintBar.xaml.cs`:

```csharp
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using ModManager.Core;

namespace ModManager.App.Controls;

public sealed partial class HintBar : UserControl
{
    public HintBar() { InitializeComponent(); }

    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
        nameof(Hint), typeof(FirstRunHint), typeof(HintBar), new PropertyMetadata(null, (d, _) => ((HintBar)d).Render()));
    public FirstRunHint? Hint { get => (FirstRunHint?)GetValue(HintProperty); set => SetValue(HintProperty, value); }

    public static readonly DependencyProperty SlotNameProperty = DependencyProperty.Register(
        nameof(SlotName), typeof(string), typeof(HintBar), new PropertyMetadata("", (d, _) => ((HintBar)d).Render()));
    /// <summary>Automation-id prefix: "Library" gives LibraryHint / LibraryHintDismiss / LibraryHintGuide.</summary>
    public string SlotName { get => (string)GetValue(SlotNameProperty); set => SetValue(SlotNameProperty, value); }

    public event EventHandler<string>? Dismissed;

    private void Render()
    {
        var h = Hint;
        Root.Visibility = h is null ? Visibility.Collapsed : Visibility.Visible;
        // The slot's singleton id goes on the TextBlock (a Text element reaches the UIA tree; the Grid
        // does not). An element has one AutomationId, so the fact id Hint.<id> rides in ItemType.
        AutomationProperties.SetAutomationId(HintText, $"{SlotName}Hint");
        AutomationProperties.SetAutomationId(DismissButton, $"{SlotName}HintDismiss");
        AutomationProperties.SetAutomationId(GuideLink, $"{SlotName}HintGuide");
        if (h is null) return;
        HintText.Text = h.Text;
        AutomationProperties.SetName(HintText, h.Text);
        AutomationProperties.SetItemType(HintText, $"Hint.{h.Id}");
        AutomationProperties.SetName(DismissButton, "Got it, hide this tip");
        AutomationProperties.SetName(GuideLink, "Learn more in the guide");
        GuideLink.Visibility = h.GuidePage is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnDismiss(object sender, RoutedEventArgs e) { if (Hint is { } h) Dismissed?.Invoke(this, h.Id); }

    private void OnGuide(object sender, RoutedEventArgs e)
    {
        if (Hint?.GuidePage is { } page) _ = Windows.System.Launcher.LaunchUriAsync(new Uri(GuideLinks.For(page)));
    }
}
```

Ruling to carry: the spec asks for a fact id `Hint.<id>` on the sentence AND the singleton `<Slot>Hint` id. A UIA element has one `AutomationId`, so the singleton id stays the `AutomationId` (what a harness finds) and the fact rides in `ItemType` (what a harness asserts). Verify both on the live walk in Step 9; if `ItemType` does not surface, fall back to `AutomationId = Hint.<id>` and drop the slot singleton for the TextBlock, and ledger it.

- [ ] **Step 3: Library hint**

In `LibraryViewModel`:

```csharp
private readonly HintsService _hints = App.AppHost.Services.GetRequiredService<HintsService>();

[ObservableProperty] public partial FirstRunHint? LibraryHint { get; set; }

private void RefreshHint() => LibraryHint = HintPicker.ForLibrary(new HintContext
{
    ManagedGames = _allRows.Count,
    FoundGames = _entries.Count(e => e.Unmanaged is not null),
}, _hints.Seen);

public void DismissHint(string id) => _hints.Dismiss(id);
```

Subscribe in the constructor: `_hints.Changed += (_, _) => RefreshHint();`. Call `RefreshHint()` right after `_entries = LibraryList.Compose(rows, unmanaged);` (~line 449). If the VM is constructed before `App.AppHost` exists (check the constructor's call site), take `HintsService` as a constructor parameter instead and pass it from DI.

In `LibraryView.xaml`, directly above the `<StackPanel Spacing="8" Visibility="{x:Bind ViewModel.AllGamesVisibility ...}">` (~line 231), add (with `xmlns:controls="using:ModManager.App.Controls"` on the root):

```xml
<controls:HintBar SlotName="Library" Hint="{x:Bind ViewModel.LibraryHint, Mode=OneWay}" Dismissed="OnHintDismissed" />
```

Code-behind: `private void OnHintDismissed(object sender, string id) => ViewModel.DismissHint(id);`

- [ ] **Step 4: Main hint and `JustEnabled`**

In `MainViewModel`:

```csharp
private readonly HintsService _hints = App.AppHost.Services.GetRequiredService<HintsService>();
private bool _justEnabled;

[ObservableProperty] public partial FirstRunHint? MainHint { get; set; }

public void RefreshHint() => MainHint = _ctx is null ? null : HintPicker.ForMain(new HintContext
{
    ManagedGames = 1,
    HasBanRiskChip = StateChips.Any(c => c.Id == "ban-risk"),
    LoaderName = _allRows.FirstOrDefault(r => r.Mod.IsLoader)?.Mod.Name,
    JustEnabled = _justEnabled,
}, _hints.Seen);

public void DismissHint(string id) => _hints.Dismiss(id);
```

- Subscribe `_hints.Changed += (_, _) => RefreshHint();` in the constructor (same DI note as Step 3).
- Call `RefreshHint()` at the end of `RebuildStateChips()` (~line 602) and at the end of the reload that rebuilds `_allRows` (where `Mods = new ObservableCollection<ModRowViewModel>(FilterRows(ordered));`, ~line 1464).
- In `ToggleAsync` (~line 1618), after `var outcome = await ModToggle.SetEnabledWithOutcomeAsync(...)`: `if (row.Enabled && outcome.Applied) _justEnabled = true;` (the `ReloadModsAsync()` that follows calls `RefreshHint()`).
- Clear `_justEnabled = false;` wherever a new game's `_ctx` is assigned (grep `_ctx = ` in `MainViewModel.cs`), so the hint belongs to the moment, not the session.

In `MainWindow.xaml`, the inner Grid at ~line 371 has rows `Auto` (strip, `Grid.Row="0"`) and `*` (`Grid.Row="1"`). Insert a second `Auto` row, put the slot in row 1, and move the existing `Grid.Row="1"` child of that Grid to `Grid.Row="2"`:

```xml
<Grid.RowDefinitions>
    <RowDefinition Height="Auto" />
    <RowDefinition Height="Auto" />
    <RowDefinition Height="*" />
</Grid.RowDefinitions>
...
<controls:HintBar Grid.Row="1" SlotName="Main" Hint="{x:Bind ViewModel.MainHint, Mode=OneWay}" Dismissed="OnHintDismissed" />
```

Code-behind: `private void OnHintDismissed(object sender, string id) => ViewModel.DismissHint(id);`

- [ ] **Step 5: Empty-list guide link**

In `MainViewModel.RefreshEmptyState` (~line 1486), add:

```csharp
ModListEmptyGuideVisibility = HasGame && totalRows == 0 && !(_ctx is not null && ModListing.HasNoModLane(_ctx))
    ? Visibility.Visible : Visibility.Collapsed;
```

with `[ObservableProperty] public partial Visibility ModListEmptyGuideVisibility { get; set; } = Visibility.Collapsed;`.

In `MainWindow.xaml`, wrap the existing `ModListEmptyText` TextBlock (~line 776) in a centred `StackPanel Grid.Row="3"` (move `Grid.Row="3"` and the alignment onto the panel), and add under the TextBlock:

```xml
<HyperlinkButton AutomationProperties.AutomationId="ModListEmptyGuide" Content="Where do mods come from?"
                 HorizontalAlignment="Center" Click="OnModListEmptyGuide"
                 Visibility="{x:Bind ViewModel.ModListEmptyGuideVisibility, Mode=OneWay}" />
```

Code-behind: `private void OnModListEmptyGuide(object sender, RoutedEventArgs e) => _ = Windows.System.Launcher.LaunchUriAsync(new Uri(GuideLinks.For("your-first-mod.md")));`

- [ ] **Step 6: Help menu item**

In `MainWindow.xaml`'s options flyout, after `MenuCheckSetup` (~line 121):

```xml
<MenuFlyoutItem AutomationProperties.AutomationId="MenuHelpGuide" Text="Help and guide" Click="OnHelpGuide">
    <MenuFlyoutItem.Icon><FontIcon Glyph="&#xE897;" /></MenuFlyoutItem.Icon>
</MenuFlyoutItem>
```

Code-behind: `private void OnHelpGuide(object sender, RoutedEventArgs e) => _ = Windows.System.Launcher.LaunchUriAsync(new Uri(GuideLinks.Index));`

- [ ] **Step 7: Show tips again**

In `SettingsDialog.xaml`, inside `SettingsGroup.appearance` (~line 57), after its last control:

```xml
<Button AutomationProperties.AutomationId="SettingsShowTipsAgain" Content="Show tips again" Click="OnShowTipsAgain"
        ToolTipService.ToolTip="Bring back the one-time tips you dismissed." />
```

Code-behind: `private void OnShowTipsAgain(object sender, RoutedEventArgs e) => App.AppHost.Services.GetRequiredService<Services.HintsService>().Reset();`

- [ ] **Step 8: Build and run the Core suite**

```powershell
Get-Process ModManager.App -ErrorAction SilentlyContinue | Stop-Process -Force
Remove-Item -Recurse -Force src/ModManager.App/obj, src/ModManager.App/bin -ErrorAction SilentlyContinue
dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.30.0
dotnet test tests/ModManager.Tests/ModManager.Tests.csproj
```

Expected: build succeeds with 0 warnings; full suite green, including `CorePurityTests`.

- [ ] **Step 9: Live UIA walk**

Run the built app against a fresh data root (point `%APPDATA%\ModManagerBuilder` at a scratch copy, or rename `app-settings.json` aside and restore it after; never touch real mods). Walk with `scripts/uia-lib.ps1`:

1. Library with found games and nothing managed: `LibraryHint` present, `ItemType` = `Hint.library-found-games`.
2. Invoke `LibraryHintDismiss`: `LibraryHint` gone; `app-settings.json` contains `"hintsSeen": ["library-found-games"]`.
3. Settings, invoke `SettingsShowTipsAgain`, close: `LibraryHint` back.
4. A game with a loader row: `MainHint` reads `Hint.loader`. On a ban-risk game: `Hint.ban-risk`.
5. Turn a mod on (a scratch mod only): after dismissing the above, `MainHint` reads `Hint.first-enable`.
6. `MenuHelpGuide` and `ModListEmptyGuide` present; restore the settings file.

Ledger any id that did not surface and fix it before committing.

- [ ] **Step 10: Record the ids and the smoke entry**

Append to `.claude/rules/automation-ids.md`:

```markdown
Added with onboarding (teach in place): `LibraryHint`, `LibraryHintDismiss`, `LibraryHintGuide`, `MainHint`,
`MainHintDismiss`, `MainHintGuide` (set in `HintBar` code-behind from its `SlotName`; the hint's fact id rides in
`AutomationProperties.ItemType` as `Hint.<id>`), `MenuHelpGuide`, `ModListEmptyGuide`, `SettingsShowTipsAgain`.
```

(Add "Walked live <date>" once Step 9 passes.) Append to `docs/smoke-tests/pending.md` an "Onboarding hints" entry with Step 9's six checks as steps and expected outcomes.

- [ ] **Step 11: Commit**

```bash
git add src/ModManager.App .claude/rules/automation-ids.md docs/smoke-tests/pending.md
git commit -m "feat(onboarding): hint slots in the Library and main window, Help menu, Show tips again"
```

---

### Task 4: The guide, the index and the link guard

**Files:**
- Create: `docs/guide/adding-a-game.md`, `docs/guide/your-first-mod.md`, `docs/guide/turning-mods-off.md`, `docs/guide/getting-your-files-back.md`, `docs/guide/ban-risk.md`, `docs/guide/loaders.md`
- Modify: `GETTING-STARTED.md` (full rewrite)
- Test: `tests/ModManager.Tests/GuideLinksTests.cs`

**Interfaces:**
- Consumes: `GuideLinks.Pages`, `GuideLinks.Base`, `GuideLinks.Index` (Task 1).

- [ ] **Step 1: Write the failing guard test**

```csharp
using ModManager.Core;

namespace ModManager.Tests;

public class GuideLinksTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.App")))
            dir = dir.Parent!;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Every_guide_link_resolves_to_a_file_in_the_repo()
    {
        var missing = GuideLinks.Pages.Where(p => !File.Exists(Path.Combine(RepoRoot(), "docs", "guide", p))).ToList();
        Assert.Empty(missing);
        Assert.EndsWith("/GETTING-STARTED.md", GuideLinks.Index);
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "GETTING-STARTED.md")));
    }

    [Fact]
    public void Every_hint_guide_page_is_a_listed_page()
    {
        var ctxs = new[]
        {
            HintPicker.ForLibrary(new HintContext { FoundGames = 1 }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { HasBanRiskChip = true }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { LoaderName = "x.dll" }, new HashSet<string>()),
            HintPicker.ForMain(new HintContext { JustEnabled = true }, new HashSet<string>()),
        };
        foreach (var h in ctxs) Assert.Contains(h!.GuidePage!, GuideLinks.Pages);
    }

    [Fact]
    public void The_index_links_every_guide_page()
    {
        var index = File.ReadAllText(Path.Combine(RepoRoot(), "GETTING-STARTED.md"));
        foreach (var p in GuideLinks.Pages) Assert.Contains($"docs/guide/{p}", index);
    }
}
```

- [ ] **Step 2: Run to verify it fails**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~GuideLinksTests`
Expected: FAIL in `Every_guide_link_resolves_to_a_file_in_the_repo` listing all six pages missing; `The_index_links_every_guide_page` fails on `docs/guide/adding-a-game.md`. (`Every_hint_guide_page_is_a_listed_page` passes already; it guards Task 1's copy.)

- [ ] **Step 3: Check the facts before writing**

Before any page, confirm against current code and write the answers into the ledger:
- What the Store build lacks versus the GitHub build: grep `#if STORE`/`SealedCore`/`IsStoreBuild` (or the equivalent symbol in `src/ModManager.App/ModManager.App.csproj`) and the Store listing doc `docs/store-listing-*.md` (latest). Do not copy the old "minus Nexus + anti-cheat toggle" line on trust.
- Exact button labels the pages name: `+ Game`, `+ Add`, `+ Add mods`, `Got it`, `Help and guide`, `Show tips again`, the Launch menu's "Play vanilla" / "Play modded", restore points and Safe Clear entry labels (grep the XAML `Text=`/`Content=` and `LaunchMenu*` code).
- Where data lives: `%APPDATA%\ModManagerBuilder\` and the `_626mods` folder rule (`GETTING-STARTED.md` today; confirm in `Registry.cs` / data-dir code).

- [ ] **Step 4: Write the six pages**

Each page follows this exact shape (example: `docs/guide/turning-mods-off.md`; write the other five to the same shape, content per the spec's table and Step 3's facts):

```markdown
# Turning a mod off

**Short answer:** turning a mod off moves its files into a holding folder. Nothing is deleted, and turning it
back on puts every file back where it was.

## What happens

1. Flip the switch at the start of the mod's row.
2. 626 moves that mod's files out of the game into its holding folder for this game.
3. The game starts without the mod. Flip the switch again to bring it back.

## Turning many off at once

- **Loadouts** (All / MP / SP) show only the mods marked for that kind of play.
- **Profiles** save a named set of mods you can switch back to.
- **Play vanilla** in the Launch menu starts the game with every mod off, and **Bring mods back** restores them.

## If it doesn't look like this

| What you see | What's going on |
|---|---|
| The switch flips back on its own | Another tool (Vortex, MO2) manages that folder. 626 shows it read-only. |
| The row says the mod is still off | The status bar says why. Usually the target folder is owned by another tool. |

More: [Getting your files back](getting-your-files-back.md) · [Back to the guide](../../GETTING-STARTED.md)
```

Page content requirements (from the spec): `adding-a-game.md` covers found games and `+ Add`, and `+ Game` for anything 626 did not find. `your-first-mod.md` covers where mods come from (Nexus, CurseForge, a modder's page), the downloaded file, dropping it on the window, and that it lands turned on. `getting-your-files-back.md` covers turning a mod back off, restore points, Safe Clear and Play vanilla. `ban-risk.md` covers what the chip means: 626 detects anti-cheat, warns, asks, and never turns mods on for you; you decide. `loaders.md` covers the LOADER tag (one switch for every mod on that game) and the NEEDS chip (a mod that waits on a framework). Relative links only; no GitHub-only syntax; no screenshots.

- [ ] **Step 5: Rewrite `GETTING-STARTED.md`**

Structure, in order: one-line description; **Install** (Microsoft Store link `https://apps.microsoft.com/detail/9N53V6RRJK95` first); **Your first ten minutes** (four steps, each linking `docs/guide/adding-a-game.md`, `docs/guide/your-first-mod.md`, `docs/guide/turning-mods-off.md`, plus a line linking `docs/guide/ban-risk.md` and `docs/guide/loaders.md`); **When something goes wrong** linking `docs/guide/getting-your-files-back.md`; **Where your stuff lives** (corrected per Step 3); **If something looks off** (kept table, corrected); **Other ways to install** (GitHub `Setup.exe`, portable zip, SmartScreen "More info → Run anyway"); closing line linking GitHub Issues `https://github.com/estevanhernandez-stack-ed/626-mod-launcher/issues` in place of "Tell Este".

- [ ] **Step 6: Run the guard**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~GuideLinksTests`
Expected: 3 passed.

- [ ] **Step 7: Cold read by the new-modder reviewer**

Dispatch the `ux-new-modder` agent on the six pages, `GETTING-STARTED.md` and the four hint sentences in `src/ModManager.Core/FirstRunHints.cs`. Fix every word it flags as only making sense to someone who has modded before. If a hint sentence changes, update the matching assertion in `FirstRunHintsTests` in the same commit and rerun the suite.

- [ ] **Step 8: Full suite and commit**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: all green.

```bash
git add docs/guide GETTING-STARTED.md tests/ModManager.Tests/GuideLinksTests.cs src/ModManager.Core/FirstRunHints.cs tests/ModManager.Tests/FirstRunHintsTests.cs
git commit -m "docs(guide): six guide pages and a Store-first GETTING-STARTED, guarded by a link test"
```

---

## After the tasks

Whole-branch review, then a PR into `master` titled "Onboarding: teach in place, with a guide you can come back to", listing the rulings and the live-walk result. Merge only on Este's OK; then mark task-1782943892661-vx5kf9paz Done.
