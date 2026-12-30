# Outside activation, slices 1 and 2: the activation layer and desktop icons. Implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

> **2026-12-29 correction:** the scheme is `mod626`, not `626mod`. A URL scheme cannot start with a digit (`Uri.CheckSchemeName("626mod")` is false on .NET 10), so every `626mod` below reads `mod626`.

**Goal:** A desktop icon puts a game in its Modded or Vanilla state and starts it, with no 626 window unless 626
needs the person. Under it sits an activation layer that `nxm://` (slices 3 and 4, a later plan) will reuse.

**Architecture:**
- Core gets three pure units: `ActivationRequest` (parse a `mod626:` or `nxm:` URL), `IconPlay` (decide what a Play
  request does, before anything moves), and `DesktopIcon` (the `.url` file's name and text).
- The App gets the `mod626:` registration (manifest on the Store build, HKCU on Velopack), an always-on handoff of
  activations to the running 626, a hidden start, and `ActivationRouter`, which runs a request.
- **The decision comes first.** `IconPlay.Decide` predicts every gate (Patch Day, ban-risk, the save offer, Steam,
  a required launcher) from facts the App reads. If any gate would ask, 626 shows its window and runs the game
  view's own flow, which asks. Only a request with no question runs hidden, so the hidden path never opens a dialog.
- The running-game check moves into the shared Play paths, so the window's own buttons get it too.

**Tech Stack:** .NET 10, WinUI 3 / WinAppSDK 2.1.3 (`AppInstance`), Velopack 0.0.1298, xUnit, PowerShell UIA
(`scripts/uia-lib.ps1`).

**Spec:** `docs/superpowers/specs/2026-12-29-outside-activation-design.md`, sections 1, 2 and 4. Also
`.claude/rules/app-text.md`, `core-text.md`, `automation-ids.md`, `language-switch.md` (the single-instance key)
and `globalization.md`.

## Global Constraints

- Never run bare `dotnet test` or `dotnet build` at the repo root. Tests:
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. App:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.32.0`.
- Work in a worktree (`git worktree add <path> -b feat/outside-activation master`, then
  `git submodule update --init --recursive`). Never build the App while `ModManager.App` runs. Never kill
  `ModManager.App` or `ModManager.Mcp`; close the App through UIA `WindowPattern.Close()`. After any XAML or `.resw`
  edit, delete the App's `obj` and `bin` before building.
- Tests never touch the real `%APPDATA%`, `%LOCALAPPDATA%`, Desktop or `HKCU`. Core takes folders as parameters. The
  registry adapter is App-only and is exercised only by the live smoke.
- Every user-facing sentence: App text in `src/ModManager.App/Strings/en-US/Resources.resw` through `x:Uid` or `Loc`;
  Core text in `CoreStrings.resx` through `CoreText`. de-DE, ru-RU and zh-Hans translations land in the same PR
  (fence 8, Task 10).
- Every new interactive control ships with its `AutomationId` (`automation-ids.md`).
- On-disk JSON is camelCase. This plan adds no new JSON shape; if a task finds it needs one, it adds a round-trip test
  and a line in `camelcase-json-on-disk.md`.
- Live runs: back up `games.json` and `app-settings.json` first and restore them after. Use the fixture game
  (Task 11), never a real game. Never launch Este's real games. Never change Este's activeGameId outside the
  fixture run, and restore it after. Never run Safe Clear.
- The single-instance key rule (L8a) stands: the key is released only when 626 quits, and never unregistered and
  registered again in one process.
- Commits: conventional (`feat(activation)`, `feat(icons)`, `test(...)`), ending
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>` (Sonnet workers: `Claude Sonnet 5.5`).

## Review Focus

1. **A hidden 626 that never exits or never shows.** Every path out of a hidden start ends in either a shown window
   or an exit. Task 8 owns the watchdog and its tests of `HiddenStartPolicy`.
2. **Two 626 processes over one `games.json`.** With close-to-tray off, an icon click while 626 is open must hand the
   request to the open 626. Task 4 owns it; the smoke in Task 11 runs both tray settings.
3. **Moving files under a running game.** Row 2 of `IconPlay` and the shared-path guard (Task 5). The guard's test
   runs through the decider, and the smoke clicks an icon with the fixture exe running.
4. **A hostile or broken URL.** A link from a web page can reach `mod626:` too. Task 1's parser tests take traversal,
   huge input, bad modes and other schemes; nothing from a URL is ever a path.
5. **An icon for a game that changed.** The game was removed, renamed, or lost its vanilla target. Rows 1 and 4 of
   `IconPlay` (Task 6) and the dialog's replace warning (Task 9).

## File map

| File | Task | Responsibility |
|---|---|---|
| `src/ModManager.Core/Activation/ActivationRequest.cs` | 1 | Parse a URL or an argument list into a request. |
| `src/ModManager.Core/Activation/ProtocolRegistration.cs` | 2 | The HKCU key layout and command text (pure). |
| `src/ModManager.App/Services/ProtocolRegistrar.cs` | 2 | Writes and removes HKCU keys (unpackaged only). |
| `src/ModManager.App/Program.cs` | 2, 4 | Velopack hooks; activation handoff. |
| `src/ModManager.App/Package.appxmanifest` | 3 | `uap10:Protocol` for `mod626`. |
| `src/ModManager.App/App.xaml.cs` | 4, 8 | Hidden start; the `Activated` handler routes URLs. |
| `src/ModManager.App/MainWindow.xaml.cs` | 4, 8, 9 | Hidden window, `ShowForRequest`, the menu item. |
| `src/ModManager.App/ViewModels/MainViewModel.cs` | 5, 8 | Running-game guard; `PlayInModeAsync`; launch-check completion. |
| `src/ModManager.Core/Activation/IconPlay.cs` | 6 | The Play request's order (pure). |
| `src/ModManager.Core/Activation/DesktopIcon.cs` | 7 | The `.url` file name and text; atomic write. |
| `src/ModManager.App/Services/ActivationRouter.cs` | 8 | Runs a request: decide, then hidden or shown. |
| `src/ModManager.App/DesktopIconsDialog.xaml(.cs)` | 9 | The "Make desktop icons" dialog. |
| `docs/l10n/<culture>/app.json`, `Strings/<culture>/Resources.resw` | 10 | Translations. |
| `scripts/smoke-desktop-icons.ps1`, `docs/smoke-tests/pending.md` | 11 | Live smoke. |

Interfaces between tasks: Task 1 produces `ActivationRequest`, `PlayRequest`, consumed by Tasks 4 and 8. Task 2
produces `ProtocolRegistration.AppScheme`, consumed by Tasks 3 and 7. Task 5 produces `PlayGuard` and
`MainVm_GameRunningNothingMoved`, consumed by Task 8. Task 6 produces `IconPlay.Decide`, consumed by Task 8. Task 7
produces `DesktopIcon`, consumed by Task 9.

---

## Slice 1: the activation layer

### Task 1: `ActivationRequest`

**Files:**
- Create: `src/ModManager.Core/Activation/ActivationRequest.cs`
- Test: `tests/ModManager.Tests/Activation/ActivationRequestTests.cs`

**Interfaces:**
- Produces: `abstract record ActivationRequest`; `sealed record PlayRequest(string GameId, LaunchMode Mode)`;
  `sealed record NexusDownloadRequest(string Domain, long ModId, long FileId, string Key, long Expires, long? UserId)`;
  `static ActivationRequest? ActivationRequest.Parse(string? url)` (null for anything not understood);
  `static string? ActivationRequest.UrlIn(IEnumerable<string> args)`;
  `static string? ActivationRequest.UrlInCommandLine(string? commandLine)`; `const int MaxLength = 2048`.

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class ActivationRequestTests
{
    [Theory]
    [InlineData("mod626://play/elden-ring?mode=modded", "elden-ring", LaunchMode.Modded)]
    [InlineData("mod626://play/elden-ring?mode=vanilla", "elden-ring", LaunchMode.Vanilla)]
    [InlineData("626MOD://play/ace-combat-8-wings-of-theve?mode=MODDED", "ace-combat-8-wings-of-theve", LaunchMode.Modded)]
    [InlineData("mod626://play/game-2/?mode=vanilla", "game-2", LaunchMode.Vanilla)]
    public void A_play_link_names_the_game_and_the_mode(string url, string id, LaunchMode mode)
        => Assert.Equal(new PlayRequest(id, mode), ActivationRequest.Parse(url));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://play/elden-ring?mode=modded")]
    [InlineData("mod626://play/elden-ring")]
    [InlineData("mod626://play/elden-ring?mode=both")]
    [InlineData("mod626://play/?mode=modded")]
    [InlineData("mod626://launch/elden-ring?mode=modded")]
    [InlineData("mod626://play/..%2F..%2Fwindows?mode=modded")]
    [InlineData("mod626://play/../x?mode=modded")]
    [InlineData("mod626://play/Elden Ring?mode=modded")]
    [InlineData("mod626://play/C:\\x?mode=modded")]
    [InlineData("mod626://play/elden-ring/extra?mode=modded")]
    public void Anything_else_is_not_understood(string? url) => Assert.Null(ActivationRequest.Parse(url));

    [Fact]
    public void A_link_past_the_length_cap_is_not_understood()
        => Assert.Null(ActivationRequest.Parse("mod626://play/" + new string('a', ActivationRequest.MaxLength) + "?mode=modded"));

    [Fact]
    public void A_Nexus_link_carries_its_ids_key_and_expiry()
        => Assert.Equal(new NexusDownloadRequest("skyrimspecialedition", 266, 444038, "AbC-12_x", 1798600000, 4242),
            ActivationRequest.Parse("nxm://skyrimspecialedition/mods/266/files/444038?key=AbC-12_x&expires=1798600000&user_id=4242"));

    [Fact]
    public void A_Nexus_link_without_a_user_id_still_reads()
        => Assert.Equal(new NexusDownloadRequest("eldenring", 1, 2, "k", 3, null),
            ActivationRequest.Parse("nxm://eldenring/mods/1/files/2?key=k&expires=3"));

    [Theory]
    [InlineData("nxm://eldenring/mods/1/files/2?expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/2?key=k")]
    [InlineData("nxm://eldenring/mods/x/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/-2?key=k&expires=3")]
    [InlineData("nxm://eldenring/mods/1/files/2?key=k&expires=soon")]
    [InlineData("nxm://elden ring/mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://../mods/1/files/2?key=k&expires=3")]
    [InlineData("nxm://eldenring/collections/abc/revisions/3")]
    public void A_broken_Nexus_link_is_not_understood(string url) => Assert.Null(ActivationRequest.Parse(url));

    [Fact]
    public void The_url_is_found_in_an_argument_list_and_Velopack_arguments_are_ignored()
    {
        Assert.Equal("mod626://play/a?mode=modded", ActivationRequest.UrlIn(["--veloapp-firstrun", "mod626://play/a?mode=modded"]));
        Assert.Null(ActivationRequest.UrlIn(["--veloapp-install", "1.0.0"]));
        Assert.Null(ActivationRequest.UrlIn([]));
    }

    [Theory]
    [InlineData("\"C:\\626\\ModManager.App.exe\" \"mod626://play/a?mode=vanilla\"", "mod626://play/a?mode=vanilla")]
    [InlineData("mod626://play/a?mode=vanilla", "mod626://play/a?mode=vanilla")]
    [InlineData("\"nxm://eldenring/mods/1/files/2?key=k&expires=3\"", "nxm://eldenring/mods/1/files/2?key=k&expires=3")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_url_is_found_in_a_redirected_command_line(string? line, string? url)
        => Assert.Equal(url, ActivationRequest.UrlInCommandLine(line));
}
```

- [ ] **Step 2: Run and watch it fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~ActivationRequestTests`
Expected: FAIL, `CS0246` (the namespace `ModManager.Core.Activation` does not exist).

- [ ] **Step 3: Implement**

```csharp
using System.Text.RegularExpressions;

namespace ModManager.Core.Activation;

/// <summary>A request that arrived from outside 626 as a URL: a desktop icon's <c>mod626:</c> link or a Nexus
/// <c>nxm:</c> link (spec 2026-12-29-outside-activation-design, section 1). Pure. Nothing in a URL is ever used as a
/// path: a game id is a registry lookup key, and a Nexus domain is matched against the registered games.</summary>
public abstract record ActivationRequest
{
    public const int MaxLength = 2048;
    public const string AppScheme = "mod626"; // not-prose: a URL scheme
    public const string NexusScheme = "nxm"; // not-prose: a URL scheme

    // A registry id: what Slugify and UniqueId produce, plus '.' and '_' for older entries. Never a path separator.
    private static readonly Regex GameId = new("^[a-z0-9][a-z0-9._-]{0,99}$", RegexOptions.CultureInvariant);
    private static readonly Regex Domain = new("^[a-z0-9][a-z0-9-]{0,79}$", RegexOptions.CultureInvariant);

    public static ActivationRequest? Parse(string? url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > MaxLength) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme.Equals(AppScheme, StringComparison.OrdinalIgnoreCase)) return ParsePlay(uri);
        if (uri.Scheme.Equals(NexusScheme, StringComparison.OrdinalIgnoreCase)) return ParseNexus(uri);
        return null;
    }

    private static ActivationRequest? ParsePlay(Uri uri)
    {
        if (!uri.Host.Equals("play", StringComparison.OrdinalIgnoreCase)) return null; // not-prose: a URL host
        // OriginalString, not the normalized path: Uri collapses "../" and decodes "%2F", which would let a hostile
        // link pass the id check. The raw segment must already be a plain id.
        var raw = RawPath(uri.OriginalString).Trim('/');
        if (raw.Contains('/') || !GameId.IsMatch(raw)) return null;
        var mode = Query(uri, "mode")?.ToLowerInvariant() switch // not-prose: a query key
        {
            "modded" => LaunchMode.Modded, // not-prose: a query value
            "vanilla" => LaunchMode.Vanilla, // not-prose: a query value
            _ => (LaunchMode?)null,
        };
        return mode is { } m ? new PlayRequest(raw, m) : null;
    }

    private static ActivationRequest? ParseNexus(Uri uri)
    {
        var domain = uri.Host.ToLowerInvariant();
        if (!Domain.IsMatch(domain)) return null;
        var parts = RawPath(uri.OriginalString).Trim('/').Split('/');
        if (parts.Length != 4 || parts[0] != "mods" || parts[2] != "files") return null; // not-prose: URL path segments
        if (!PositiveLong(parts[1], out var modId) || !PositiveLong(parts[3], out var fileId)) return null;
        var key = Query(uri, "key"); // not-prose: a query key
        if (string.IsNullOrEmpty(key) || !long.TryParse(Query(uri, "expires"), System.Globalization.NumberStyles.None, // not-prose: a query key
                System.Globalization.CultureInfo.InvariantCulture, out var expires)) return null;
        long? userId = PositiveLong(Query(uri, "user_id"), out var u) ? u : null; // not-prose: a query key
        return new NexusDownloadRequest(domain, modId, fileId, key, expires, userId);
    }

    /// <summary>The path as written, between the authority and the query, never decoded.</summary>
    private static string RawPath(string original)
    {
        var afterScheme = original.IndexOf("://", StringComparison.Ordinal);
        if (afterScheme < 0) return "";
        var rest = original[(afterScheme + 3)..];
        var q = rest.IndexOf('?');
        if (q >= 0) rest = rest[..q];
        var slash = rest.IndexOf('/');
        return slash < 0 ? "" : rest[slash..];
    }

    private static string? Query(Uri uri, string name)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            if (pair[..eq].Equals(name, StringComparison.OrdinalIgnoreCase)) return Uri.UnescapeDataString(pair[(eq + 1)..]);
        }
        return null;
    }

    private static bool PositiveLong(string? s, out long value)
        => long.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value) && value > 0;

    /// <summary>The first argument that is a mod626: or nxm: URL. Velopack's own arguments never are.</summary>
    public static string? UrlIn(IEnumerable<string> args)
        => args.FirstOrDefault(a => IsOurScheme(a.Trim('"')))?.Trim('"');

    /// <summary>The URL inside a redirected activation's command line (WinAppSDK hands it over as one string).</summary>
    public static string? UrlInCommandLine(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return null;
        foreach (var token in Tokens(commandLine)) if (IsOurScheme(token)) return token;
        return null;
    }

    private static IEnumerable<string> Tokens(string line)
    {
        var i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && line[i] == ' ') i++;
            if (i >= line.Length) yield break;
            int end;
            if (line[i] == '"') { end = line.IndexOf('"', i + 1); if (end < 0) end = line.Length; yield return line[(i + 1)..end]; i = end + 1; }
            else { end = line.IndexOf(' ', i); if (end < 0) end = line.Length; yield return line[i..end]; i = end; }
        }
    }

    private static bool IsOurScheme(string s)
        => s.StartsWith(AppScheme + ":", StringComparison.OrdinalIgnoreCase)
           || s.StartsWith(NexusScheme + ":", StringComparison.OrdinalIgnoreCase);
}

public sealed record PlayRequest(string GameId, LaunchMode Mode) : ActivationRequest;

public sealed record NexusDownloadRequest(string Domain, long ModId, long FileId, string Key, long Expires, long? UserId)
    : ActivationRequest;
```

- [ ] **Step 4: Run and watch it pass**

Run: same filter. Expected: PASS, every case. If `Uri.TryCreate` rejects a case the tests expect to read (a host with
digits first, `mod626` as a scheme), fix `Parse` without loosening the id rules, and say so in the report.

- [ ] **Step 5: Run the Core fences**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreProseFence|FullyQualifiedName~CorePurity"`
Expected: PASS. Every literal above is marked `// not-prose` or is a regex.

- [ ] **Step 6: Commit** — `feat(activation): parse mod626: and nxm: links`

### Task 2: `mod626:` registration on the Velopack build

**Files:**
- Create: `src/ModManager.Core/Activation/ProtocolRegistration.cs`
- Create: `src/ModManager.App/Services/ProtocolRegistrar.cs`
- Modify: `src/ModManager.App/Program.cs` (Velopack hooks; startup self-heal)
- Test: `tests/ModManager.Tests/Activation/ProtocolRegistrationTests.cs`

**Interfaces:**
- Consumes: `ActivationRequest.AppScheme` (Task 1).
- Produces: `ProtocolRegistration.KeyPath(string scheme)`, `.Command(string exe)`, `.IsOurs(string? command, string exe)`,
  `.FriendlyName(string scheme)`; App `ProtocolRegistrar.EnsureRegistered(string scheme)` and `.Remove(string scheme)`.

- [ ] **Step 1: Failing tests**

```csharp
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class ProtocolRegistrationTests
{
    [Fact]
    public void The_key_lives_under_the_current_users_classes()
        => Assert.Equal(@"Software\Classes\mod626", ProtocolRegistration.KeyPath("mod626"));

    [Fact]
    public void The_command_quotes_the_exe_and_passes_the_url_as_one_argument()
        => Assert.Equal("\"C:\\Users\\a b\\626\\current\\ModManager.App.exe\" \"%1\"",
            ProtocolRegistration.Command(@"C:\Users\a b\626\current\ModManager.App.exe"));

    [Theory]
    [InlineData("\"C:\\626\\current\\ModManager.App.exe\" \"%1\"", true)]
    [InlineData("\"c:\\626\\CURRENT\\modmanager.app.exe\" \"%1\"", true)]
    [InlineData("\"C:\\Vortex\\Vortex.exe\" -d \"%1\"", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_registration_is_ours_only_when_it_starts_our_exe(string? command, bool ours)
        => Assert.Equal(ours, ProtocolRegistration.IsOurs(command, @"C:\626\current\ModManager.App.exe"));
}
```

- [ ] **Step 2: Watch it fail** (`CS0103`, no `ProtocolRegistration`).

- [ ] **Step 3: Core**

```csharp
namespace ModManager.Core.Activation;

/// <summary>How a protocol is registered for the current user on the Velopack build (HKCU\Software\Classes). Pure; the
/// App's ProtocolRegistrar writes it. The Store build declares its protocols in Package.appxmanifest instead, because
/// a packaged app's HKCU writes land in a virtual hive (RoRoRo, 2026-08-30).</summary>
public static class ProtocolRegistration
{
    public static string KeyPath(string scheme) => @"Software\Classes\" + scheme; // not-prose: a registry path
    public static string Command(string exe) => "\"" + exe + "\" \"%1\""; // not-prose: a shell command template
    public static string FriendlyName(string scheme) => "URL:" + scheme; // not-prose: the shell's protocol label

    /// <summary>True when <paramref name="command"/> starts <paramref name="exe"/>: only then may 626 remove the key.
    /// Another manager's registration (Vortex's nxm) is never touched.</summary>
    public static bool IsOurs(string? command, string exe)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;
        var c = command.TrimStart();
        var first = c.StartsWith('"') ? c[1..Math.Max(1, c.IndexOf('"', 1))] : c.Split(' ')[0];
        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase);
    }
}
```

- [ ] **Step 4: Watch it pass.**

- [ ] **Step 5: The App adapter** (not unit-tested: it writes HKCU; the smoke covers it)

```csharp
using Microsoft.Win32;
using ModManager.Core.Activation;

namespace ModManager.App.Services;

/// <summary>Writes and removes a protocol under HKCU on the Velopack build. Never on the Store build (its manifest owns
/// the protocols) and never from a dev build (it would point the scheme at bin\Debug).</summary>
internal static class ProtocolRegistrar
{
    public static bool Applies => AgentToolService.PackageFamilyName() is null && VelopackInstalled();

    private static bool VelopackInstalled()
    {
        try { return new Velopack.UpdateManager("https://unused.invalid").IsInstalled; } // not-prose: a placeholder source
        catch { return false; }
    }

    public static void EnsureRegistered(string scheme)
    {
        var exe = Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ProtocolRegistration.KeyPath(scheme));
            using var command = key.CreateSubKey(@"shell\open\command"); // not-prose: a registry path
            if (string.Equals(command.GetValue(null) as string, ProtocolRegistration.Command(exe), StringComparison.Ordinal)) return;
            key.SetValue(null, ProtocolRegistration.FriendlyName(scheme));
            key.SetValue("URL Protocol", ""); // not-prose: a registry value name
            using (var icon = key.CreateSubKey("DefaultIcon")) icon.SetValue(null, "\"" + exe + "\",0"); // not-prose: registry
            command.SetValue(null, ProtocolRegistration.Command(exe));
        }
        catch (Exception e) { AppDiagnostics.Log("activation", e); } // not-prose: log category
    }

    /// <summary>Removes the scheme only when it still starts this exe.</summary>
    public static void Remove(string scheme)
    {
        var exe = Environment.ProcessPath;
        if (exe is null) return;
        try
        {
            using var command = Registry.CurrentUser.OpenSubKey(ProtocolRegistration.KeyPath(scheme) + @"\shell\open\command"); // not-prose: registry
            if (!ProtocolRegistration.IsOurs(command?.GetValue(null) as string, exe)) return;
            Registry.CurrentUser.DeleteSubKeyTree(ProtocolRegistration.KeyPath(scheme), throwOnMissingSubKey: false);
        }
        catch (Exception e) { AppDiagnostics.Log("activation", e); } // not-prose: log category
    }
}
```

Check how `UpdateChecker` builds its `UpdateManager` (`src/ModManager.App/Services/UpdateChecker.cs:40`) and reuse
its source string and constructor, rather than the placeholder above, if it reads `IsInstalled` the same way.

- [ ] **Step 6: Velopack hooks and the self-heal.** In `Program.Main`, replace `VelopackApp.Build().SetArgs(args).Run();`
with:

```csharp
VelopackApp.Build()
    .WithAfterInstallFastCallback(_ => ProtocolRegistrar.EnsureRegistered(ModManager.Core.Activation.ActivationRequest.AppScheme))
    .WithAfterUpdateFastCallback(_ => ProtocolRegistrar.EnsureRegistered(ModManager.Core.Activation.ActivationRequest.AppScheme))
    .WithBeforeUninstallFastCallback(_ =>
    {
        ProtocolRegistrar.Remove(ModManager.Core.Activation.ActivationRequest.AppScheme);
        ProtocolRegistrar.Remove(ModManager.Core.Activation.ActivationRequest.NexusScheme); // only if it still starts 626
    })
    .SetArgs(args)
    .Run();
```

These are the Velopack 0.0.x builder names. If 0.0.1298 names them differently, use its names and record a
`Ruling:` in the ledger. A fast callback must not show UI and must return quickly. Then, after
`RedirectedToRunningInstance` and before `Application.Start`, self-heal:
`if (ProtocolRegistrar.Applies) ProtocolRegistrar.EnsureRegistered(ActivationRequest.AppScheme);`. It writes only
when the command is missing or different, so a moved install repairs itself.

- [ ] **Step 7: Build the App, run the suite, commit** — `feat(activation): register mod626: on the Velopack build`

### Task 3: `mod626:` in the Store manifest

**Files:**
- Modify: `src/ModManager.App/Package.appxmanifest`
- Test: `tests/ModManager.Tests/Activation/StoreManifestProtocolTests.cs`

- [ ] **Step 1: Failing test**

```csharp
using System.Xml.Linq;

namespace ModManager.Tests.Activation;

public class StoreManifestProtocolTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "README.md"))) dir = dir.Parent;
        return dir!.FullName;
    }

    [Fact]
    public void The_Store_build_declares_mod626_and_passes_the_url_as_the_argument()
    {
        var doc = XDocument.Load(Path.Combine(RepoRoot(), "src", "ModManager.App", "Package.appxmanifest"));
        var protocols = doc.Descendants().Where(e => e.Name.LocalName == "Protocol").ToList();
        var ours = Assert.Single(protocols, p => (string?)p.Attribute("Name") == "mod626");
        Assert.Equal("%1", (string?)ours.Attribute("Parameters"));
        Assert.Equal("http://schemas.microsoft.com/appx/manifest/uap/windows10/10", ours.Name.NamespaceName);
    }
}
```

Use the repo-root finder `ShippedLanguagesAgreeTests` already uses, if it is shared; otherwise copy its loop.

- [ ] **Step 2: Watch it fail** (no `Protocol` element).

- [ ] **Step 3: The manifest.** Add `xmlns:uap10="http://schemas.microsoft.com/appx/manifest/uap/windows10/10"` to
`<Package>` and `uap10` to `IgnorableNamespaces`. Inside `<Application>`, after `</uap:VisualElements>`:

```xml
      <Extensions>
        <uap10:Extension Category="windows.protocol">
          <uap10:Protocol Name="mod626" Parameters="%1" />
        </uap10:Extension>
      </Extensions>
```

This is RoRoRo's proven shape (its 1.24 manifest). Update the file's header comment to say the Store build declares
one protocol, and why. `nxm` is not declared here; slice 4 adds it.

- [ ] **Step 4: Watch it pass.** Then build the Store flavor once to prove the manifest is valid:
`dotnet build src/ModManager.App/ModManager.App.csproj -c Store -p:Platform=x64 -p:Version=0.32.0` (the
configuration `docs/RELEASE.md` names for the Store package; use the exact command there). Expected: success.

- [ ] **Step 5: Commit** — `feat(activation): the Store build declares mod626:`

### Task 4: hand every activation to the running 626

**Files:**
- Modify: `src/ModManager.App/Program.cs`, `src/ModManager.App/App.xaml.cs`, `src/ModManager.App/MainWindow.xaml.cs`

**Interfaces:**
- Consumes: `ActivationRequest.UrlIn`, `UrlInCommandLine` (Task 1).
- Produces: `App.PendingActivationUrl` (string?, set by `Program` before `Application.Start`), and
  `App.ActivationReceived` (event `Action<string>` raised on the UI thread with a redirected URL). Task 8 consumes both.

- [ ] **Step 1: `Program.Main`.** Find the URL first, then decide the redirect:

```csharp
var activationUrl = ModManager.Core.Activation.ActivationRequest.UrlIn(args);
if (RedirectedToRunningInstance(force: activationUrl is not null)) return;
App.PendingActivationUrl = activationUrl;
```

and change `RedirectedToRunningInstance` to:

```csharp
/// <summary>True when another 626 holds the "main" key and was handed this activation, so this process exits. The
/// first 626 to start claims the key whatever the tray setting, so an icon or a link can always find it (spec section
/// 1). A plain second start with close-to-tray off still opens a second window, as before; an activation never does.</summary>
private static bool RedirectedToRunningInstance(bool force)
{
    AppInstance main;
    AppActivationArguments activation;
    try
    {
        main = AppInstance.FindOrRegisterForKey(App.InstanceKey);
        if (main.IsCurrent) return false;
        if (!force && !new ModManager.App.Services.AppSettingsService().CloseToTray) return false;
        activation = AppInstance.GetCurrent().GetActivatedEventArgs();
    }
    catch
    {
        return false;
    }
    // ... the rest unchanged (AllowSetForegroundWindow, RedirectActivationToAsync, return true).
}
```

- [ ] **Step 2: `ApplyCloseToTray` keeps its `FindOrRegisterForKey` call.** It is now a no-op for the first 626,
which already holds the key, and still claims it for a window whose process started second. Update the comment there
and at `ReleaseInstanceKey` to say the key belongs to the first 626, not to the tray.

- [ ] **Step 3: `App.OnLaunched`'s `Activated` handler.** Replace the handler body:

```csharp
Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().Activated += (_, e) =>
{
    var url = e.Kind switch
    {
        Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Launch =>
            ModManager.Core.Activation.ActivationRequest.UrlInCommandLine(
                (e.Data as Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs)?.Arguments),
        Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Protocol =>
            (e.Data as Windows.ApplicationModel.Activation.IProtocolActivatedEventArgs)?.Uri?.OriginalString,
        _ => null,
    };
    if (MainWindow is not global::ModManager.App.MainWindow current) return;
    current.DispatcherQueue.TryEnqueue(() =>
    {
        if (url is null) current.ShowFromTray();
        else ActivationReceived?.Invoke(url);
    });
};
```

Add to `App`: `public static string? PendingActivationUrl { get; set; }` and
`public static event Action<string>? ActivationReceived;`. Until Task 8 subscribes, a redirected URL does nothing
visible; that is expected for this task.

- [ ] **Step 4: Live check, both tray settings.** Close 626. Build Debug x64. Back up `app-settings.json`.
1. Close-to-tray off: start the Debug exe. Start it again with `"mod626://play/x?mode=modded"` as its argument
   (`Start-Process <exe> -ArgumentList '"mod626://play/x?mode=modded"'`). Expected: the second process exits within 10
   s (`Get-Process ModManager.App` shows one), and the first window stays as it was.
2. Start it a third time with no argument. Expected: a second window opens, as today.
3. Close-to-tray on: close both, start once, hide to tray, start again with no argument. Expected: the tray window
   comes back, as today.
4. Restore `app-settings.json`. Record the four results in the task report.

- [ ] **Step 5: Run the language-switch smoke**, since the key's owner changed:
`pwsh scripts/smoke-language-switch.ps1 -Exe <Debug exe> -Out <new folder>`. Expected: exit 0.

- [ ] **Step 6: Commit** — `feat(activation): an activation always reaches the running 626`

### Task 5: no Play path moves files under a running game

**Files:**
- Create: `src/ModManager.Core/Activation/PlayGuard.cs`
- Modify: `src/ModManager.App/ViewModels/MainViewModel.cs` (`StepAsideAndLaunchAsync`, `RestoreAndLaunchAsync`,
  `BringModsBackAsync`)
- Modify: `src/ModManager.App/Strings/en-US/Resources.resw` (one key)
- Test: `tests/ModManager.Tests/Activation/PlayGuardTests.cs`

**Interfaces:**
- Produces: `PlayGuard.MayMoveFiles(GameEntry game, IGameRunningProbe probe)` (bool), and the App key
  `MainVm_GameRunningNothingMoved` = `{0} is running. Nothing changed. Close the game, then try again.`

- [ ] **Step 1: Failing test**

```csharp
using ModManager.Core;
using ModManager.Core.Activation;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Activation;

public class PlayGuardTests
{
    private sealed class Probe(bool running) : IGameRunningProbe { public bool AnyRunning(GameEntry game) => running; }
    private static readonly GameEntry Game = new() { Id = "g", GameName = "G", GameRoot = @"C:\G" };

    [Fact] public void A_running_game_stops_every_move() => Assert.False(PlayGuard.MayMoveFiles(Game, new Probe(true)));
    [Fact] public void A_stopped_game_lets_the_move_go_ahead() => Assert.True(PlayGuard.MayMoveFiles(Game, new Probe(false)));

    [Fact]
    public void A_probe_that_fails_counts_as_running()
        => Assert.False(PlayGuard.MayMoveFiles(Game, new ThrowingProbe()));

    private sealed class ThrowingProbe : IGameRunningProbe { public bool AnyRunning(GameEntry game) => throw new InvalidOperationException(); }
}
```

Build `GameEntry` the way other tests do; if its required members differ, copy a construction from an existing test
such as `HomePlayTests`.

- [ ] **Step 2: Watch it fail.**

- [ ] **Step 3: Core**

```csharp
using ModManager.Core.RestorePoints;

namespace ModManager.Core.Activation;

/// <summary>Whether a Play path may move files for <paramref name="game"/> now. Never under a running game: step-aside
/// and bring-back move the files the game has open (spec section 2, row 2). A probe that fails counts as running.</summary>
public static class PlayGuard
{
    public static bool MayMoveFiles(GameEntry game, IGameRunningProbe probe)
    {
        try { return !probe.AnyRunning(game); }
        catch { return false; }
    }
}
```

- [ ] **Step 4: Watch it pass.**

- [ ] **Step 5: The App.** Add the key to `Resources.resw`, and its line to `app-conversion-ledger.txt` only if the
ledger test requires new keys there (read `AppConversionLedgerTests` first; new keys with no prior literal are not
ledgered). In `MainViewModel`, add a field `private readonly IGameRunningProbe _running = new GameProcessProbe();`,
or take it from DI if `GameProcessProbe` is registered. Put this first in `StepAsideAndLaunchAsync`,
`RestoreAndLaunchAsync` and `BringModsBackAsync`, after the `_ctx is null` check:

```csharp
if (!PlayGuard.MayMoveFiles(_ctx.Game, _running))
{
    var name = _ctx.Game.GameName;
    SetStatus(() => Loc.Format("MainVm_GameRunningNothingMoved", name));
    return; // (return false once Task 8 makes these return bool)
}
```

- [ ] **Step 6: The fences.** Run the whole suite. Fence 3 (every culture has English's keys) and fence 8 fail
until Task 10 adds the translations. **Do not** add placeholder translations here. Instead, record the red fences in the
report and continue; Task 10 closes them before the PR. If the executor prefers a green branch at every commit, do
Task 10's steps for this one key now.

- [ ] **Step 7: Commit** — `fix(launch): Play never moves files under a running game`

---

## Slice 2: desktop icons

### Task 6: `IconPlay.Decide`

**Files:**
- Create: `src/ModManager.Core/Activation/IconPlay.cs`
- Test: `tests/ModManager.Tests/Activation/IconPlayTests.cs`

**Interfaces:**
- Produces: `enum IconPlayKind { UnknownGame, GameRunning, AskPatchDay, OpenGameView, Launch, SwitchAndLaunch }`;
  `sealed record IconPlayFacts(...)`; `static IconPlayKind IconPlay.Decide(IconPlayFacts f)`.

- [ ] **Step 1: Failing tests**

```csharp
using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class IconPlayTests
{
    private static IconPlayFacts Facts(
        bool registered = true, bool running = false, bool patchDayAsks = false, bool noModLane = false,
        LaunchMode current = LaunchMode.Modded, LaunchMode requested = LaunchMode.Modded,
        HomePlayKind home = HomePlayKind.Launch, bool banRiskWouldAsk = false)
        => new(registered, running, patchDayAsks, noModLane, current, requested, home, banRiskWouldAsk);

    [Fact] public void A_game_626_no_longer_manages_stops_first() => Assert.Equal(IconPlayKind.UnknownGame, IconPlay.Decide(Facts(registered: false, running: true)));
    [Fact] public void A_running_game_stops_before_Patch_Day() => Assert.Equal(IconPlayKind.GameRunning, IconPlay.Decide(Facts(running: true, patchDayAsks: true)));
    [Fact] public void Patch_Day_asks_before_any_switch() => Assert.Equal(IconPlayKind.AskPatchDay, IconPlay.Decide(Facts(patchDayAsks: true, current: LaunchMode.Vanilla)));

    [Fact]
    public void Turning_mods_on_for_an_unacknowledged_ban_risk_game_opens_the_window()
        => Assert.Equal(IconPlayKind.OpenGameView, IconPlay.Decide(Facts(current: LaunchMode.Vanilla, banRiskWouldAsk: true)));

    [Fact]
    public void The_ban_risk_gate_is_not_asked_when_nothing_turns_on()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(banRiskWouldAsk: true)));

    [Fact]
    public void Anything_the_game_view_must_ask_opens_the_window()
        => Assert.Equal(IconPlayKind.OpenGameView, IconPlay.Decide(Facts(requested: LaunchMode.Vanilla, home: HomePlayKind.OpenGameView)));

    [Theory]
    [InlineData(LaunchMode.Modded)]
    [InlineData(LaunchMode.Vanilla)]
    public void The_mode_already_on_disk_just_launches(LaunchMode mode)
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(current: mode, requested: mode)));

    [Fact]
    public void A_legacy_launch_counts_as_a_launch()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(home: HomePlayKind.LaunchLegacy)));

    [Theory]
    [InlineData(LaunchMode.Modded, LaunchMode.Vanilla)]
    [InlineData(LaunchMode.Vanilla, LaunchMode.Modded)]
    public void The_other_mode_switches_then_launches(LaunchMode current, LaunchMode requested)
        => Assert.Equal(IconPlayKind.SwitchAndLaunch, IconPlay.Decide(Facts(current: current, requested: requested)));

    [Fact]
    public void A_game_with_no_mod_lane_never_switches()
        => Assert.Equal(IconPlayKind.Launch, IconPlay.Decide(Facts(noModLane: true, requested: LaunchMode.Vanilla)));
}
```

- [ ] **Step 2: Watch it fail.**

- [ ] **Step 3: Core**

```csharp
namespace ModManager.Core.Activation;

public enum IconPlayKind
{
    /// <summary>Show the window: the icon names a game 626 no longer manages. Nothing moves.</summary>
    UnknownGame,
    /// <summary>Show the window: the game is running. Nothing moves.</summary>
    GameRunning,
    /// <summary>Open the game view to ask Patch Day's question, as the home's Play does.</summary>
    AskPatchDay,
    /// <summary>Open the game view and run its Play in the requested mode: a gate there asks the person.</summary>
    OpenGameView,
    /// <summary>The game is already in the requested mode and nothing asks: launch with no window.</summary>
    Launch,
    /// <summary>Switch to the requested mode and launch with no window: nothing asks.</summary>
    SwitchAndLaunch,
}

/// <summary>What the App read before anything moves. <see cref="HomeVerdict"/> is <see cref="HomePlay.Decide"/> run
/// for the REQUESTED mode, so it already covers a required launcher, Steam not running and the save offer.
/// <see cref="BanRiskWouldAsk"/> is <c>BanRiskRules.ShouldGateEnable(level, acked)</c> for the game.</summary>
public sealed record IconPlayFacts(
    bool Registered, bool Running, bool PatchDayAsks, bool HasNoModLane,
    LaunchMode Current, LaunchMode Requested, HomePlayKind HomeVerdict, bool BanRiskWouldAsk);

/// <summary>The order a desktop icon's Play request runs in (spec 2026-12-29, section 2). Pure. Every gate is decided
/// here, before any file moves, so the hidden path never meets a question: anything that would ask opens the window.</summary>
public static class IconPlay
{
    public static IconPlayKind Decide(IconPlayFacts f)
    {
        if (!f.Registered) return IconPlayKind.UnknownGame;
        if (f.Running) return IconPlayKind.GameRunning;
        if (f.PatchDayAsks) return IconPlayKind.AskPatchDay;
        var requested = f.HasNoModLane ? f.Current : f.Requested;
        var turnsModsOn = requested == LaunchMode.Modded && f.Current == LaunchMode.Vanilla;
        if (turnsModsOn && f.BanRiskWouldAsk) return IconPlayKind.OpenGameView;
        if (f.HomeVerdict == HomePlayKind.OpenGameView) return IconPlayKind.OpenGameView;
        return requested == f.Current ? IconPlayKind.Launch : IconPlayKind.SwitchAndLaunch;
    }
}
```

- [ ] **Step 4: Watch it pass. Step 5: Commit** — `feat(icons): decide a Play request before anything moves`

### Task 7: `DesktopIcon`

**Files:**
- Create: `src/ModManager.Core/Activation/DesktopIcon.cs`
- Test: `tests/ModManager.Tests/Activation/DesktopIconTests.cs`

**Interfaces:**
- Produces: `DesktopIcon.Url(string gameId, LaunchMode mode)`, `.FileText(string gameId, LaunchMode mode, string? iconFile)`,
  `.FileName(string label)` (returns a cleaned name ending `.url`), `.Write(string folder, string fileName, string text)`.

- [ ] **Step 1: Failing tests**

```csharp
using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class DesktopIconTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "626-icon-" + Guid.NewGuid().ToString("N"));
    public DesktopIconTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void The_url_is_the_play_link_the_parser_reads_back()
    {
        var url = DesktopIcon.Url("elden-ring", LaunchMode.Vanilla);
        Assert.Equal("mod626://play/elden-ring?mode=vanilla", url);
        Assert.Equal(new PlayRequest("elden-ring", LaunchMode.Vanilla), ActivationRequest.Parse(url));
    }

    [Fact]
    public void The_file_text_is_an_internet_shortcut_with_the_games_icon()
        => Assert.Equal(
            "[InternetShortcut]\r\nURL=mod626://play/elden-ring?mode=modded\r\nIconFile=C:\\Games\\ELDEN RING\\eldenring.exe\r\nIconIndex=0\r\n",
            DesktopIcon.FileText("elden-ring", LaunchMode.Modded, @"C:\Games\ELDEN RING\eldenring.exe"));

    [Fact]
    public void With_no_icon_file_the_lines_are_left_out()
        => Assert.Equal("[InternetShortcut]\r\nURL=mod626://play/g?mode=modded\r\n", DesktopIcon.FileText("g", LaunchMode.Modded, null));

    [Theory]
    [InlineData("ELDEN RING (modded)", "ELDEN RING (modded).url")]
    [InlineData("Baldur's Gate 3: Mods (vanilla)", "Baldur's Gate 3 Mods (vanilla).url")]
    [InlineData("A/B\\C*D?\"E<F>G| (modded)", "ABCDEFG (modded).url")]
    [InlineData("Ночь (с модами)", "Ночь (с модами).url")]
    [InlineData("  trailing dots... ", "trailing dots.url")]
    [InlineData("CON", "CON game.url")]
    public void The_file_name_keeps_only_what_Windows_allows(string label, string expected)
        => Assert.Equal(expected, DesktopIcon.FileName(label));

    [Fact]
    public void A_very_long_name_is_cut_to_a_safe_length()
        => Assert.True(DesktopIcon.FileName(new string('a', 400)).Length <= 120);

    [Fact]
    public void Write_replaces_an_existing_file_whole()
    {
        File.WriteAllText(Path.Combine(_dir, "g.url"), "old");
        DesktopIcon.Write(_dir, "g.url", "new text");
        Assert.Equal("new text", File.ReadAllText(Path.Combine(_dir, "g.url")));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void A_non_Latin_path_survives_the_round_trip()
    {
        var text = DesktopIcon.FileText("g", LaunchMode.Modded, @"C:\Игры\Ночь.exe");
        DesktopIcon.Write(_dir, "g.url", text);
        Assert.Equal(text, File.ReadAllText(Path.Combine(_dir, "g.url")));
    }
}
```

- [ ] **Step 2: Watch it fail.**

- [ ] **Step 3: Core**

```csharp
using System.Text;

namespace ModManager.Core.Activation;

/// <summary>A desktop icon is a .url Internet Shortcut that opens a mod626: play link (spec section 2). It carries no
/// exe path of 626's, so it survives Store updates; its icon is the game's own executable.</summary>
public static class DesktopIcon
{
    private const int MaxNameLength = 116; // + ".url" stays under 120, well inside MAX_PATH on a deep Desktop path

    public static string Url(string gameId, LaunchMode mode)
        => ActivationRequest.AppScheme + "://play/" + gameId + "?mode=" + (mode == LaunchMode.Vanilla ? "vanilla" : "modded"); // not-prose: a URL

    public static string FileText(string gameId, LaunchMode mode, string? iconFile)
    {
        var sb = new StringBuilder("[InternetShortcut]\r\n").Append("URL=").Append(Url(gameId, mode)).Append("\r\n"); // not-prose: file format
        if (!string.IsNullOrEmpty(iconFile)) sb.Append("IconFile=").Append(iconFile).Append("\r\nIconIndex=0\r\n"); // not-prose: file format
        return sb.ToString();
    }

    private static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", // not-prose: device names
        "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"]; // not-prose: device names

    public static string FileName(string label)
    {
        var bad = Path.GetInvalidFileNameChars().Concat([':']).ToHashSet();
        var kept = new string(label.Where(c => !bad.Contains(c)).ToArray());
        kept = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim().TrimEnd('.', ' ');
        if (kept.Length == 0) kept = "626"; // not-prose: a fallback file name
        if (Reserved.Contains(kept, StringComparer.OrdinalIgnoreCase)) kept += " game"; // not-prose: a file-name suffix
        if (kept.Length > MaxNameLength) kept = kept[..MaxNameLength].TrimEnd('.', ' ');
        return kept + ".url"; // not-prose: a file extension
    }

    /// <summary>Temp file, then rename over the target, so a desktop never holds half an icon. UTF-16 with a BOM: the
    /// shell reads .url files as INI, which takes UTF-16 but not UTF-8 for a non-Latin path.</summary>
    public static void Write(string folder, string fileName, string text)
    {
        var target = Path.Combine(folder, fileName);
        var temp = target + ".tmp-" + Guid.NewGuid().ToString("N"); // not-prose: a temp suffix
        File.WriteAllText(temp, text, Encoding.Unicode);
        File.Move(temp, target, overwrite: true);
    }
}
```

The test `The_file_name_keeps_only_what_Windows_allows` expects `"Baldur's Gate 3 Mods (vanilla).url"`: the colon is
removed and the double space collapses. If `GetInvalidFileNameChars` differs on the build machine, the colon is added
explicitly above.

- [ ] **Step 4: Watch it pass. Step 5: Commit** — `feat(icons): the .url file a desktop icon is`

### Task 8: `ActivationRouter`, the hidden start, and `PlayInModeAsync`

**Files:**
- Create: `src/ModManager.App/Services/ActivationRouter.cs`
- Create: `src/ModManager.Core/Activation/HiddenStartPolicy.cs` (+ test)
- Modify: `src/ModManager.App/App.xaml.cs`, `src/ModManager.App/MainWindow.xaml.cs`,
  `src/ModManager.App/ViewModels/MainViewModel.cs`
- Modify: `Resources.resw` (3 keys)

**Interfaces:**
- Consumes: Task 1's `ActivationRequest`; Task 4's `App.PendingActivationUrl` and `App.ActivationReceived`; Task 5's
  `PlayGuard`; Task 6's `IconPlay.Decide`.
- Produces: `MainViewModel.PlayInModeAsync(LaunchMode)` → `Task<bool>`; `MainViewModel.PlayInModeOnNextLoad(string
  gameId, LaunchMode mode)`; `MainViewModel.LaunchCheckDone` (`Task`); `MainWindow.StartHidden`,
  `MainWindow.ShowForRequest()`, `MainWindow.ShowNoticeAsync(string)`.
- New keys: `Activation_UnknownGame` = `This icon points at a game 626 no longer manages. Make a new icon from the
  game's Launch menu.`, `Activation_UnreadableLink` = `626 couldn't read that link, so nothing changed.`,
  `Main_Ok` (exists; reuse it for the notice button).

- [ ] **Step 1: `HiddenStartPolicy`, test first.** Pure rules for when a hidden 626 shows itself or exits:

```csharp
namespace ModManager.Core.Activation;

public enum HiddenStartStep { Wait, Show, Exit }

/// <summary>When a hidden start ends (spec section 1 and Risks). Every path ends shown or exited: a request that
/// needs the person shows the window; a finished one exits once its launch check is done; a stuck one shows itself
/// at the deadline if work is in flight, and exits if nothing is.</summary>
public static class HiddenStartPolicy
{
    public static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    public static HiddenStartStep Next(bool shown, bool needsPerson, bool requestDone, bool launchCheckDone, bool busy, TimeSpan elapsed)
    {
        if (shown) return HiddenStartStep.Wait;            // a shown window is the person's to close
        if (needsPerson) return HiddenStartStep.Show;
        if (requestDone && launchCheckDone && !busy) return HiddenStartStep.Exit;
        if (elapsed >= Deadline) return busy ? HiddenStartStep.Show : HiddenStartStep.Exit;
        return HiddenStartStep.Wait;
    }
}
```

Tests, one per line of that method: shown waits; needs-person shows; done exits; done but check pending waits; deadline
with busy shows; deadline idle exits; before deadline waits.

- [ ] **Step 2: `MainViewModel`.**
  - Make `StepAsideAndLaunchAsync` and `RestoreAndLaunchAsync` return `Task<bool>`: `true` only when a launch was
    started. Every early `return;` becomes `return false;`. Existing callers keep `await`ing and ignore the value.
  - Make `Launch()` return `Task<bool>` the same way, or add a private field `_lastLaunchStarted` that
    `LaunchTargetExplicit` and `LaunchWithNoTarget` set. Pick the smaller diff and ledger it.
  - Add:

    ```csharp
    /// <summary>Play this game in <paramref name="mode"/>, with every question and guard the Launch menu has. For a
    /// desktop icon (spec section 2). True when the game was started.</summary>
    public async Task<bool> PlayInModeAsync(LaunchMode mode)
    {
        if (_ctx is null) return false;
        if (HasNoModLane || mode == CurrentLaunchMode) return await Launch();
        return mode == LaunchMode.Vanilla ? await StepAsideAndLaunchAsync() : await RestoreAndLaunchAsync();
    }

    private (string GameId, LaunchMode Mode)? _pendingPlayInMode;
    public void PlayInModeOnNextLoad(string gameId, LaunchMode mode) => _pendingPlayInMode = (gameId, mode);
    ```

    Run `_pendingPlayInMode` where `LaunchIfPendingAsync` runs, with the same game-id check, then clear it.
  - The launch check: in the method that starts the verifier (it ends in `dq.TryEnqueue(Finish)`, near the
    `KnownGood.ShouldStamp` block), create a `TaskCompletionSource` before the verifier starts, complete it at the end of
    `Finish()` and in every early-out and `catch`. Expose
    `public Task LaunchCheckDone => _launchCheck?.Task ?? Task.CompletedTask;`.

- [ ] **Step 3: `MainWindow`.**
  - Add `internal bool StartHidden { get; init; }` set by `App` (below). In the constructor, skip
    `ApplyCloseToTray(...)` when `StartHidden` is true (the key is already held, Task 4).
  - Move the body of `OnFirstActivated` after `_loaded = true;` into `private async Task FirstLoadAsync()`, and call it
    from `OnFirstActivated`. Behavior for a normal start is unchanged.
  - Add `internal bool StartupNeedsPerson()`: true when `RestorePointService.DetectInterruptedClear()` or
    `DetectInterruptedRestore()` is non-null. Those show dialogs and must run shown.
  - Add `internal async Task LoadHiddenAsync()`: sets `_loaded = true`, runs `RecoverInterruptedMoves` off the UI thread
    like `FirstLoadAsync` does, and if it returns a note, calls `ShowForRequest()` and shows the note in the dialog
    `FirstLoadAsync` uses. Then `await ViewModel.LoadAsync()`.
  - Add `internal void ShowForRequest()`: `if (shown) return; shown = true; ApplyCloseToTray(setting); Activate();`.
    The first activation runs `OnFirstActivated`, which returns early because `_loaded` is set.
  - Add `internal async Task ShowNoticeAsync(string message)`: `ShowForRequest()`, wait for `Content.XamlRoot`, then a
    `ContentDialog` with the message, a `Main_Ok` close button, and `DialogTheming.Apply`. Give the message `TextBlock`
    the `AutomationId` `ActivationNotice`.

- [ ] **Step 4: `ActivationRouter`.**

```csharp
using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.App.Services;

/// <summary>Runs one request that arrived from outside (spec 2026-12-29, sections 1 and 2). The decision comes first:
/// IconPlay predicts every gate, so the hidden path never opens a dialog. Anything that would ask shows the window and
/// runs the game view's own Play.</summary>
internal sealed class ActivationRouter(MainWindow window, LauncherService svc, PatchDayDetector patchDay,
    DirectInjectService direct, SteamService steam)
{
    public bool NeedsPerson { get; private set; }
    public bool Done { get; private set; }

    public async Task RunAsync(string url)
    {
        try
        {
            switch (ActivationRequest.Parse(url))
            {
                case PlayRequest play: await PlayAsync(play); break;
                case NexusDownloadRequest: // slice 4
                default:
                    NeedsPerson = true;
                    AppDiagnostics.Log("activation", new FormatException("unreadable activation")); // not-prose: log text
                    await window.ShowNoticeAsync(Text.Loc.Get("Activation_UnreadableLink"));
                    break;
            }
        }
        catch (Exception e)
        {
            AppDiagnostics.Log("activation", e); // not-prose: log category
            NeedsPerson = true;
            window.ShowForRequest();
        }
        finally { Done = true; }
    }

    private async Task PlayAsync(PlayRequest play)
    {
        var game = svc.Registry().Games.FirstOrDefault(g => string.Equals(g.Id, play.GameId, StringComparison.Ordinal));
        var facts = game is null ? null : await Task.Run(() => FactsFor(game, play.Mode));
        var patchDayAsks = game is not null && await patchDay.ShouldOpenToAskAsync(game);
        var kind = IconPlay.Decide(facts is null
            ? new IconPlayFacts(false, false, false, false, LaunchMode.Modded, play.Mode, HomePlayKind.Launch, false)
            : facts with { PatchDayAsks = patchDayAsks });

        switch (kind)
        {
            case IconPlayKind.UnknownGame:
                NeedsPerson = true;
                await window.ShowNoticeAsync(Text.Loc.Get("Activation_UnknownGame"));
                return;
            case IconPlayKind.GameRunning:
                NeedsPerson = true;
                var name = game!.GameName;
                await window.ShowNoticeAsync(Text.Loc.Format("MainVm_GameRunningNothingMoved", name));
                return;
            case IconPlayKind.AskPatchDay:
                NeedsPerson = true;
                window.ShowForRequest();
                window.ViewModel.AskPatchDayOnNextLoad(game!.Id);
                window.OpenGame(game.Id);
                return;
            case IconPlayKind.OpenGameView:
                NeedsPerson = true;
                window.ShowForRequest();
                window.ViewModel.PlayInModeOnNextLoad(game!.Id, play.Mode);
                window.OpenGame(game.Id);
                return;
            default: // Launch, SwitchAndLaunch: nothing asks
                svc.SetActiveGame(game!.Id);
                await window.ViewModel.LoadAsync();
                if (!await window.ViewModel.PlayInModeAsync(play.Mode))
                {
                    NeedsPerson = true;          // the status line holds the reason
                    window.ShowForRequest();
                    window.OpenGame(game.Id);
                }
                return;
        }
    }

    private IconPlayFacts FactsFor(GameEntry g, LaunchMode requested)
    {
        var dataDir = Scanner.DataDirForGame(g);
        var current = VanillaLaunch.CurrentMode(dataDir);
        var saveDir = SaveLocator.EffectiveSaveDir(g);
        var home = HomePlay.Decide(g, requested, direct.SeamlessFullyInstalled(g), steam.IsReady(),
            (target, m) => SaveOfferProbe.For(g, saveDir, m, target) is not null).Kind;
        var banRisk = BanRiskRules.ShouldGateEnable(BanRiskCatalog.Effective(g), BanRiskAckStore.IsAcked(dataDir, g.Id));
        var noModLane = ModListing.HasNoModLane(/* the game's context */);
        return new IconPlayFacts(true, !PlayGuard.MayMoveFiles(g, new GameProcessProbe()), false, noModLane,
            current, requested, home, banRisk);
    }
}
```

Notes for the implementer:
- Match the real names. `LauncherService` may expose the registry as `Registry()`, `LoadRegistry()` or a property;
  `SteamService` may be named differently. `LibraryViewModel.DecideAsync` builds the same probes, so copy its calls,
  not the guesses above.
- `ModListing.HasNoModLane` takes a `GameContext`. Build the context the way `LibraryViewModel` or `LauncherService`
  does for a game id, or add a `GameEntry` overload in Core with a test.
- `window.OpenGame(id)` is what `LibraryViewModel.GameOpenedToLaunch` triggers (`HideLibraryForGame` after
  `SetActiveGame`). Add a small `internal void OpenGame(string id)` to `MainWindow` that runs those two steps.
- `LibraryViewModel.DecideAsync` runs these probes off the UI thread; so does `FactsFor` (it is called inside
  `Task.Run`).

- [ ] **Step 5: `App.OnLaunched`.**

```csharp
var url = PendingActivationUrl;
var shell = ModManager.Core.Text.StartupLanguageGuard.Build(
    System.Globalization.CultureInfo.CurrentUICulture.Name,
    () => new MainWindow { StartHidden = url is not null },
    /* the fall-back lambda, unchanged */);
MainWindow = shell;
if (url is null) shell.Activate();
else _ = RunHiddenStartAsync(shell, url);
ActivationReceived += u => _ = RunWarmAsync(u);
```

`RunHiddenStartAsync(shell, url)`:
1. If `shell.StartupNeedsPerson()`, call `shell.ShowForRequest()`, wait for the first load to finish (expose a
   `Task FirstLoadDone` from `MainWindow`), then run the router. The process stays open like a normal start.
2. Otherwise, `await shell.LoadHiddenAsync()`, create the router, and `await router.RunAsync(url)`.
3. Start a `DispatcherQueueTimer` (1 s) that calls `HiddenStartPolicy.Next(shown, router.NeedsPerson, router.Done,
   ViewModel.LaunchCheckDone.IsCompleted, ViewModel.IsBusy, elapsed)`. `Show` calls `ShowForRequest()` and stops the
   timer. `Exit` logs `"hidden start done"` with the elapsed time and calls the window's existing quit path
   (`QuitFromTray` or its equivalent, so the key is released and the window closed). `Wait` continues.

`RunWarmAsync(url)`: the window is already running. Create a router and run it. A warm request never exits the
process. The router's `ShowForRequest()` brings a hidden or tray window forward only when a gate needs the person.

- [ ] **Step 6: Strings and fences.** Add the two new keys to `Resources.resw`. Run the full suite. Expect only fence
3 and fence 8 red for the new keys (Task 10).

- [ ] **Step 7: Live check** (the full matrix is Task 11). With the fixture game from Task 11 registered, run
`Start-Process "<Debug exe>" -ArgumentList '"mod626://play/<fixture>?mode=vanilla"'` with 626 closed. Expected: no
window, the fixture exe starts, the stash file appears, and `ModManager.App` exits within the verifier's watch (about
51 s). Record it.

- [ ] **Step 8: Commit** — `feat(icons): run a play request hidden, and show 626 only when it needs you`

### Task 9: the "Make desktop icons" dialog

**Files:**
- Create: `src/ModManager.App/DesktopIconsDialog.xaml`, `DesktopIconsDialog.xaml.cs`
- Modify: `src/ModManager.App/MainWindow.xaml.cs` (`OnLaunchMenuOpening`), `Resources.resw`
- Modify: `tests/ModManager.Tests/Text/SettingsHasNoEnglishTests.cs` (one row in `Surfaces`)
- Modify: `.claude/rules/automation-ids.md` (the new ids; add with `git add -f`)

**Interfaces:**
- Consumes: `DesktopIcon` (Task 7), `LaunchTargetPicker.Pick`, `ModListing.HasNoModLane`.

- [ ] **Step 1: Keys** (English, in `Resources.resw`; `x:Uid` keys follow `<Uid>.<Property>`):

| Key | English |
|---|---|
| `Main_MakeDesktopIcons` | `Make desktop icons…` |
| `DesktopIconsTitle.Text` | `Make desktop icons` |
| `DesktopIconsIntro.Text` | `Each icon puts the game in that state and starts it, without opening 626. 626 shows itself only when it needs you.` |
| `DesktopIcons_ModdedLabel` | `{0} (modded)` |
| `DesktopIcons_VanillaLabel` | `{0} (vanilla)` |
| `DesktopIconsVanilla.Content` | `Also make a Vanilla icon` |
| `DesktopIcons_WillWrite` | `On your desktop: {0}` |
| `DesktopIcons_Replaces` | `A file with this name is already on your desktop. Making the icon replaces it.` |
| `DesktopIconsMake.Content` | `Make icons` |
| `DesktopIconsCancel.Content` | `Cancel` |
| `DesktopIcons_Made_one` / `_other` | `Made {0} desktop icon.` / `Made {0} desktop icons.` |
| `DesktopIcons_Failed` | `Couldn't make the desktop icon: {0}` |

`DesktopIcons_ModdedLabel` and `_VanillaLabel` also name the files, so a German person gets German file names. That is
intended: the file name is display text, and the URL inside is not.

- [ ] **Step 2: XAML.** A `ContentDialog` subclass with in-content buttons (the dialog's built-in buttons get no ids):
`TextBlock x:Uid="DesktopIconsIntro" AutomationProperties.AutomationId="DesktopIconsDialog"`, a `TextBlock`
`DesktopIconsModdedName` (bound: the file name the Modded icon gets), `CheckBox x:Uid="DesktopIconsVanilla"
AutomationId="DesktopIconsVanilla"` (collapsed when the game has no vanilla target), `TextBlock`
`DesktopIconsReplaceWarning` (visible only when a target file exists), `Button x:Uid="DesktopIconsMake"
AutomationId="DesktopIconsMake"`, `Button x:Uid="DesktopIconsCancel" AutomationId="DesktopIconsCancel"`. Text wraps;
no fixed widths (`layout-lane.md`).

- [ ] **Step 3: Code-behind.** Constructor takes the `GameEntry`, its `GameContext` and the Desktop folder
(`Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)`). It computes file names with
`DesktopIcon.FileName(Loc.Format("DesktopIcons_ModdedLabel", game.GameName))`, the icon file from the game's
executable (the same lookup `StaleLoaders.GameExecutable(ctx)` uses; null falls back to `Environment.ProcessPath`),
and the replace warning from `File.Exists`. Make writes each file through `DesktopIcon.Write`, then sets the result for
the caller's status line (`DesktopIcons_Made_*` or `DesktopIcons_Failed` with `ErrorRemedy.Describe(e)`).

- [ ] **Step 4: The menu item.** In `OnLaunchMenuOpening`, inside `if (!ViewModel.HasNoModLane)`, after the
vanilla/modded items, add `MenuFlyoutItem { Text = Loc.Get("Main_MakeDesktopIcons") }` with `AutomationId`
`LaunchMenuMakeDesktopIcons`, whose click opens the dialog and reports through `SetStatus(() => ...)` (status lines go
through `SetStatus`, `language-switch.md`).

- [ ] **Step 5: Fences.** Add a `DesktopIconsDialog` row to `SettingsHasNoEnglishTests.Surfaces`. Run the whole suite.
`XamlProseFenceTests` needs no baseline line (the file has no literals). Fence 7 (`XUidKeyPropertyTests`): if
`CheckBox.Content` or `Button.Content` is not in its per-element table, add it after checking the WinUI docs.

- [ ] **Step 6: Live check.** Clean `obj`/`bin`, build, open the fixture game, Launch menu, Make desktop icons. Walk
the ids with UIA. Make both icons into a **scratch folder**: for this check, give the dialog a Debug-only override
(`MMB_DESKTOP_DIR`) read in `#if DEBUG`, so the real Desktop is not touched. Double-click the written `.url` from
Explorer with `mod626:` registered to the Debug exe (Task 11's helper). Expected: the fixture starts in that mode.

- [ ] **Step 7: Commit** — `feat(icons): make desktop icons from the Launch menu`

### Task 10: translations for every new key

**Files:** `docs/l10n/{de-DE,ru-RU,zh-Hans}/app.json`, `src/ModManager.App/Strings/{de-DE,ru-RU,zh-Hans}/Resources.resw`
(generated), review logs.

- [ ] **Step 1:** For each culture: `dotnet run --project tools/L10n -- todo --culture <c> --out dist/l10n/work/<c>-activation.json`.
Expected: only this plan's keys (about 16).
- [ ] **Step 2:** Translate each work file with `docs/l10n/worker-brief.md`, one Sonnet worker per culture. Product
nouns stay English (fence 6). Russian plurals need `_one`, `_few`, `_many` for `DesktopIcons_Made`; Chinese needs
`_other` that reads right at 1.
- [ ] **Step 3:** `merge` each file. One Opus verdict review per culture against `docs/l10n/review-rules.md`, then
`apply` the verdicts. Add a dated entry to each `docs/l10n/<c>/review-log.md`.
- [ ] **Step 4:** `generate` each culture. Run the full suite in Release:
`dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/act-art`. Expected:
all green, fences 3 to 9 included.
- [ ] **Step 5: Commit** — `feat(l10n): de-DE, ru-RU and zh-Hans for outside activation`

### Task 11: the live smoke

**Files:** create `scripts/smoke-desktop-icons.ps1`; modify `docs/smoke-tests/pending.md`.

- [ ] **Step 1: The script.** It refuses to run while `ModManager.App` runs. It backs up `games.json`,
`app-settings.json` and `HKCU\Software\Classes\mod626` (if present), and restores all three in a `finally`. It:
1. Builds a fixture game with the loader fixture in `scripts/smoke-run.ps1` (a fake exe that sleeps 60 s, one mod),
   registers it through the agent tool or a `games.json` edit the way `smoke-run.ps1` does, and records the previous
   `activeGameId`.
2. Points `mod626` at the Debug exe under HKCU (`ProtocolRegistration.Command`).
3. Runs the matrix below with `Start-Process "mod626://play/<fixture>?mode=<m>"`, asserting through the stash file,
   `Get-Process`, the UIA tree (`ActivationNotice`, `Test-ModalOpen`) and `app-errors.log`.
4. Stops the fixture exe it started (only that process id), and restores everything.

| Case | Expected |
|---|---|
| Cold, modded → vanilla | No window. Stash created. Fixture exe started. 626 exits within 60 s. |
| Cold, vanilla → modded | No window. Stash gone, mod back. Fixture exe started. 626 exits. |
| Cold, fixture exe already running | Window with `ActivationNotice` naming the game. No file moved. |
| Cold, unknown game id | Window with `ActivationNotice`. Nothing moved. |
| Warm, close-to-tray off | The open 626 runs it; no second process; no window comes forward. |
| Warm, close-to-tray on, hidden in tray | Same, from the tray. |
| Ban-risk fixture, not acknowledged (set its risk through a test feed or a fixture known to the catalog) | Window opens to the game view with the gate showing. Cancel. Nothing moved. |
| A hostile link (`mod626://play/..%2F..?mode=modded`) | Window with `Activation_UnreadableLink`. Nothing moved. |

- [ ] **Step 2: Velopack round trip** (manual, written in `pending.md`): install a locally packed Velopack build
(`scripts/build-velopack-release.ps1 -Version 0.32.1-test`) into a Windows Sandbox or a test account, check
`HKCU\Software\Classes\mod626` points at `current\ModManager.App.exe`, uninstall, and check the key is gone.
- [ ] **Step 3: Store build** (manual, in `pending.md`): sideload the Store package, run `start mod626://play/<id>?mode=modded`,
and confirm the activation arrives (argv shape) and the HKCU hive is untouched.
- [ ] **Step 4:** Run the script. Record results in `pending.md` with the date. Record which ids were walked live in
`automation-ids.md`.
- [ ] **Step 5: Commit** — `test(icons): live smoke for desktop icons`

### Task 12: docs

- [ ] Update `docs/roadmap.md` (Now 1: slices 1 and 2 shipped, pending release), `README.md` / `GETTING-STARTED.md`
(one short section: desktop icons), and the release's Store certification note (`docs/store-listing-<version>.md`):
the manifest's first protocol, what `mod626:` carries (a game id and a mode), what it does not (no paths, no files,
nothing from the web), and that it is user-created only. RoRoRo's 1.24 note is the model.
- [ ] Commit — `docs: desktop icons`

## Self-review notes

- **Spec coverage:** section 1 → Tasks 1 to 4 and 8 (hidden start, handoff, registration both builds, watchdog);
  section 2 → Tasks 5 to 9 (rows 1 to 6, after-launch wait, shared running guard, icon dialog, no deletion); section 4
  → Tasks 10 to 12. Section 3 (`nxm:`) is slices 3 and 4, a later plan; Task 1 already parses `nxm:` so slice 4
  starts from a tested parser.
- **Out of this plan:** `nxm:` registration and the Settings row, the Nexus download, the drop-review hand-off.
- **Known guesses to verify in place:** Velopack 0.0.1298's callback names (Task 2), `LauncherService` and
  `SteamService` member names (Task 8), whether `ModListing.HasNoModLane` needs a context (Task 8), and the exact
  Store build command (Task 3). Each has a fallback written beside it.
