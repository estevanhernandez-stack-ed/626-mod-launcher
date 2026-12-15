# L3b: the App's language mechanism and its fences Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give the App a language setting that resolves to a shipped language at startup and sets both the .NET and the
MRT halves. Add `Loc`, an empty `Resources.resw`, and the 6 fences. English output does not change.

**Architecture:**
- Resolving is a pure Core function, `UiLanguage.Resolve`, and so is setting the .NET cultures,
  `UiLanguage.Apply`.
- `Program.ApplyLanguage` replaces L3a's `PinCultures`. It reads `language` from `app-settings.json`, resolves it, and
  applies both halves. It always writes a named tag and never stops startup.
- `UiLanguage.Shipped`, the manifest's `Resource` list and the csproj's `ShippedUiLanguage` items must agree, by test.
  CI checks the built Store manifest.
- The fences are pure functions in the test project. Each runs against the real tree and against a planted fixture.

**Tech Stack:** .NET 10, WinUI 3 / WinAppSDK 2.1.3 (MRT Core `ResourceLoader`), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md` (approved 2026-12-14). Also read the
"Carries to L3b" paragraph under *Order of work*, and the L1 spike:
`docs/superpowers/research/2026-12-13-l1-localization-spike.md`, *The traps*.

## Global Constraints

- Never run bare `dotnet test` or `dotnet build` at the repo root. Tests:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/l3b-art`. The artifacts
  path stays inside the repo, because source-scan tests find the repo by walking up. A live `ModManager.Mcp` locks the
  default output folders. Never kill it.
- Build the App only when `tasklist | grep -i ModManager.App` shows it is not running. Use
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 --artifacts-path dist/l3b-app`. Never kill the
  App. Close it through UIA `WindowPattern.Close()`. After any XAML or resource edit, build into a clean artifacts
  folder (stale generated code crashes at `Connect()`).
- Tests never touch the real `%APPDATA%` or `%LOCALAPPDATA%`. The live checks in Task 3 edit the real
  `app-settings.json`: they back it up first and restore it in a `finally`.
- Do not change the Windows region or display language.
- L3b ships no word a person reads. `Resources.resw` holds zero keys. English stays byte-identical.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. `.claude/rules/*.md` are force-added
  (`git add -f`).

## Rulings made in this plan

1. **A parent match stops at the script.** `de-AT` resolves to `de-DE` through `de`. But `zh-TW`'s chain is
   `zh-TW → zh-Hant → zh`, and its bare `zh` does not count, so Traditional never resolves to a shipped `zh-Hans`.
   Rule: when a tag's parent chain has 3 or more levels, the last level is dropped. Cost if wrong: a Taiwanese
   Windows that would accept Simplified gets English instead. That is safer than the reverse.
2. **The .NET half lives in Core** (`UiLanguage.Apply`), so a test can assert the cultures it sets (L3a's carry). The
   MRT half stays in the App, because it needs WinRT.
3. **`Loc` ships with no caller.** The spec keeps `Resources.resw` empty in L3b, so `Loc` is first proven live in L3c
   with Settings. Cost if wrong: a `Loc` bug surfaces in L3c, not here.
4. **The App reads `language` through `AppSettingsFile.Read`, not `AppSettingsService`.** The service file is
   source-linked into `NexusValidate.Tests`, and the bootstrap needs one value before anything else runs. It gains only a
   static `DefaultPath`.
5. **Fence 4 compares whole tokens**, `{0:N0}` included, not only the index. A translation that changes a number format
   is a decision for L6, not a silent drift. Cost if wrong: L6 relaxes one comparison.
6. **Fence 1 also reads `Hyperlink` element text.** The spec lists `Run` and `TextBlock`. Settings' credits have 3
   `Hyperlink`s, and a fence that cannot see them would lie at L3c.
7. **`get_app_settings` reports `language`, and the agent tool's catalog version goes to 10.** This follows the file's
   own record of each payload change.

## Review Focus

1. **An unknown or malformed language tag** (`"xx-YY"`, `"xx-garbage"`, `"!!"`, a 500-character string, `" de-DE "`).
   Under ICU, `GetCultureInfo("xx-YY")` returns a made-up culture instead of throwing (L3a review). Expected: the
   resolver returns a shipped tag and never throws. Pinned in Task 1.
2. **A packaged build that once ran in another language.** Its `Windows.Globalization` override is sticky (L1 trap 2).
   Expected: the next launch writes the resolved tag over it, and nothing writes `""` (L1 trap 3). Checked by reading
   the code in Task 3. The Store smoke is in `pending.md`.
3. **The bootstrap throwing midway** (a corrupt settings file, WinRT unavailable). Expected: both halves fall back to
   `en-US`, a `language` entry goes to `app-errors.log`, and the App starts. Checked by reading the code in Task 3 and
   by the corrupt-file live run.
4. **A new language added to only one or two of the three lists.** Expected: the suite goes red. Pinned in Task 4.
5. **A translation that drops a key, a token or a plural form, or translates "Steam".** Expected: the fence names the
   key and the culture. Pinned in Task 5 by the fixtures. The real tree has no translation yet.

---

### Task 1: `UiLanguage` in Core: resolve, apply, shipped

**Files:**
- Create: `src/ModManager.Core/Text/UiLanguage.cs`
- Create: `tests/ModManager.Tests/Globalization/UiLanguageTests.cs`
- Create: `tests/ModManager.Tests/Globalization/ProcessCultureCollection.cs`

**Interfaces:**
- Produces: `UiLanguage.Fallback` (`"en-US"`), `UiLanguage.Shipped` (`IReadOnlyList<string>`, `["en-US"]`),
  `UiLanguage.Resolve(string? setting, IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> shipped) → string`
  and `UiLanguage.Apply(string tag) → CultureInfo`.

- [ ] **Step 1: Write the failing tests** in `UiLanguageTests`. Use `Resolve` with an explicit shipped list, so the
  tests do not depend on what L3 ships:

```csharp
using System.Globalization;
using ModManager.Core.Text;

namespace ModManager.Tests.Globalization;

public class UiLanguageTests
{
    private static readonly string[] Wave = ["en-US", "de-DE", "zh-Hans"];
    private static readonly string[] NoWindows = [];

    [Theory]
    [InlineData("de-DE", "de-DE")]      // exact
    [InlineData("DE-de", "de-DE")]      // case does not matter
    [InlineData("de-AT", "de-DE")]      // parent match
    [InlineData("de", "de-DE")]         // bare language
    [InlineData("en-GB", "en-US")]
    [InlineData("zh-CN", "zh-Hans")]    // zh-CN -> zh-Hans
    [InlineData(" de-DE ", "de-DE")]    // stray spaces from a hand edit
    public void A_setting_that_names_a_shipped_language_wins(string setting, string expected)
        => Assert.Equal(expected, UiLanguage.Resolve(setting, ["en-US"], Wave));

    [Fact]
    public void Traditional_Chinese_never_resolves_to_Simplified()
        => Assert.Equal("en-US", UiLanguage.Resolve("zh-TW", NoWindows, Wave));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("fr-FR")]        // a real language that is not shipped
    [InlineData("xx-YY")]        // ICU makes this up instead of throwing
    [InlineData("xx-garbage")]
    [InlineData("!!")]
    [InlineData("de_DE")]        // underscore, a common hand-edit
    public void A_setting_that_names_nothing_shipped_falls_through_to_Windows(string? setting)
        => Assert.Equal("de-DE", UiLanguage.Resolve(setting, ["fr-FR", "de-CH"], Wave));

    [Fact]
    public void A_very_long_setting_is_ignored()
        => Assert.Equal("en-US", UiLanguage.Resolve(new string('a', 500), NoWindows, Wave));

    [Fact]
    public void Nothing_matching_anywhere_is_English()
        => Assert.Equal("en-US", UiLanguage.Resolve("fr-FR", ["ja-JP", "xx-YY"], Wave));

    [Fact]
    public void The_shipped_list_is_English_only_in_L3()
        => Assert.Equal(["en-US"], UiLanguage.Shipped);

    [Fact]
    public void Every_shipped_language_uses_the_Gregorian_calendar()
    {
        // L3a ruling 3: file-name dates are digits in a Gregorian calendar. A shipped language with another default
        // calendar would change what they write; this is the guard.
        foreach (var tag in UiLanguage.Shipped)
            Assert.IsType<GregorianCalendar>(CultureInfo.GetCultureInfo(tag).Calendar);
    }
}

[Collection("ProcessCulture")]
public class UiLanguageApplyTests
{
    [Fact]
    public void Apply_sets_both_cultures_on_this_thread_and_for_new_threads()
    {
        var was = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture,
            CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture);
        try
        {
            var c = UiLanguage.Apply("en-US");
            Assert.Equal("en-US", c.Name);
            Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
            Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);
            Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentCulture?.Name);
            Assert.Equal("en-US", CultureInfo.DefaultThreadCurrentUICulture?.Name);
        }
        finally
        {
            CultureInfo.CurrentCulture = was.Item1;
            CultureInfo.CurrentUICulture = was.Item2;
            CultureInfo.DefaultThreadCurrentCulture = was.Item3;
            CultureInfo.DefaultThreadCurrentUICulture = was.Item4;
        }
    }
}
```

  `ProcessCultureCollection.cs`:

```csharp
namespace ModManager.Tests.Globalization;

// Tests that set the process-wide default cultures. DisableParallelization keeps them from running while any other
// test reads a culture on a thread it never set, the same way the ManifestState collection guards SetRemote.
[CollectionDefinition("ProcessCulture", DisableParallelization = true)]
public sealed class ProcessCultureCollection;
```

- [ ] **Step 2: Run them.** Use `--filter "FullyQualifiedName~UiLanguage"`. Expected: a build failure (no `UiLanguage`).
- [ ] **Step 3: Write `UiLanguage`.**

```csharp
using System.Globalization;

namespace ModManager.Core.Text;

/// <summary>
/// Which language the App speaks (L3 spec, "Resolving a language"). Resolve picks one shipped tag from the setting, then
/// from the Windows languages, then English. Apply sets the .NET half of it. Pure: the App reads the setting and the
/// Windows list and sets the MRT half.
/// </summary>
public static class UiLanguage
{
    public const string Fallback = "en-US";

    /// <summary>The languages the App has a full table for. Must equal the manifest's Resource list and the
    /// csproj's ShippedUiLanguage items (ShippedLanguagesAgreeTests). Widened only with a translation (L6/L8).</summary>
    public static readonly IReadOnlyList<string> Shipped = [Fallback];

    // A BCP-47 tag is short. Anything longer is not one, and ICU need not be asked.
    private const int MaxTagLength = 85;

    public static string Resolve(string? setting, IReadOnlyList<string> windowsLanguages, IReadOnlyList<string> shipped)
    {
        if (Match(setting, shipped) is { } fromSetting) return fromSetting;
        foreach (var w in windowsLanguages)
            if (Match(w, shipped) is { } fromWindows) return fromWindows;
        return Fallback;
    }

    /// <summary>Set both .NET cultures, on this thread and as the default for every new one. CoreText and every
    /// ToString read these.</summary>
    public static CultureInfo Apply(string tag)
    {
        var c = CultureInfo.GetCultureInfo(tag);
        CultureInfo.DefaultThreadCurrentCulture = c;
        CultureInfo.DefaultThreadCurrentUICulture = c;
        CultureInfo.CurrentCulture = c;
        CultureInfo.CurrentUICulture = c;
        return c;
    }

    // The most specific match wins: the tag itself, then each parent, against each shipped tag's own chain.
    private static string? Match(string? tag, IReadOnlyList<string> shipped)
    {
        foreach (var name in Chain(tag))
            foreach (var s in shipped)
                if (Chain(s).Contains(name, StringComparer.OrdinalIgnoreCase)) return s;
        return null;
    }

    // The tag and its parents, most specific first, without the invariant culture. A chain of 3 or more levels has
    // a script level (zh-TW -> zh-Hant -> zh), and its bare language is dropped, so Traditional never matches
    // Simplified through "zh". Never throws: a tag ICU rejects is an empty chain, and one ICU makes up matches nothing.
    private static List<string> Chain(string? tag)
    {
        var names = new List<string>();
        if (string.IsNullOrWhiteSpace(tag) || tag.Length > MaxTagLength) return names;
        CultureInfo c;
        try { c = CultureInfo.GetCultureInfo(tag.Trim()); }
        catch { return names; }
        for (; !string.IsNullOrEmpty(c.Name); c = c.Parent) names.Add(c.Name);
        if (names.Count >= 3) names.RemoveAt(names.Count - 1);
        return names;
    }
}
```

- [ ] **Step 4: Run them.** Expected: PASS. If `zh-CN` or `zh-TW` fails, print `GetCultureInfo(x).Parent.Name` for both,
  and check that ICU gives `zh-Hans` and `zh-Hant`. If it does not, ledger the chains you saw. Then change
  only the two zh rows to match what the rule does with those chains, and keep the rule.
- [ ] **Step 5: Run the full suite.** Expected: all pass except the 2 known skips.
- [ ] **Step 6: Commit.** `feat(globalization): resolve the UI language to a shipped one, in Core`

### Task 2: The `language` setting, read by the App and reported to the agent

**Files:**
- Modify: `src/ModManager.Core/AppSettingsFile.cs` (the record and `Read`)
- Modify: `src/ModManager.Mcp/Tools/AppStateTools.cs` (`GetAppSettings`), `src/ModManager.Mcp/Tools/ServerInfoTool.cs`
- Modify: `src/ModManager.App/Services/AppSettingsService.cs` (a static `DefaultPath`, used by the constructor)
- Test: `tests/ModManager.Tests/AppSettingsFileTests.cs` (find it with grep; create it if there is none) and
  `tests/ModManager.Tests/Mcp/AppStateToolsTests.cs`
- Modify: `.claude/rules/camelcase-json-on-disk.md` (the `AppSettingsService` line)

**Interfaces:**
- Produces: `AppSettingsSnapshot.Language` (`string?`, the positional parameter right after `ThemeId`; null when absent,
  blank or not a string) and `AppSettingsService.DefaultPath` (`string`).

- [ ] **Step 1: Write the failing tests.**
  - `AppSettingsFile.Read` on `{ "language": "de-DE" }` gives `Language == "de-DE"`. A file with no key, a blank value
    (`"  "`) or a number (`42`) each gives `null`, and `Defaulted` contains `"language"`. ` " de-DE " ` gives `"de-DE"`.
    Read through a temp file, as the existing `AppSettingsFile` tests do.
  - In `AppStateToolsTests`: `get_app_settings` on `{ "language": "de-DE" }` reports `language` as `"de-DE"`, and with
    no key reports it as null. Follow the file's `Settings(...)` helper and its `GetProperty` reads.
- [ ] **Step 2: Run them.** Expected: build failure on `Language`.
- [ ] **Step 3: Implement.**
  - Add `string? Language` after `string? ThemeId` in `AppSettingsSnapshot`, with a sentence in its summary: "The UI
    language tag as written; null means follow Windows. Never resolved here."
  - In `Read`: `var rawLanguage = Str("language"); var language = string.IsNullOrWhiteSpace(rawLanguage) ? null :
    rawLanguage.Trim(); if (language is null && rawLanguage is not null) defaulted.Add("language");`. Pass `language` to
    the constructor.
  - In `GetAppSettings`: add `language = s.Language,` after `themeId`. Extend the `[Description]` list with "UI
    language".
  - In `ServerInfoTool`: `catalogVersion = 10`, with the comment
    `// 10: get_app_settings reports language (L3b).`
  - In `AppSettingsService`: `public static string DefaultPath { get; } = AppSettingsFile.PathIn(
    System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModManagerBuilder"));`
    and the constructor sets `Path = DefaultPath;`.
- [ ] **Step 4: Run the full suite.** Expected: all pass. Fix any test that matched the record's position.
- [ ] **Step 5: The rule file.** In `camelcase-json-on-disk.md`, extend the `AppSettingsService` line with
  `` `language` (the UI language tag, read-only until L8's picker; `AppSettingsFileTests`) ``.
- [ ] **Step 6: Commit.** `feat(settings): a language key, read by the app and reported to the agent`

### Task 3: The bootstrap, `Loc` and the empty `Resources.resw`

**Files:**
- Modify: `src/ModManager.App/Program.cs` (replace `PinCultures` with `ApplyLanguage`)
- Create: `src/ModManager.App/Text/Loc.cs`
- Create: `src/ModManager.App/Strings/en-US/Resources.resw`
- Modify: `tests/ModManager.Tests/Globalization/GlobalizationModeTests.cs` (the third test)
- Modify: `docs/smoke-tests/pending.md`

**Interfaces:**
- Consumes: `UiLanguage.Resolve/Apply/Shipped/Fallback` (Task 1), `AppSettingsFile.Read(...).Language` and
  `AppSettingsService.DefaultPath` (Task 2), `AgentToolService.PackageFamilyName()` (exists),
  `AppDiagnostics.Log(string, Exception)` (exists).
- Produces: `Loc.Get(string)`, `Loc.Format(string, params object?[])`, `Loc.Plural(string, long, params object?[])`
  in namespace `ModManager.App.Text`.

- [ ] **Step 1: Change the guard test first.** In `The_app_pins_its_cultures_before_anything_formats`, look for
  `ApplyLanguage();` instead of `PinCultures();`. Also assert that `Program.cs` has no `PrimaryLanguageOverride = ""`
  and no `PrimaryLanguageOverride = string.Empty` (L1 trap 3). Run it. Expected: FAIL (no `ApplyLanguage`).
- [ ] **Step 2: Replace `PinCultures` with `ApplyLanguage`** in `Program.cs`, at the same call site:

```csharp
    // L3b: the language the App speaks, before anything formats or loads a resource (spec
    // 2026-12-14-l3-app-mechanism-design, "The bootstrap"). Always writes a named, shipped tag, never "": a packaged
    // override is sticky, so every launch overwrites it, and clearing it through the WinAppSDK API crashed the
    // packaged app in L1. Never stops startup.
    private static void ApplyLanguage()
    {
        try
        {
            var setting = ModManager.Core.AppSettingsFile.Read(ModManager.App.Services.AppSettingsService.DefaultPath).Language;
            var tag = ModManager.Core.Text.UiLanguage.Resolve(setting, WindowsLanguages(), ModManager.Core.Text.UiLanguage.Shipped);
            ModManager.Core.Text.UiLanguage.Apply(tag);
            SetResourceLanguage(tag);
        }
        catch (Exception e)
        {
            ModManager.App.Services.AppDiagnostics.Log("language", e);
            try { ModManager.Core.Text.UiLanguage.Apply(ModManager.Core.Text.UiLanguage.Fallback); } catch { }
            try { SetResourceLanguage(ModManager.Core.Text.UiLanguage.Fallback); } catch { }
        }
    }

    // The MRT half, which x:Uid and ResourceLoader resolve against. Packaged and unpackaged keep the override in
    // different places (L1 trap 2).
    private static void SetResourceLanguage(string tag)
    {
        if (ModManager.App.Services.AgentToolService.PackageFamilyName() is not null)
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
        else
            Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = tag;
    }

    private static IReadOnlyList<string> WindowsLanguages()
    {
        try { return Windows.System.UserProfile.GlobalizationPreferences.Languages.ToList(); }
        catch { return [System.Globalization.CultureInfo.CurrentUICulture.Name]; }
    }
```

  Rename the call from `PinCultures();` to `ApplyLanguage();` and update the comment above the call to match. Delete
  `PinCultures`.
- [ ] **Step 3: Create `Strings/en-US/Resources.resw`** with the standard resw header (the `xsd:schema` block and the
  4 `resheader` elements a new Visual Studio `.resw` carries) and **no `data` elements**. Copy the header from
  `src/ModManager.Core/Text/CoreStrings.resx` up to its first `<data`, then close `</root>`.
- [ ] **Step 4: Create `Loc`.**

```csharp
using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;
using ModManager.Core.Text;

namespace ModManager.App.Text;

/// <summary>
/// The App's sentences, by key, from Strings/&lt;culture&gt;/Resources.resw (L3 spec, "Loc"). Mirrors CoreText: Get,
/// Format with the data as {0}, {1}, and Plural with the count as {0}. A missing key throws in Debug and returns the
/// key in Release. No culture check before a plural rule: the bootstrap only ever sets a shipped language, so the
/// UI culture always has a table.
/// </summary>
public static class Loc
{
    private static readonly Lazy<ResourceLoader> Loader = new(() => new ResourceLoader());

    public static string Get(string key) => Lookup(key);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Lookup(key), args);

    public static string Plural(string key, long n, params object?[] args)
    {
        var value = TryGet($"{key}_{Plurals.Category(CultureInfo.CurrentUICulture, n)}")
            ?? Lookup($"{key}_{Plurals.Category(CultureInfo.InvariantCulture, n)}");
        return string.Format(CultureInfo.CurrentCulture, value, [n, .. args]);
    }

    private static string? TryGet(string key)
    {
        try
        {
            var s = Loader.Value.GetString(key);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        catch { return null; } // MRT reports a missing key as an empty string or a COM error, depending on the path
    }

    private static string Lookup(string key)
    {
        if (TryGet(key) is { } s) return s;
#if DEBUG
        throw new KeyNotFoundException(key);
#else
        return key;
#endif
    }
}
```

- [ ] **Step 5: Run the guard tests, then the full suite.** Expected: all pass.
- [ ] **Step 6: Build and run the App live.** Read the constraints first.
  1. Check that the App is not running, then build to `dist/l3b-app` (a clean folder). Expected: the build succeeds,
     and `resources.pri` sits next to `ModManager.App.exe`.
  2. Back up `%APPDATA%\ModManagerBuilder\app-settings.json` to the scratchpad. Each run below is: write the case,
     start the exe, wait until the library shows (`LibrarySearchBox` through UIA), close it through
     `WindowPattern.Close()`, then compare the size of `%LOCALAPPDATA%\ModManagerBuilder\app-errors.log` with its size
     before. In a `finally`, copy the backup back and diff it against the original.
  3. The cases: no `language` key; `"language": "en-US"`; `"de-DE"`; `"xx-garbage"`; and the whole file replaced by
     `{ not json`. Expected for each: the App starts in English, and the log gains no `language` entry. Write the
     results in the ledger, one line per case.
  4. Confirm by reading `Program.cs` that no path writes `""` to either override.
- [ ] **Step 7: Smoke entries** in `docs/smoke-tests/pending.md`, under a heading `## The language bootstrap (L3b)`:
  - The Velopack and Store builds each start with no key, with `"en-US"`, with `"de-DE"` and with `"xx-garbage"`.
  - On the Store build, run once with `"de-DE"`, then remove the key and run again. Expected: English both times, and
    the App starts both times (trap 3 is not hit).
- [ ] **Step 8: Commit.** `feat(globalization): the language bootstrap, Loc and an empty Resources.resw`

### Task 4: Three lists that agree, and the built manifest checked in CI

**Files:**
- Modify: `src/ModManager.App/Package.appxmanifest` (`x-generate` → `en-US`)
- Modify: `src/ModManager.App/ModManager.App.csproj` (a `ShippedUiLanguage` item group; `TrimWinUiLanguages` reads it)
- Create: `tests/ModManager.Tests/Globalization/ShippedLanguagesAgreeTests.cs`
- Create: `scripts/check-store-languages.ps1`
- Modify: `.github/workflows/release-msstore.yml` (a step after "Verify Store seal")
- Modify: `docs/release-msstore.md` (the paragraph that says to leave `x-generate`)

**Interfaces:**
- Consumes: `UiLanguage.Shipped` (Task 1).

- [ ] **Step 1: Write the failing test.** `ShippedLanguagesAgreeTests.The_shipped_list_the_manifest_and_the_trim_agree`:
  - Read `Package.appxmanifest` with `XDocument`. Take every `Resource` element's `Language` attribute, under any
    namespace (`Descendants().Where(e => e.Name.LocalName == "Resource")`).
  - Read the App csproj with `XDocument`. Take every `ShippedUiLanguage` element's `Include` attribute.
  - Compare both with `UiLanguage.Shipped` as sets, ignoring case. The floor: each list is not empty, and no
    manifest value is `x-generate`.

  Use the `RepoRoot()` walk from `GlobalizationModeTests`. Run it. Expected: FAIL (the manifest says `x-generate`, and
  the csproj has no items).
- [ ] **Step 2: Pin the lists.**
  - Manifest: `<Resource Language="en-US" />`, with an XML comment above it:
    `<!-- The UI languages 626 ships, never x-generate (L1 trap 1). Must equal UiLanguage.Shipped and ShippedUiLanguage. -->`
  - csproj, in a new `ItemGroup` before `TrimWinUiLanguages`:
    `<ShippedUiLanguage Include="en-US" />`, with a comment naming the same three lists.
  - `TrimWinUiLanguages` becomes:

```xml
  <Target Name="TrimWinUiLanguages" AfterTargets="Publish">
    <PropertyGroup>
      <_MuiKeep>@(ShippedUiLanguage->'$(PublishDir)%(Identity)\**\*.mui')</_MuiKeep>
    </PropertyGroup>
    <ItemGroup>
      <_MuiFile Include="$(PublishDir)**\*.mui" Exclude="$(_MuiKeep)" />
    </ItemGroup>
    <RemoveDir Directories="@(_MuiFile->'%(RootDir)%(Directory)'->Distinct())" Condition="'@(_MuiFile)' != ''" />
  </Target>
```

  Update the comment above it: the trim keeps every shipped UI language (L1 trap 4).
- [ ] **Step 3: Run the test.** Expected: PASS.
- [ ] **Step 4: Prove the trim still keeps English and drops the rest.** The App is not running. Run
  `dotnet publish src/ModManager.App/ModManager.App.csproj -c Release -r win-x64 -p:Platform=x64 --artifacts-path dist/l3b-pub`.
  List the folders that hold `.mui` files under the publish folder. Expected: only `en-us`. If the publish fails for a
  reason unrelated to the trim, run `scripts/build-velopack-release.ps1`'s publish line instead, into `dist/`, and
  ledger it.
- [ ] **Step 5: Write `scripts/check-store-languages.ps1`.**
  - Parameters: `-OutputRoot` (default `src/ModManager.App/bin`) and `-ManifestPath` (optional, a file to check
    directly).
  - Without `-ManifestPath`, find the newest `AppxManifest.xml` under `-OutputRoot` whose path holds `Store`,
    matched case-insensitively: an `--artifacts-path` build lower-cases the configuration (`.../store_x64/` style),
    while CI's plain build writes `bin/x64/Store/`. None found
    is a failure (exit 1, "no built Store manifest found; the check would be vacuous"), never a pass.
  - Read its `Resource` `Language` values and the csproj's `ShippedUiLanguage` items. Compare them as sets, ignoring
    case. On a mismatch, print both lists and exit 1. Otherwise print them and exit 0.
- [ ] **Step 6: Run the script for real.** The App is not running. Build the Store configuration:
  `dotnet build src/ModManager.App/ModManager.App.csproj -c Store -p:Platform=x64 --artifacts-path dist/l3b-store`.
  Then run `pwsh scripts/check-store-languages.ps1 -OutputRoot dist/l3b-store/bin`. Expected: exit 0, with `EN-US` on
  both sides. Then copy that manifest to the scratchpad, add a `<Resource Language="de-DE" />` to the copy, and run
  with `-ManifestPath <copy>`. Expected: exit 1. Ledger both runs.
- [ ] **Step 7: Wire it into CI.** In `release-msstore.yml`, after "Verify Store seal", add:

```yaml
      - name: Verify Store languages
        # The built manifest must declare exactly the shipped UI languages (L1 trap 1: x-generate declared German
        # the moment one German key existed). The suite pins the source lists; only the built package can show this.
        shell: pwsh
        run: ./scripts/check-store-languages.ps1
```

- [ ] **Step 8: Rewrite the doc.** In `docs/release-msstore.md`, replace the paragraph that says the manifest reads
  `x-generate` and to leave it alone. The new text says:
  - The manifest declares exactly the UI languages 626 ships, `en-US` today, never `x-generate`.
  - `x-generate` declares a language the moment one `.resw` exists, which is the lie the table above warns about.
  - The list must equal `UiLanguage.Shipped` and the csproj's `ShippedUiLanguage` items (`ShippedLanguagesAgreeTests`),
    and CI checks the built package (`check-store-languages.ps1`).
  - A language is added to all three only with its translation (L8).

  Keep the table and the rule "Never add the second without the third."
- [ ] **Step 9: Run the full suite. Commit.** `build(store): pin the declared UI languages and check the built manifest`

### Task 5: The 6 fences

**Files:**
- Create: `tests/ModManager.Tests/Text/XamlProseScanner.cs`, `tests/ModManager.Tests/Text/XamlProseFenceTests.cs`,
  `tests/ModManager.Tests/Text/app-xaml-prose-baseline.txt`
- Create: `tests/ModManager.Tests/Text/Catalogs.cs` (readers) and `tests/ModManager.Tests/Text/CatalogFences.cs`
  (pure checks)
- Create: `tests/ModManager.Tests/Text/CatalogFenceTests.cs`
- Create: `.claude/rules/app-text.md`

**Interfaces:**
- Consumes: `CoreProseScanner.LooksLikeProse(string)` (exists), `Plurals.Required` (exists).
- Produces, for L3c and L6:
  - `XamlProseScanner.Count(string xaml) → int`
  - `Catalogs.ReadTable(string path) → IReadOnlyDictionary<string, string>`
  - `Catalogs.AppCultures(string repoRoot)` and `Catalogs.CoreCultures(string repoRoot)`, each
    `→ IReadOnlyDictionary<string /*culture*/, IReadOnlyDictionary<string, string>>`, English under `"en-US"`
  - `CatalogFences.UidsWithoutKeys`, `.MissingKeys`, `.TokenMismatches`, `.MissingPluralForms` and `.TranslatedNouns`,
    each `→ IReadOnlyList<string>` of problems

- [ ] **Step 1: Write the fixture tests first** in `CatalogFenceTests` and `XamlProseFenceTests`. Every fence gets one
  passing fixture and one planted failure. All fixtures are in-memory dictionaries or strings, except fence 3's disk
  floor, which builds a temp folder under `Path.GetTempPath()` and deletes it in a `finally`.
  1. **XAML prose.** These must count 1 each:
     - `<TextBlock Text="Show tips again" />`
     - `<Button AutomationProperties.Name="Open the guide" />`
     - `<ContentDialog CloseButtonText="Not now please" />`
     - `<TextBlock>Two words here</TextBlock>`
     - `<Run>Made by people</Run>`
     - `<Hyperlink>the license text</Hyperlink>`

     These must count 0:
     - `<TextBlock Text="{x:Bind Name}" />`
     - `<TextBlock Text="OK" />`
     - `<TextBlock x:Uid="Foo" />`
     - `<Border Tag="Not a display attribute" />`

     Wrap each in a root `<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">`.
  2. **`x:Uid` keys.** Uids `["Save", "Cancel"]` with keys `["Save.Content", "Cancel.Content"]` give no problems.
     `["Save", "Cancle"]` gives one problem naming `Cancle`.
  3. **Missing keys.** English `{A, B}` with `de-DE {A}` gives one problem naming `de-DE` and `B`. With
     `de-DE {A, B, C}` it gives one naming `C` (an extra key is a problem too). The disk floor: write
     `Strings/en-US/Resources.resw` with 2 keys and `Strings/de-DE/Resources.resw` with 1 into a temp root, and
     `Catalogs.AppCultures(root)` plus `MissingKeys` must report it. This proves cultures come from the disk, not a
     list.
  4. **Tokens.** English `"{0} of {1}"` with German `"{0} von"` gives one problem. `"{1} von {0}"` gives none (order is
     free). `"{0:N0} items"` with `"{0} Dinge"` gives one (whole tokens, ruling 5). `"{{literal}}"` is not a token.
  5. **Plural forms.** English `Mods_one`/`Mods_other` with `ru-RU` holding `Mods_one`, `Mods_many` gives one problem
     naming `Mods_few`. A culture whose language is not in `Plurals.Required` (`fr-FR`) gives one problem saying its
     plural rule is missing.
  6. **Product nouns.** English `"Sign in to Nexus Mods"` with German `"Bei Nexus Mods anmelden"` gives none.
     English `"Open Steam"` with German `"Dampf öffnen"` gives one naming `Steam`.
- [ ] **Step 2: Run them.** Expected: build failure.
- [ ] **Step 3: Write the scanner, the readers and the checks.**
  - **`XamlProseScanner.Count`:** parse with `XDocument.Parse`, and walk `Descendants()`.
    - Count an attribute when its local name (the part after the last `:`, with the owner kept, as in
      `AutomationProperties.Name`) is one of:
      - `Text`, `Content`, `Header`, `Title`, `PlaceholderText`, `Description`;
      - `ToolTipService.ToolTip`, `AutomationProperties.Name`, `AutomationProperties.HelpText`;
      - `PrimaryButtonText`, `SecondaryButtonText`, `CloseButtonText`.
    - Also count the element text of `TextBlock`, `Run` and `Hyperlink`: their direct `XText` nodes, joined.
    - In both cases the value must not start with `{` and must pass `CoreProseScanner.LooksLikeProse`.
    - Use the attribute's `Name.LocalName`. An attached property such as `AutomationProperties.Name` has no XML
      namespace, so its local name is the whole dotted string.
  - **`XamlProseFenceTests`:** apply the same per-file baseline equality as `CoreProseFenceTests`, over every `.xaml`
    under `src/ModManager.App`, skipping `obj` and `bin`.
    - Paths are repo-relative with `/`, and the file is `app-xaml-prose-baseline.txt`. Support
      `MMB_UPDATE_BASELINE=1` the same way.
    - The floor: at least 20 files scanned, and the sum over the baseline is greater than 0. That sum is today's
      truth, and L5 drives it to 0. When it reaches 0, it gets the same exempt-file floor Core has.
  - **`Catalogs`:**
    - `ReadTable` reads `root/data[@name]/value` with `XDocument`.
    - `AppCultures` lists the folders under `src/ModManager.App/Strings` that hold a `Resources.resw`.
    - `CoreCultures` maps `CoreStrings.resx` to `"en-US"` and each `CoreStrings.<culture>.resx` to `<culture>`.
  - **`CatalogFences`:**
    - `UidsWithoutKeys(uids, englishKeys)`: every uid has at least one key that starts with `uid + "."`.
    - `MissingKeys(english, cultures)`: set equality in both directions, per culture other than `en-US`.
    - `TokenMismatches(english, cultures)`: for keys present in both, compare the multisets of
      `\{\d+(?:[,:][^{}]*)?\}` after removing `{{` and `}}`.
    - `MissingPluralForms(english, cultures)`: a family is every English key that ends in `_one` or `_other`, with
      that suffix removed. For each family, the culture holds `<family>_<category>` for every category in
      `Plurals.Required[TwoLetterISOLanguageName]`. A culture not in `Required` is one problem.
    - `TranslatedNouns(english, cultures)` uses the spec's 23 nouns, in this order: Nexus Mods, Nexus, Steam, Xbox,
      Game Pass, Microsoft Store, EA app, Discord, Claude Code, Claude Desktop, Claude, MCP, 626, UE4SS, Mod Engine 2,
      BepInEx, MelonLoader, SMAPI, ReShade, Vortex, MO2, Mica, Acrylic. A noun in the English value must appear in
      the translation, case-sensitive.
- [ ] **Step 4: The real-tree tests.**
  - Fence 1: the baseline test above. Generate the baseline once with `MMB_UPDATE_BASELINE=1`, then read it. Every
    count should be plausible: Settings is about 77, per the spec. Ledger the total.
  - Fence 2: every `x:Uid` in every `.xaml` against `Catalogs.AppCultures(root)["en-US"]`. Assert also that the en-US
    table exists. Today that is 0 uids and 0 keys, and the fixtures are the floor.
  - Fences 3 to 6: run each check on `AppCultures` and on `CoreCultures`, and assert no problems. Assert also that
    `CoreCultures` holds `en-US` with more than 500 keys, and `AppCultures` holds `en-US`.
- [ ] **Step 5: Run the fence tests, then the full suite.** Expected: all pass.
- [ ] **Step 6: Write `.claude/rules/app-text.md`**, 20 to 30 lines, the App sibling of `core-text.md`:
  - Text a person reads in the App comes from `Strings/en-US/Resources.resw`. XAML uses `x:Uid`, with keys
    `<Uid>.<Property>`. An attached property's key is `<Uid>.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name`
    (L3c proves it).
  - Code uses `Loc.Get/Format/Plural`. A code key is `<Surface>_<Thing>`, with no dots, since dots are x:Uid's.
  - A sentence lives in the layer that composes it: Core's in `CoreStrings.resx`, the App's in `Resources.resw`.
  - Plurals are a family. Fence 5 checks every category in `Plurals.Required` per culture.
  - The 6 fences, one line each, with the test that holds each.
  - `XamlProseFenceTests` holds per-file counts at the baseline exactly. A surface PR lowers its line in the same
    commit, and never adds one.
  - Product nouns stay English (fence 6). 626's feature names are translated (Este, 2026-12-14).
  - A new language goes into `UiLanguage.Shipped`, the manifest and `ShippedUiLanguage` together, with its tables.
  - `AutomationId`s are identity and never move to a table.

  Stage it with `git add -f`.
- [ ] **Step 7: Commit.** `test(app-text): six fences, with planted fixtures, before the first translation`

### Task 6: Docs

- [ ] **Step 1: Spec.** In *Order of work*, mark L3b done with its plan path. Add a short result paragraph: what
  shipped, the XAML baseline total, the live cases from Task 3, and any ruling that changed the design.
- [ ] **Step 2: Roadmap.** Under L3, add an L3b line in the L3a line's format.
- [ ] **Step 3: `.claude/rules/globalization.md`.** Change the startup line from `Program.PinCultures` to
  `Program.ApplyLanguage`, with the resolved language replacing "en-US until L3b". Name `UiLanguage` and
  `ShippedLanguagesAgreeTests`.
- [ ] **Step 4: `.claude/rules/core-text.md`.** Add one line: the App's sentences follow `app-text.md`, and the
  catalog fences (3 to 6) read `CoreStrings` satellites too.
- [ ] **Step 5: Commit.** `docs(l3b): the mechanism and the fences are in`
