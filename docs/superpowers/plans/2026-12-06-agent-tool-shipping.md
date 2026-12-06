# Ship the agent tool in both installers: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task by task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A user who installs 626 from the Store or from GitHub can click "Set up the agent tool" in Settings, paste one command into Claude, and have the agent tool answer from their real data.

**Architecture:**

- The App build carries a self-contained, single-file `ModManager.Mcp.exe` in `mcp\`.
- Setup copies it into a stamped folder under `%USERPROFILE%\.626modlauncher\` and writes an ASCII `.cmd` launcher. The launcher passes the server the app's physical data folders, which on a Store-only install live in the package's LocalCache.
- The data rules are pure Core functions with tests. The App only does the IO and the UI.

**Tech stack:**

- .NET 10 and C#, with WinUI 3 for the Settings section.
- xUnit tests.
- MSBuild nested publish for the server build.
- PowerShell for the seal script.

**Spec:** `docs/superpowers/specs/2026-12-06-agent-tool-shipping-design.md`

## Global constraints

- Never run bare `dotnet build` or `dotnet test` at the repo root. Test with `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. Build the app with `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`, adding `-c Store` for the Store flavor.
- Warnings are errors (`Directory.Build.props`).
- Core (`src/ModManager.Core/`) takes no WinUI or WinRT dependency. `CorePurityTests` enforces it.
- Server build shape: self-contained, single-file, **untrimmed**. Don't set `PublishTrimmed`, because trimming crashes the server on its first reply. Don't set `EnableCompressionInSingleFile`, because the seal byte-searches the bundle.
- Copy-out home: `%USERPROFILE%\.626modlauncher\`. Server copies go to `mcp\v<fileVersion>-<yyyyMMddHHmmss>\ModManager.Mcp.exe`, and the launcher is `bin\626-mcp.cmd`. Never under AppData.
- Server name: `626-mod-launcher`.
- Claude Code command: `claude mcp add --scope user 626-mod-launcher -- cmd /c "<launcher path>"`.
- The launcher file is pure ASCII with CRLF line endings and no BOM.
- Server arguments are `--data-root <path>` (Roaming) and `--local-root <path>` (Local). With none, the server keeps today's defaults.
- Store package family name: `626LabsLLC.626ModLauncher_wz1chhb2h2v4a`, read at runtime from `Package.Current`, never hardcoded in code.
- Every new interactive control ships with an `AutomationProperties.AutomationId` in the same commit (`.claude/rules/automation-ids.md`).
- UI copy is in sentence case, ends with a period, and has no emoji.
- Commits are conventional and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Stop the app and delete `src/ModManager.App/obj` before building after any XAML edit.

## Refinements to the spec, found while planning

- **No settings key for "set up".** The launcher file existing *is* the state, so there's no new persisted shape and no camelCase entry.
- **No confirm dialog on Remove.** Settings is itself a `ContentDialog`, and WinUI shows one at a time. Remove deletes only binaries 626 placed, so a status sentence replaces the confirm.
- **The launcher holds no absolute paths.** It reaches the server through `%~dp0` and the data folders through `%APPDATA%`, `%LOCALAPPDATA%` and `%USERPROFILE%`. Two reasons:
  - cmd reads a batch file in the OEM code page, so a non-ASCII user name would garble an absolute path;
  - the expressions expand at run time and keep the file ASCII.
- **The registration goes through `cmd /c`.** Node-based clients refuse to spawn a `.cmd` file without a shell, which covers Claude Code and Claude Desktop. That's the Node CVE-2024-27980 fix.
- **The exec line ends with `& exit /b`.** cmd re-reads a running batch file from disk after each command finishes. If 626 rewrites the launcher while a Claude session is inside it, the old cmd would go on to run whatever sits at its old offset in the new file. Ending the exec line with `& exit /b` means it never reads another line. The launcher is also rewritten only when its bytes actually change.
- **Plain Debug and Release builds skip the server.** The spec had dev builds copy a framework-dependent server. Skipping it keeps F5 fast. Settings then says the build doesn't include the agent tool, and source-checkout agents keep using `.mcp.json`.
- **The Store MSIX is made by `dotnet build -c Store`, not publish.** So the server is produced by a target that runs on a Store *build* and on any *publish* (Velopack), and joins the payload as `Content` linked to `mcp\`.
- **The seal scans the server only for Core's markers** (`.626off`, `AntiCheatState`). The bundled .NET runtime legitimately contains `AssemblyLoadContext`, the App-side loader marker, so that term would be a false positive.

## Review focus

The five inputs most likely to bite a real user. Each has a pinning test in the task that owns it.

1. **A non-ASCII Windows user name** (`C:\Users\José`). The launcher must stay ASCII and still find the server and the data. Task 4, `Launcher_stays_ascii_for_a_non_ascii_user_name`.
2. **A literal `%` in a path segment** (`C:\Users\50%off`). It must be doubled so cmd doesn't expand it. Task 4, `A_literal_percent_is_doubled`.
3. **Rewriting the launcher while a session runs it.** The exec line must end with `& exit /b`, and unchanged bytes are never rewritten. Task 4, `The_exec_line_ends_the_batch`. Task 7, compare-before-write.
4. **Pruning a version a running session holds open.** The folder must survive intact: not half-deleted and not missing its exe. Task 4, `A_locked_version_folder_is_left_whole`.
5. **Garbled server arguments**: a flag at the end, a flag followed by another flag, a folder that doesn't exist. The server must start on the defaults and say why, not crash. Task 2, `McpArgsTests`.

---

### Task 1: `get_server_info` works single-file and reports its data folders

**Files:**

- Modify: `src/ModManager.Mcp/Tools/ServerInfoTool.cs`
- Modify: `src/ModManager.Mcp/McpConfig.cs`
- Test: `tests/ModManager.Tests/Mcp/ServerInfoToolTests.cs` (create)

**Interfaces:**

- Produces: `McpConfig.LocalRoot` (`string`, settable, default `%LOCALAPPDATA%\ModManagerBuilder`).
- Produces: `ServerInfoTool.ChooseBuiltFile(string? assemblyLocation, string? processPath) -> string?`.
- Produces: the `get_server_info` payload gains `dataRoot`, `localRoot`, and `catalogVersion = 8`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text.Json;
using ModManager.Mcp;
using ModManager.Mcp.Tools;
using Xunit;

namespace ModManager.Tests.Mcp;

[Collection("McpDataRoot")]
public class ServerInfoToolTests
{
    [Fact]
    public void A_single_file_build_dates_itself_by_the_process_file()
    {
        // In a single-file app Assembly.Location is empty; the exe is the file whose age matters.
        Assert.Equal(@"C:\x\ModManager.Mcp.exe", ServerInfoTool.ChooseBuiltFile("", @"C:\x\ModManager.Mcp.exe"));
        Assert.Equal(@"C:\x\ModManager.Mcp.exe", ServerInfoTool.ChooseBuiltFile(null, @"C:\x\ModManager.Mcp.exe"));
        Assert.Equal(@"C:\b\ModManager.Core.dll", ServerInfoTool.ChooseBuiltFile(@"C:\b\ModManager.Core.dll", @"C:\x\a.exe"));
        Assert.Null(ServerInfoTool.ChooseBuiltFile(null, null));
    }

    [Fact]
    public void It_reports_the_folders_it_answers_from_and_catalog_8()
    {
        var (data, local) = (McpConfig.DataRoot, McpConfig.LocalRoot);
        try
        {
            McpConfig.DataRoot = @"C:\probe\Roaming\ModManagerBuilder";
            McpConfig.LocalRoot = @"C:\probe\Local\ModManagerBuilder";
            var json = JsonSerializer.SerializeToElement(ServerInfoTool.GetServerInfo());
            Assert.Equal(@"C:\probe\Roaming\ModManagerBuilder", json.GetProperty("dataRoot").GetString());
            Assert.Equal(@"C:\probe\Local\ModManagerBuilder", json.GetProperty("localRoot").GetString());
            Assert.Equal(8, json.GetProperty("catalogVersion").GetInt32());
        }
        finally { (McpConfig.DataRoot, McpConfig.LocalRoot) = (data, local); }
    }
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~ServerInfoToolTests`
Expected: a compile error. `ChooseBuiltFile` and `McpConfig.LocalRoot` don't exist yet.

- [ ] **Step 3: Implement**

In `McpConfig.cs`, add below `DataRoot`:

```csharp
    /// <summary>Where the launcher keeps its machine-local state (the cached game-definition feed, logs).
    /// Defaults to <c>%LOCALAPPDATA%/ModManagerBuilder</c>. On a Store-only install the app's copy lives in
    /// the package's LocalCache instead, and the launcher passes it with <c>--local-root</c>.</summary>
    public static string LocalRoot { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModManagerBuilder");
```

In `ServerInfoTool.cs`:

- Add the catalog comment line `// 8: get_server_info reports dataRoot and localRoot; the server ships in the installers.` and set `catalogVersion = 8`.
- Add `dataRoot = McpConfig.DataRoot,` and `localRoot = McpConfig.LocalRoot,` after `serverBuiltUtc`.
- Replace `BuiltUtc` with:

```csharp
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "Location is empty in a single-file app; ChooseBuiltFile falls back to the process path.")]
    private static string? BuiltUtc(Type t)
    {
        try
        {
            var path = ChooseBuiltFile(t.Assembly.Location, Environment.ProcessPath);
            return path is null ? null : File.GetLastWriteTimeUtc(path).ToString("O");
        }
        catch { return null; }
    }

    /// <summary>The file whose age says how old this build is: the assembly file, or in a single-file app
    /// (where <see cref="System.Reflection.Assembly.Location"/> is empty) the exe that carries it.</summary>
    public static string? ChooseBuiltFile(string? assemblyLocation, string? processPath)
        => !string.IsNullOrEmpty(assemblyLocation) ? assemblyLocation
         : !string.IsNullOrEmpty(processPath) ? processPath
         : null;
```

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~ServerInfoToolTests`
Expected: 2 passed.

- [ ] **Step 5: Confirm single-file now compiles**

Run: `dotnet publish src/ModManager.Mcp/ModManager.Mcp.csproj -c Store -r win-x64 --self-contained true -p:PublishSingleFile=true -o "$TEMP/mcp-sf-check"`
Expected: success with no IL3000 error.

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.Mcp/Tools/ServerInfoTool.cs src/ModManager.Mcp/McpConfig.cs tests/ModManager.Tests/Mcp/ServerInfoToolTests.cs
git commit -m "fix(mcp): server info works single-file and reports its data folders"
```

---

### Task 2: the server takes `--data-root` and `--local-root`

**Files:**

- Create: `src/ModManager.Mcp/McpArgs.cs`
- Modify: `src/ModManager.Mcp/McpManifest.cs` (`CacheDir` follows `McpConfig.LocalRoot` unless overridden)
- Modify: `src/ModManager.Mcp/Program.cs` (parse before `McpManifest.Apply()`)
- Test: `tests/ModManager.Tests/Mcp/McpArgsTests.cs` (create)

**Interfaces:**

- Consumes: `McpConfig.DataRoot`, `McpConfig.LocalRoot` (Task 1).
- Produces: `McpArgs.Parse(IReadOnlyList<string> args, string defaultDataRoot, string defaultLocalRoot) -> McpArgs.Result(string DataRoot, string LocalRoot, IReadOnlyList<string> Notes)`.

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Mcp;
using Xunit;

namespace ModManager.Tests.Mcp;

[Collection("McpDataRoot")]
public class McpArgsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mcpargs-" + Guid.NewGuid().ToString("N"));
    private readonly string _data, _local;

    public McpArgsTests()
    {
        _data = Directory.CreateDirectory(Path.Combine(_root, "Roaming")).FullName;
        _local = Directory.CreateDirectory(Path.Combine(_root, "Local")).FullName;
    }

    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void No_arguments_keeps_the_defaults()
    {
        var r = McpArgs.Parse([], "D", "L");
        Assert.Equal(("D", "L"), (r.DataRoot, r.LocalRoot));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void Both_flags_set_both_roots()
    {
        var r = McpArgs.Parse(["--data-root", _data, "--local-root", _local], "D", "L");
        Assert.Equal((_data, _local), (r.DataRoot, r.LocalRoot));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void Either_flag_alone_sets_only_its_root()
    {
        Assert.Equal((_data, "L"), Pair(McpArgs.Parse(["--data-root", _data], "D", "L")));
        Assert.Equal(("D", _local), Pair(McpArgs.Parse(["--local-root", _local], "D", "L")));
    }

    [Fact]
    public void A_folder_that_does_not_exist_falls_back_and_says_so()
    {
        var r = McpArgs.Parse(["--data-root", Path.Combine(_root, "nope")], "D", "L");
        Assert.Equal("D", r.DataRoot);
        Assert.Contains(r.Notes, n => n.Contains("--data-root") && n.Contains("does not exist"));
    }

    [Fact]
    public void A_flag_with_no_value_falls_back_and_does_not_eat_the_next_flag()
    {
        var last = McpArgs.Parse(["--data-root"], "D", "L");
        Assert.Equal("D", last.DataRoot);
        Assert.Contains(last.Notes, n => n.Contains("no folder"));

        var squeezed = McpArgs.Parse(["--data-root", "--local-root", _local], "D", "L");
        Assert.Equal(("D", _local), Pair(squeezed));
    }

    [Fact]
    public void Unknown_arguments_are_ignored()
    {
        var r = McpArgs.Parse(["--verbose", "x", "--data-root", _data], "D", "L");
        Assert.Equal((_data, "L"), Pair(r));
        Assert.Empty(r.Notes);
    }

    [Fact]
    public void The_feed_cache_follows_the_local_root_unless_overridden()
    {
        var (local, cache) = (McpConfig.LocalRoot, McpManifest.CacheDir);
        try
        {
            McpManifest.CacheDir = null!; // clear any override another test left
            McpConfig.LocalRoot = _local;
            Assert.Equal(_local, McpManifest.CacheDir);
        }
        finally { McpConfig.LocalRoot = local; McpManifest.CacheDir = cache; }
    }

    private static (string, string) Pair(McpArgs.Result r) => (r.DataRoot, r.LocalRoot);
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~McpArgsTests`
Expected: a compile error. `McpArgs` doesn't exist.

- [ ] **Step 3: Implement**

`src/ModManager.Mcp/McpArgs.cs`:

```csharp
namespace ModManager.Mcp;

/// <summary>The two folder arguments the launcher passes. The app knows where its data really is (on a
/// Store-only install, in the package's LocalCache) and this server, started by an outside client, cannot
/// see that. Anything wrong with an argument falls back to the default and is reported, never thrown: a
/// bad launcher line must still give the user a server that answers.</summary>
public static class McpArgs
{
    public sealed record Result(string DataRoot, string LocalRoot, IReadOnlyList<string> Notes);

    public static Result Parse(IReadOnlyList<string> args, string defaultDataRoot, string defaultLocalRoot)
    {
        string data = defaultDataRoot, local = defaultLocalRoot;
        var notes = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var flag = args[i];
            if (flag is not ("--data-root" or "--local-root")) continue;
            if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                notes.Add($"{flag} was given no folder; using the default.");
                continue;
            }
            var value = args[++i];
            if (!Directory.Exists(value))
            {
                notes.Add($"{flag} \"{value}\" does not exist; using the default.");
                continue;
            }
            if (flag == "--data-root") data = value; else local = value;
        }
        return new Result(data, local, notes);
    }
}
```

In `McpManifest.cs`, replace the `CacheDir` auto-property with a property that follows the local root. Keep the existing doc comment, and add one sentence saying that it now follows `McpConfig.LocalRoot`:

```csharp
    private static string? _cacheDir;
    public static string CacheDir
    {
        get => _cacheDir ?? McpConfig.LocalRoot;
        set => _cacheDir = value;
    }
```

`McpFeedParityTests.The_cache_dir_matches_where_the_launcher_writes_it` keeps passing unchanged, because the default local root is the same literal.

In `Program.cs`, insert before `var feedApplied = ...`:

```csharp
// The launcher passes the app's physical data folders (a Store-only install keeps them in the package's
// LocalCache, which this outside process would otherwise never see). Parse BEFORE the feed is applied and
// before any tool reads McpConfig. Notes go to stderr: stdout is the JSON-RPC channel.
var parsedArgs = ModManager.Mcp.McpArgs.Parse(args, ModManager.Mcp.McpConfig.DataRoot, ModManager.Mcp.McpConfig.LocalRoot);
ModManager.Mcp.McpConfig.DataRoot = parsedArgs.DataRoot;
ModManager.Mcp.McpConfig.LocalRoot = parsedArgs.LocalRoot;
foreach (var note in parsedArgs.Notes) Console.Error.WriteLine("626.mcp: " + note);
```

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~McpArgsTests|FullyQualifiedName~McpFeedParityTests|FullyQualifiedName~ServerInfoToolTests"`
Expected: all pass.

- [ ] **Step 5: Run the whole suite**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`
Expected: everything passes. That's 4326 tests plus this plan's new ones.

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.Mcp/McpArgs.cs src/ModManager.Mcp/McpManifest.cs src/ModManager.Mcp/Program.cs tests/ModManager.Tests/Mcp/McpArgsTests.cs
git commit -m "feat(mcp): take --data-root and --local-root from the launcher"
```

---

### Task 3: Core works out where a data folder really is

**Files:**

- Create: `src/ModManager.Core/AgentTool/DataRootProbe.cs`
- Test: `tests/ModManager.Tests/AgentTool/DataRootProbeTests.cs` (create)

**Interfaces:**

- Produces: `DataRootProbe.CacheCounterpart(string localAppData, string packageFamilyName, string kind) -> string`. `kind` is `"Roaming"` or `"Local"`.
- Produces: `DataRootProbe.Resolve(string viewRoot, string? cacheCounterpart, string? probeName = null) -> DataRootProbe.Resolution(string Root, bool Redirected, string? Note)`.

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

public class DataRootProbeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rootprobe-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void The_counterpart_is_the_package_LocalCache_path()
        => Assert.Equal(
            @"C:\Users\u\AppData\Local\Packages\Fam_x\LocalCache\Roaming\ModManagerBuilder",
            DataRootProbe.CacheCounterpart(@"C:\Users\u\AppData\Local", "Fam_x", "Roaming"));

    [Fact]
    public void Unpackaged_the_view_is_the_real_folder()
    {
        var view = Path.Combine(_root, "view");
        var r = DataRootProbe.Resolve(view, cacheCounterpart: null);
        Assert.Equal((view, false), (r.Root, r.Redirected));
    }

    [Fact]
    public void A_probe_that_lands_in_the_counterpart_means_redirected()
    {
        // Redirection can't be produced in a test; simulate where the write "landed" by placing the
        // probe in the counterpart, which is what the OS does for a packaged app.
        var view = Path.Combine(_root, "view");
        var cache = Directory.CreateDirectory(Path.Combine(_root, "cache")).FullName;
        File.WriteAllText(Path.Combine(cache, "p"), "");
        var r = DataRootProbe.Resolve(view, cache, probeName: "p");
        Assert.Equal((cache, true), (r.Root, r.Redirected));
        Assert.False(File.Exists(Path.Combine(view, "p")), "the probe must not be left behind");
    }

    [Fact]
    public void A_probe_that_stays_in_the_view_means_the_real_folder()
    {
        var view = Path.Combine(_root, "view");
        var cache = Directory.CreateDirectory(Path.Combine(_root, "cache")).FullName;
        var r = DataRootProbe.Resolve(view, cache, probeName: "p");
        Assert.Equal((view, false), (r.Root, r.Redirected));
        Assert.Null(r.Note);
    }

    [Fact]
    public void An_unwritable_view_falls_back_to_it_and_says_why()
    {
        var file = Path.Combine(Directory.CreateDirectory(_root).FullName, "a-file");
        File.WriteAllText(file, "");
        var view = Path.Combine(file, "under-a-file"); // can't create a directory under a file
        var r = DataRootProbe.Resolve(view, Path.Combine(_root, "cache"), probeName: "p");
        Assert.Equal((view, false), (r.Root, r.Redirected));
        Assert.NotNull(r.Note);
    }
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~DataRootProbeTests`
Expected: a compile error.

- [ ] **Step 3: Implement**

`src/ModManager.Core/AgentTool/DataRootProbe.cs`:

```csharp
namespace ModManager.Core.AgentTool;

/// <summary>
/// Where one of the launcher's data folders physically is. A Store-only install's AppData writes are
/// redirected into <c>%LOCALAPPDATA%\Packages\&lt;family&gt;\LocalCache\{Roaming,Local}</c> whenever the real
/// folder didn't already exist, and the app can't tell from the path it uses. The agent tool runs outside
/// the package and must be told the physical folder, or it reads an empty registry.
///
/// <para>The test: write a probe through the app's own view, look for it in the LocalCache counterpart,
/// then remove it. A probe is a zero-byte file 626 names and owns, so deleting it is not the file-op law's
/// concern.</para>
/// </summary>
public static class DataRootProbe
{
    public sealed record Resolution(string Root, bool Redirected, string? Note);

    public static string CacheCounterpart(string localAppData, string packageFamilyName, string kind)
        => Path.Combine(localAppData, "Packages", packageFamilyName, "LocalCache", kind, "ModManagerBuilder");

    public static Resolution Resolve(string viewRoot, string? cacheCounterpart, string? probeName = null)
    {
        if (cacheCounterpart is null) return new Resolution(viewRoot, false, null);

        var name = probeName ?? ".626-root-probe-" + Guid.NewGuid().ToString("N");
        var viewProbe = Path.Combine(viewRoot, name);
        try
        {
            Directory.CreateDirectory(viewRoot);
            File.WriteAllText(viewProbe, "");
            var landed = File.Exists(Path.Combine(cacheCounterpart, name));
            return new Resolution(landed ? cacheCounterpart : viewRoot, landed, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Resolution(viewRoot, false,
                $"Couldn't check where {viewRoot} really is ({e.GetType().Name}); using it as it is.");
        }
        finally
        {
            try { File.Delete(viewProbe); } catch { /* best effort: a leftover zero-byte probe is harmless */ }
        }
    }
}
```

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~DataRootProbeTests|FullyQualifiedName~CorePurityTests"`
Expected: all pass.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/AgentTool/DataRootProbe.cs tests/ModManager.Tests/AgentTool/DataRootProbeTests.cs
git commit -m "feat(agent-tool): find where a data folder physically is on a Store install"
```

---

### Task 4: Core plans the install: stamp, launcher, setup text, prune

**Files:**

- Create: `src/ModManager.Core/AgentTool/AgentToolInstall.cs`
- Test: `tests/ModManager.Tests/AgentTool/AgentToolInstallTests.cs` (create)

**Interfaces:**

- Produces (all `public static` on `AgentToolInstall`):
  - constants `ServerExe = "ModManager.Mcp.exe"`, `LauncherName = "626-mcp.cmd"`, `ServerName = "626-mod-launcher"`;
  - `HomeDir(string userProfile) -> string`;
  - `VersionsDir(string home) -> string`;
  - `LauncherPath(string home) -> string`;
  - `StampName(string? fileVersion, DateTime exeWriteUtc) -> string`;
  - `ToEnvForm(string path, IReadOnlyList<(string Var, string Value)> vars) -> string`;
  - `LauncherBytes(string stampName, string dataRootExpr, string localRootExpr) -> byte[]?`, null when non-ASCII remains;
  - `ClaudeCodeCommand(string launcherPath) -> string`;
  - `ClaudeDesktopJson(string launcherPath) -> string`;
  - `PruneCandidates(IEnumerable<string> versionDirs, string keepDir) -> IReadOnlyList<string>`;
  - `TryRemoveVersionDir(string dir) -> bool`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text;
using System.Text.Json;
using ModManager.Core.AgentTool;
using Xunit;

namespace ModManager.Tests.AgentTool;

public class AgentToolInstallTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "agenttool-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private static readonly (string, string)[] Vars =
    {
        ("USERPROFILE", @"C:\Users\José"),
        ("APPDATA", @"C:\Users\José\AppData\Roaming"),
        ("LOCALAPPDATA", @"C:\Users\José\AppData\Local"),
    };

    [Fact]
    public void Paths_and_stamp_have_the_agreed_shape()
    {
        var home = AgentToolInstall.HomeDir(@"C:\Users\u");
        Assert.Equal(@"C:\Users\u\.626modlauncher", home);
        Assert.Equal(@"C:\Users\u\.626modlauncher\mcp", AgentToolInstall.VersionsDir(home));
        Assert.Equal(@"C:\Users\u\.626modlauncher\bin\626-mcp.cmd", AgentToolInstall.LauncherPath(home));
        Assert.Equal("v0.30.0.0-20261206173005",
            AgentToolInstall.StampName("0.30.0.0", new DateTime(2026, 12, 6, 17, 30, 5, DateTimeKind.Utc)));
        Assert.Equal("v0-20261206173005",
            AgentToolInstall.StampName(null, new DateTime(2026, 12, 6, 17, 30, 5, DateTimeKind.Utc)));
    }

    [Fact]
    public void A_path_becomes_an_env_expression_longest_folder_first()
    {
        Assert.Equal(@"%LOCALAPPDATA%\Packages\F\LocalCache\Roaming\ModManagerBuilder",
            AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Local\Packages\F\LocalCache\Roaming\ModManagerBuilder", Vars));
        Assert.Equal(@"%APPDATA%\ModManagerBuilder",
            AgentToolInstall.ToEnvForm(@"c:\users\josé\appdata\roaming\ModManagerBuilder\", Vars));
        Assert.Equal(@"D:\Elsewhere", AgentToolInstall.ToEnvForm(@"D:\Elsewhere", Vars));
        // A prefix that isn't a whole folder is not a match.
        Assert.Equal(@"C:\Users\JoséX\data", AgentToolInstall.ToEnvForm(@"C:\Users\JoséX\data", Vars));
    }

    [Fact]
    public void A_literal_percent_is_doubled()
    {
        var v = new[] { ("USERPROFILE", @"C:\Users\u") };
        Assert.Equal(@"%USERPROFILE%\50%%off", AgentToolInstall.ToEnvForm(@"C:\Users\u\50%off", v));
        Assert.Equal(@"D:\a%%b", AgentToolInstall.ToEnvForm(@"D:\a%b", v));
    }

    [Fact]
    public void Launcher_stays_ascii_for_a_non_ascii_user_name()
    {
        var data = AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Roaming\ModManagerBuilder", Vars);
        var local = AgentToolInstall.ToEnvForm(@"C:\Users\José\AppData\Local\ModManagerBuilder", Vars);
        var bytes = AgentToolInstall.LauncherBytes("v1-20261206000000", data, local);
        Assert.NotNull(bytes);
        Assert.All(bytes!, b => Assert.True(b < 0x80));
        var text = Encoding.ASCII.GetString(bytes!);
        Assert.Contains(@"""%~dp0..\mcp\v1-20261206000000\ModManager.Mcp.exe""", text);
        Assert.Contains(@"--data-root ""%APPDATA%\ModManagerBuilder""", text);
        Assert.Contains(@"--local-root ""%LOCALAPPDATA%\ModManagerBuilder""", text);
    }

    [Fact]
    public void Launcher_has_no_bom_and_crlf_lines()
    {
        var bytes = AgentToolInstall.LauncherBytes("v1-x", "%APPDATA%\\M", "%LOCALAPPDATA%\\M")!;
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        var text = Encoding.ASCII.GetString(bytes);
        Assert.StartsWith("@echo off\r\n", text);
        Assert.DoesNotContain("\n", text.Replace("\r\n", ""));
    }

    [Fact]
    public void The_exec_line_ends_the_batch()
    {
        // cmd re-reads a running batch file after each command; a rewrite during a session must never
        // be read by the old cmd. The exec line carries its own exit so cmd reads nothing after it.
        var text = Encoding.ASCII.GetString(AgentToolInstall.LauncherBytes("v1-x", "%APPDATA%\\M", "%LOCALAPPDATA%\\M")!);
        var exec = text.Split("\r\n").Single(l => l.Contains("ModManager.Mcp.exe"));
        Assert.EndsWith("%* & exit /b", exec);
    }

    [Fact]
    public void Non_ascii_that_no_env_var_covers_is_refused()
        => Assert.Null(AgentToolInstall.LauncherBytes("v1-x", @"D:\Données\M", "%LOCALAPPDATA%\\M"));

    [Fact]
    public void Setup_text_quotes_the_launcher_and_round_trips_as_json()
    {
        var launcher = @"C:\Users\José Q\.626modlauncher\bin\626-mcp.cmd";
        Assert.Equal(@"claude mcp add --scope user 626-mod-launcher -- cmd /c ""C:\Users\José Q\.626modlauncher\bin\626-mcp.cmd""",
            AgentToolInstall.ClaudeCodeCommand(launcher));

        using var doc = JsonDocument.Parse(AgentToolInstall.ClaudeDesktopJson(launcher));
        var server = doc.RootElement.GetProperty("mcpServers").GetProperty("626-mod-launcher");
        Assert.Equal("cmd", server.GetProperty("command").GetString());
        Assert.Equal(new[] { "/c", launcher }, server.GetProperty("args").EnumerateArray().Select(a => a.GetString()).ToArray());
    }

    [Fact]
    public void Prune_keeps_the_current_version_only()
    {
        var keep = @"C:\h\mcp\v2-b";
        Assert.Equal(new[] { @"C:\h\mcp\v1-a", @"C:\h\mcp\v0-z" },
            AgentToolInstall.PruneCandidates(new[] { @"C:\h\mcp\v1-a", @"c:\H\MCP\V2-B", @"C:\h\mcp\v0-z" }, keep));
    }

    [Fact]
    public void A_locked_version_folder_is_left_whole()
    {
        var dir = Directory.CreateDirectory(Path.Combine(_root, "v1-a")).FullName;
        var exe = Path.Combine(dir, AgentToolInstall.ServerExe);
        File.WriteAllText(exe, "x");
        File.WriteAllText(Path.Combine(dir, "other.txt"), "y");
        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read)) // a running session
        {
            Assert.False(AgentToolInstall.TryRemoveVersionDir(dir));
            Assert.True(File.Exists(exe));
            Assert.True(File.Exists(Path.Combine(dir, "other.txt")), "nothing removed while the exe is held");
        }
        Assert.True(AgentToolInstall.TryRemoveVersionDir(dir));
        Assert.False(Directory.Exists(dir));
    }
}
```

- [ ] **Step 2: Run the tests and confirm they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter FullyQualifiedName~AgentToolInstallTests`
Expected: a compile error.

- [ ] **Step 3: Implement**

`src/ModManager.Core/AgentTool/AgentToolInstall.cs`:

```csharp
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ModManager.Core.AgentTool;

/// <summary>
/// The pure half of putting the agent tool where an outside client can run it. The App copies the
/// packaged server into <see cref="VersionsDir"/> under a fresh <see cref="StampName"/> and points the
/// <see cref="LauncherPath"/> at it; a running client session keeps its own copy open, so an update never
/// fights a lock (Sanduhr's shipped answer to update-under-lock).
///
/// <para>The launcher holds no absolute path. cmd reads a batch file in the OEM code page, so a user name
/// like "José" written literally would arrive garbled; <c>%~dp0</c> and the user's own folder variables
/// expand at run time and keep the file ASCII.</para>
/// </summary>
public static class AgentToolInstall
{
    public const string ServerExe = "ModManager.Mcp.exe";
    public const string LauncherName = "626-mcp.cmd";
    public const string ServerName = "626-mod-launcher";

    public static string HomeDir(string userProfile) => Path.Combine(userProfile, ".626modlauncher");
    public static string VersionsDir(string home) => Path.Combine(home, "mcp");
    public static string LauncherPath(string home) => Path.Combine(home, "bin", LauncherName);

    public static string StampName(string? fileVersion, DateTime exeWriteUtc)
        => "v" + (string.IsNullOrWhiteSpace(fileVersion) ? "0" : fileVersion.Trim())
           + "-" + exeWriteUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    /// <summary>The path as a cmd expression: the longest matching folder variable as a prefix, literal
    /// <c>%</c> in the rest doubled. A path no variable covers comes back literal (escaped).</summary>
    public static string ToEnvForm(string path, IReadOnlyList<(string Var, string Value)> vars)
    {
        var p = Path.TrimEndingDirectorySeparator(path);
        foreach (var (name, value) in vars.OrderByDescending(v => v.Value.Length))
        {
            var v = Path.TrimEndingDirectorySeparator(value);
            if (v.Length == 0) continue;
            if (p.Equals(v, StringComparison.OrdinalIgnoreCase)) return "%" + name + "%";
            if (p.StartsWith(v + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return "%" + name + "%" + Escape(p[v.Length..]);
        }
        return Escape(p);
    }

    private static string Escape(string literal) => literal.Replace("%", "%%");

    /// <summary>The launcher file's bytes: ASCII, CRLF, no BOM. Null when an expression still holds a
    /// character outside ASCII (a data folder no variable covers), which cmd could not read back.</summary>
    public static byte[]? LauncherBytes(string stampName, string dataRootExpr, string localRootExpr)
    {
        var text =
            "@echo off\r\n" +
            "rem 626 Mod Launcher agent tool. 626 rewrites this file when it updates; edits are replaced.\r\n" +
            $"\"%~dp0..\\mcp\\{stampName}\\{ServerExe}\" --data-root \"{dataRootExpr}\" --local-root \"{localRootExpr}\" %* & exit /b\r\n";
        return text.All(c => c < 0x80) ? Encoding.ASCII.GetBytes(text) : null;
    }

    public static string ClaudeCodeCommand(string launcherPath)
        => $"claude mcp add --scope user {ServerName} -- cmd /c \"{launcherPath}\"";

    public static string ClaudeDesktopJson(string launcherPath)
        => JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["mcpServers"] = new Dictionary<string, object>
                {
                    [ServerName] = new Dictionary<string, object>
                    {
                        ["command"] = "cmd",
                        ["args"] = new[] { "/c", launcherPath },
                    },
                },
            },
            new JsonSerializerOptions { WriteIndented = true });

    public static IReadOnlyList<string> PruneCandidates(IEnumerable<string> versionDirs, string keepDir)
        => versionDirs.Where(d => !string.Equals(
                Path.TrimEndingDirectorySeparator(d), Path.TrimEndingDirectorySeparator(keepDir),
                StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Remove one old server copy, or leave it whole. The exe goes first: if a client session
    /// still runs it, that delete fails and nothing else in the folder is touched, so a pinned copy is
    /// never left half-removed. These are 626's own binaries outside any game folder; the move-not-delete
    /// law covers user and game files, not these.</summary>
    public static bool TryRemoveVersionDir(string dir)
    {
        try
        {
            var exe = Path.Combine(dir, ServerExe);
            if (File.Exists(exe)) File.Delete(exe);
            Directory.Delete(dir, recursive: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
```

- [ ] **Step 4: Run the tests and confirm they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~AgentToolInstallTests|FullyQualifiedName~CorePurityTests"`
Expected: all pass.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/AgentTool/AgentToolInstall.cs tests/ModManager.Tests/AgentTool/AgentToolInstallTests.cs
git commit -m "feat(agent-tool): plan the copy-out, the ASCII launcher and the setup text"
```

---

### Task 5: the App build carries the server in `mcp\`

**Files:**

- Modify: `src/ModManager.App/ModManager.App.csproj` (a new target, after the Store `ItemGroup`)

**Interfaces:**

- Produces: `mcp\ModManager.Mcp.exe` in the Store build output, inside the MSIX, and in any `dotnet publish` output (Velopack). Task 7 reads it at `Path.Combine(AppContext.BaseDirectory, "mcp", "ModManager.Mcp.exe")`.

- [ ] **Step 1: Add the target**

Insert after the Store `<ItemGroup Condition="'$(Configuration)' == 'Store'">` block:

```xml
  <!--
    The agent tool (ModManager.Mcp) rides in the App's payload as mcp\ModManager.Mcp.exe so Settings can
    copy it where an outside MCP client can run it (Core AgentToolInstall). Self-contained single-file,
    UNTRIMMED: trimming disables reflection JSON and the server dies on its first reply (measured
    2026-12-06). Built only for a Store build (the MSIX is made by `dotnet build -c Store`) and for any
    publish (Velopack). A plain Debug/Release build skips it, so dev builds stay fast; Settings then says
    this build doesn't include the agent tool.

    No ProjectReference: the App never links the server. The nested Restore carries a fresh session id so
    the Publish evaluation that follows reads the restored assets, not a stale evaluation (Sanduhr's
    2026-11-19 lesson). RemoveProperties keeps the App's Platform/RID/output dirs from leaking into the
    server build.
  -->
  <PropertyGroup>
    <ShipAgentTool Condition="'$(Configuration)' == 'Store' Or '$(_IsPublishing)' == 'true'">true</ShipAgentTool>
    <AgentToolRid Condition="'$(Platform)' == 'ARM64'">win-arm64</AgentToolRid>
    <AgentToolRid Condition="'$(AgentToolRid)' == ''">win-x64</AgentToolRid>
    <AgentToolStage>$(MSBuildProjectDirectory)\obj\agent-tool\$(Configuration)\$(AgentToolRid)\</AgentToolStage>
  </PropertyGroup>
  <Target Name="PublishAgentTool" BeforeTargets="AssignTargetPaths" Condition="'$(ShipAgentTool)' == 'true'">
    <PropertyGroup>
      <_AgentToolProps>Configuration=$(Configuration);RuntimeIdentifier=$(AgentToolRid);SelfContained=true;PublishSingleFile=true;PublishTrimmed=false;DebugType=none;Version=$(Version)</_AgentToolProps>
    </PropertyGroup>
    <MSBuild Projects="..\ModManager.Mcp\ModManager.Mcp.csproj" Targets="Restore"
             RemoveProperties="Platform;RuntimeIdentifier;SelfContained;OutDir;OutputPath;PublishDir;_IsPublishing"
             Properties="$(_AgentToolProps);MSBuildRestoreSessionId=$([System.Guid]::NewGuid())" />
    <MSBuild Projects="..\ModManager.Mcp\ModManager.Mcp.csproj" Targets="Publish"
             RemoveProperties="Platform;RuntimeIdentifier;SelfContained;OutDir;OutputPath;PublishDir;_IsPublishing"
             Properties="$(_AgentToolProps);PublishDir=$(AgentToolStage)" />
    <Error Condition="!Exists('$(AgentToolStage)ModManager.Mcp.exe')"
           Text="The agent tool did not publish to $(AgentToolStage)ModManager.Mcp.exe." />
    <ItemGroup>
      <Content Include="$(AgentToolStage)ModManager.Mcp.exe" Link="mcp\ModManager.Mcp.exe"
               CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
    </ItemGroup>
  </Target>
```

- [ ] **Step 2: Build the Store flavor and check the output**

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -c Store -p:Platform=x64`
Then: `ls src/ModManager.App/bin/x64/Store/net10.0-windows10.0.19041.0/mcp/`
Expected: `ModManager.Mcp.exe`, about 82 MB, and no `.pdb`.

- [ ] **Step 3: Check the server is in the MSIX payload**

Run:

```bash
python -c "
import zipfile,glob,io
b=sorted(glob.glob('src/ModManager.App/AppPackages/*_Store_Test/*.msixbundle'))[-1]
z=zipfile.ZipFile(b); inner=[n for n in z.namelist() if n.endswith('.msix')][0]
m=zipfile.ZipFile(io.BytesIO(z.read(inner))); print(b, [n for n in m.namelist() if n.startswith('mcp/')])"
```

Expected: `['mcp/ModManager.Mcp.exe']`. If it's missing, the `Content` item was added after the MSIX payload was collected. Move the target to `BeforeTargets="PrepareForBuild"` and rebuild, but keep the item inside the target.

- [ ] **Step 4: Check the Velopack publish output**

Run, with the same arguments `scripts/build-velopack-release.ps1` uses: `dotnet publish src/ModManager.App/ModManager.App.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=embedded -o "$TEMP/vpk-check"`
Then: `ls "$TEMP/vpk-check/mcp/"`
Expected: `ModManager.Mcp.exe`.

- [ ] **Step 5: Run the packaged server over stdio**

Pipe `initialize`, `notifications/initialized`, `tools/list` and `get_server_info` into `bin/x64/Store/.../mcp/ModManager.Mcp.exe`. This is the same probe that ran on 2026-12-06, at `scratchpad/mcp-probe`.
Expected:

- 22 tools;
- `catalogVersion` 8;
- `serverBuiltUtc` not null;
- `dataRoot` is `%APPDATA%\ModManagerBuilder`, expanded.

- [ ] **Step 6: Confirm dev builds didn't slow down**

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`
Expected: no `PublishAgentTool` step in the log and no `mcp\` folder in `bin/x64/Debug`.

- [ ] **Step 7: Commit**

```bash
git add src/ModManager.App/ModManager.App.csproj
git commit -m "build(app): carry the agent tool in mcp\ for Store builds and publishes"
```

---

### Task 6: the seal covers the server

**Files:**

- Modify: `scripts/check-store-seal.ps1`

**Interfaces:**

- Consumes: `mcp\ModManager.Mcp.exe` in the Store output (Task 5).

- [ ] **Step 1: Add the server scan**

After the `$checks` loop and before the Nexus presence block, insert:

```powershell
# ---------------------------------------------------------------------------------------------
# The agent tool ships in the Store package (mcp\ModManager.Mcp.exe, a single-file bundle that carries
# its own copy of ModManager.Core). It must be the SEALED Core: no EAC-disable mechanism. Only Core's
# markers are searched - the bundled .NET runtime legitimately contains AssemblyLoadContext, so the
# App-side loader terms would be false positives here. The bundle stores assemblies uncompressed (never
# set EnableCompressionInSingleFile), which is what makes a byte search meaningful; the presence check
# below proves it found real content rather than passing on an unreadable blob.
$mcpExe = Join-Path $outDir "mcp\ModManager.Mcp.exe"
if (-not (Test-Path $mcpExe)) {
    Write-Host "STORE SEAL FAILED - the agent tool is missing from the Store build (mcp\ModManager.Mcp.exe)." -ForegroundColor Red
    exit 1
}
foreach ($t in @(".626off", "AntiCheatState")) {
    if (Test-SymbolPresent $mcpExe $t @()) { $leaks += "mcp\ModManager.Mcp.exe: '$t'" }
}
$latin1 = [System.Text.Encoding]::GetEncoding(28591)
$mcpHay = $latin1.GetString([System.IO.File]::ReadAllBytes($mcpExe))
foreach ($needed in @("ModManager.Core", "get_what_changed")) {
    if ((Count-Symbol $mcpHay $needed $latin1) -le 0) {
        Write-Host "STORE SEAL FAILED - the agent tool bundle doesn't contain '$needed'; the scan would be vacuous." -ForegroundColor Red
        exit 1
    }
}
```

Change the success line to: `"STORE seal OK - plugin loader + EAC-disable mechanism absent (app and agent tool); $nexusNote."`

- [ ] **Step 2: Run the seal on the Store output**

Run: `pwsh scripts/check-store-seal.ps1 -SkipBuild`
Expected: `STORE seal OK - ... (app and agent tool); Nexus compiled in.`

- [ ] **Step 3: Run the control, which proves the scan can fail**

Publish a FULL single-file server: `dotnet publish src/ModManager.Mcp/ModManager.Mcp.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "$TEMP/mcp-full"`. Then dot-source only the helper functions and run `Test-SymbolPresent "$TEMP/mcp-full/ModManager.Mcp.exe" "AntiCheatState" @()`.
Expected: `True`. If it prints `False`, the bundle isn't byte-searchable and the seal check is worthless. Stop and report.

- [ ] **Step 4: Commit**

```bash
git add scripts/check-store-seal.ps1
git commit -m "build(seal): scan the agent tool bundle for the EAC-disable mechanism"
```

---

### Task 7: the App sets up, refreshes and removes the agent tool

**Files:**

- Create: `src/ModManager.App/Services/AgentToolService.cs`
- Modify: `src/ModManager.App/App.xaml.cs` (one line after the `RemoteManifestSource` refresh, around line 178)

**Interfaces:**

- Consumes:
  - `AgentToolInstall.*` (Task 4);
  - `DataRootProbe.*` (Task 3);
  - `AtomicJson.WriteTextAtomic(string file, string text)`, which writes UTF-8 with no BOM, byte-identical to ASCII for ASCII text;
  - `AppDiagnostics.Log(string source, string message)`.
- Produces (`internal static class AgentToolService`):
  - `bool IsBundled`, `bool IsSetUp`, `string LauncherPath`;
  - `Outcome SetUp()`, `Outcome Remove()`, `void RefreshIfSetUp()`;
  - `record Outcome(bool Ok, string Message)`.

This layer is headless-untestable WinUI app code, so its logic lives in Tasks 3 and 4. Verification is the smoke in Task 10.

- [ ] **Step 1: Write the service**

```csharp
using System.Diagnostics;
using ModManager.Core;
using ModManager.Core.AgentTool;

namespace ModManager.App.Services;

/// <summary>The IO half of the agent tool: copy the packaged server out where an MCP client can run it,
/// write the launcher, prune old copies, remove. The rules (paths, launcher text, which folder is real)
/// are Core's and tested there.</summary>
internal static class AgentToolService
{
    internal sealed record Outcome(bool Ok, string Message);

    private static string PackagedServer => Path.Combine(AppContext.BaseDirectory, "mcp", AgentToolInstall.ServerExe);
    private static string Home => AgentToolInstall.HomeDir(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static bool IsBundled => File.Exists(PackagedServer);
    public static string LauncherPath => AgentToolInstall.LauncherPath(Home);
    public static bool IsSetUp => File.Exists(LauncherPath);

    public static Outcome SetUp()
    {
        try
        {
            if (!IsBundled) return new(false, "This build of 626 doesn't include the agent tool.");

            var stamp = AgentToolInstall.StampName(
                FileVersionInfo.GetVersionInfo(PackagedServer).FileVersion, File.GetLastWriteTimeUtc(PackagedServer));
            var versions = AgentToolInstall.VersionsDir(Home);
            var target = Path.Combine(versions, stamp);
            var targetExe = Path.Combine(target, AgentToolInstall.ServerExe);
            if (!File.Exists(targetExe))
            {
                // Copy beside, then rename into place: a half-copied exe is never what the launcher names.
                var partial = target + ".partial-" + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(partial);
                File.Copy(PackagedServer, Path.Combine(partial, AgentToolInstall.ServerExe));
                Directory.Move(partial, target);
            }

            var vars = new List<(string, string)>
            {
                ("USERPROFILE", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),
                ("APPDATA", Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),
                ("LOCALAPPDATA", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            };
            var family = PackageFamilyName();
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var data = DataRootProbe.Resolve(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModManagerBuilder"),
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Roaming"));
            var local = DataRootProbe.Resolve(
                Path.Combine(localAppData, "ModManagerBuilder"),
                family is null ? null : DataRootProbe.CacheCounterpart(localAppData, family, "Local"));
            foreach (var note in new[] { data.Note, local.Note })
                if (note is not null) AppDiagnostics.Log("agent-tool", note);

            var bytes = AgentToolInstall.LauncherBytes(stamp,
                AgentToolInstall.ToEnvForm(data.Root, vars), AgentToolInstall.ToEnvForm(local.Root, vars));
            if (bytes is null)
                return new(false, "626 couldn't write the launcher: a data folder's path has characters it can't put in one yet.");

            // Rewrite only when it changed: a client session may be running this very file.
            var launcher = LauncherPath;
            if (!File.Exists(launcher) || !File.ReadAllBytes(launcher).AsSpan().SequenceEqual(bytes))
                AtomicJson.WriteTextAtomic(launcher, System.Text.Encoding.ASCII.GetString(bytes));

            foreach (var old in AgentToolInstall.PruneCandidates(
                         Directory.GetDirectories(versions).Where(d => !d.Contains(".partial-")), target))
                AgentToolInstall.TryRemoveVersionDir(old); // a copy a session still runs stays for next time

            return new(true, "The agent tool is set up. Add it to Claude with the command below.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex);
            return new(false, ErrorRemedy.Describe(ex));
        }
    }

    /// <summary>After an update, move an existing setup to the new server. Silent: a failure leaves the
    /// previous launcher and copy working, and is logged.</summary>
    public static void RefreshIfSetUp()
    {
        if (!IsSetUp || !IsBundled) return;
        var r = SetUp();
        if (!r.Ok) AppDiagnostics.Log("agent-tool", "refresh: " + r.Message);
    }

    public static Outcome Remove()
    {
        try
        {
            if (File.Exists(LauncherPath)) File.Delete(LauncherPath);
            var versions = AgentToolInstall.VersionsDir(Home);
            var held = 0;
            if (Directory.Exists(versions))
                foreach (var d in Directory.GetDirectories(versions))
                    if (!AgentToolInstall.TryRemoveVersionDir(d)) held++;
            foreach (var dir in new[] { Path.Combine(Home, "bin"), versions, Home })
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);

            var tail = $" Claude still lists {AgentToolInstall.ServerName} until you remove it there: "
                       + $"claude mcp remove --scope user {AgentToolInstall.ServerName}.";
            return held == 0
                ? new(true, "The agent tool is removed." + tail)
                : new(true, "The agent tool is removed. One copy is still open in a Claude session and goes the next time you set up or remove." + tail);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log("agent-tool", ex);
            return new(false, ErrorRemedy.Describe(ex));
        }
    }

    private static string? PackageFamilyName()
    {
        try { return Windows.ApplicationModel.Package.Current.Id.FamilyName; }
        catch { return null; } // unpackaged (Velopack, dev): no redirection to account for
    }
}
```

Check `ErrorRemedy.Describe` before writing this. Settings already calls `ModManager.Core.ErrorRemedy.Describe(ex)` (`SettingsDialog.xaml.cs:160`), so it exists. Also confirm that `AppDiagnostics.Log` has both the `(string, Exception)` and the `(string, string)` overload (`AppDiagnostics.cs:20-23`).

- [ ] **Step 2: Hook the refresh into startup**

In `App.xaml.cs`, after `_ = AppHost.Services.GetRequiredService<RemoteManifestSource>().RefreshAsync();`, add:

```csharp
        // Keep a set-up agent tool on this version's server (copy + repoint; old copies go once no
        // Claude session holds them). Fire-and-forget; a failure keeps the previous launcher working.
        _ = Task.Run(ModManager.App.Services.AgentToolService.RefreshIfSetUp);
```

- [ ] **Step 3: Build**

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`
Expected: success with no warnings.

- [ ] **Step 4: Commit**

```bash
git add src/ModManager.App/Services/AgentToolService.cs src/ModManager.App/App.xaml.cs
git commit -m "feat(agent-tool): set up, refresh and remove the agent tool from the app"
```

---

### Task 8: Settings gets an "Agent tool" section

**Files:**

- Modify: `src/ModManager.App/SettingsDialog.xaml` (a new group after the `SettingsGroup.archive` group and its divider)
- Modify: `src/ModManager.App/SettingsDialog.xaml.cs` (handlers plus an initial-state call where the dialog initializes its other sections)
- Modify: `.claude/rules/automation-ids.md` (record the new ids; the file needs `git add -f`)

**Interfaces:**

- Consumes: `AgentToolService` (Task 7) and `AgentToolInstall.ClaudeCodeCommand` / `ClaudeDesktopJson` (Task 4).

- [ ] **Step 1: Stop the app and clean before editing XAML**

Run: `Get-Process ModManager.App -ErrorAction SilentlyContinue | Stop-Process; Remove-Item -Recurse -Force src/ModManager.App/obj`

- [ ] **Step 2: Add the XAML group**

Insert after the archive group's following `<Border ... BorderThickness="0,1,0,0" .../>`:

```xml
            <!-- ============ Agent tool ============ -->
            <StackPanel AutomationProperties.AutomationId="SettingsGroup.agent-tool"
                        AutomationProperties.Name="Agent tool" Spacing="{StaticResource SpaceM}">
                <TextBlock Text="Agent tool" FontWeight="SemiBold" FontSize="{StaticResource RowTitleFontSize}" />
                <TextBlock TextWrapping="Wrap" Foreground="{StaticResource ThemeInkSoft}" FontSize="{StaticResource BodyFontSize}"
                           Text="Lets Claude, or another app that speaks MCP, read your games and mods and make changes through the same checks 626 uses. It runs on this PC only, and only when that app starts it." />
                <Button AutomationProperties.AutomationId="SettingsAgentToolSetUp" x:Name="AgentToolSetUpButton"
                        Content="Set up the agent tool" Click="OnAgentToolSetUp" />
                <StackPanel x:Name="AgentToolReadyPanel" Spacing="8" Visibility="Collapsed">
                    <TextBlock Text="For Claude Code, run this once in a terminal:" FontSize="{StaticResource BodyFontSize}" />
                    <TextBox AutomationProperties.AutomationId="SettingsAgentToolCommand" AutomationProperties.Name="Claude Code command"
                             x:Name="AgentToolCommandBox" IsReadOnly="True" TextWrapping="Wrap" FontFamily="Consolas" />
                    <Button AutomationProperties.AutomationId="SettingsAgentToolCopyCommand" Content="Copy command" Click="OnAgentToolCopyCommand" />
                    <TextBlock Text="For Claude Desktop, add this to its config file:" FontSize="{StaticResource BodyFontSize}" />
                    <TextBox AutomationProperties.AutomationId="SettingsAgentToolJson" AutomationProperties.Name="Claude Desktop config"
                             x:Name="AgentToolJsonBox" IsReadOnly="True" AcceptsReturn="True" TextWrapping="Wrap" FontFamily="Consolas" />
                    <Button AutomationProperties.AutomationId="SettingsAgentToolCopyJson" Content="Copy JSON" Click="OnAgentToolCopyJson" />
                    <Button AutomationProperties.AutomationId="SettingsAgentToolRemove" Content="Remove the agent tool" Click="OnAgentToolRemove" />
                </StackPanel>
                <TextBlock x:Name="AgentToolStatusText" AutomationProperties.AutomationId="SettingsAgentToolStatus"
                           AutomationProperties.LiveSetting="Polite"
                           Foreground="{StaticResource ThemeInkSoft}" FontSize="{StaticResource BodyFontSize}"
                           TextWrapping="Wrap" IsTextSelectionEnabled="True" />
            </StackPanel>

            <Border BorderBrush="{StaticResource ThemeBorder}" BorderThickness="0,1,0,0" Margin="0,8,0,0" />
```

- [ ] **Step 3: Add the code-behind**

In `SettingsDialog.xaml.cs`, call `ShowAgentToolState();` from the constructor or initialization method, next to where the archive or leftovers sections are initialized. Then add:

```csharp
    private void ShowAgentToolState()
    {
        var setUp = AgentToolService.IsSetUp;
        AgentToolSetUpButton.Visibility = setUp ? Visibility.Collapsed : Visibility.Visible;
        AgentToolSetUpButton.IsEnabled = AgentToolService.IsBundled;
        AgentToolReadyPanel.Visibility = setUp ? Visibility.Visible : Visibility.Collapsed;
        if (setUp)
        {
            AgentToolCommandBox.Text = AgentToolInstall.ClaudeCodeCommand(AgentToolService.LauncherPath);
            AgentToolJsonBox.Text = AgentToolInstall.ClaudeDesktopJson(AgentToolService.LauncherPath);
        }
        else if (!AgentToolService.IsBundled)
        {
            AgentToolStatusText.Text = "This build of 626 doesn't include the agent tool.";
        }
    }

    private async void OnAgentToolSetUp(object sender, RoutedEventArgs e)
    {
        AgentToolSetUpButton.IsEnabled = false;
        AgentToolStatusText.Text = "Setting up the agent tool…";
        var r = await Task.Run(AgentToolService.SetUp);
        AgentToolStatusText.Text = r.Message;
        ShowAgentToolState();
    }

    private async void OnAgentToolRemove(object sender, RoutedEventArgs e)
    {
        var r = await Task.Run(AgentToolService.Remove);
        AgentToolStatusText.Text = r.Message;
        ShowAgentToolState();
    }

    private void OnAgentToolCopyCommand(object sender, RoutedEventArgs e) => CopyText(AgentToolCommandBox.Text, "Command copied.");
    private void OnAgentToolCopyJson(object sender, RoutedEventArgs e) => CopyText(AgentToolJsonBox.Text, "JSON copied.");

    private void CopyText(string text, string done)
    {
        var pkg = new Windows.ApplicationModel.DataTransfer.DataPackage();
        pkg.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pkg);
        AgentToolStatusText.Text = done;
    }
```

Add `using ModManager.App.Services;` and `using ModManager.Core.AgentTool;` if they aren't there yet. If the file already has a `CopyText` helper, name this one `CopyAgentToolText`.

- [ ] **Step 4: Record the ids**

Append to `.claude/rules/automation-ids.md`:

```markdown
Added with the agent tool in the installers (`SettingsDialog.xaml`): the group `SettingsGroup.agent-tool` (with a Name, so the
panel surfaces), `SettingsAgentToolSetUp`, `SettingsAgentToolCommand`, `SettingsAgentToolCopyCommand`, `SettingsAgentToolJson`,
`SettingsAgentToolCopyJson`, `SettingsAgentToolRemove` and the status `TextBlock` `SettingsAgentToolStatus`. Not walked on a live
tree yet.
```

- [ ] **Step 5: Build and walk the tree**

Run the Store build: `dotnet build src/ModManager.App/ModManager.App.csproj -c Store -p:Platform=x64`. Then run the Store output's exe directly, as an unpackaged smoke of the UI. Open Settings and use `scripts/uia-lib.ps1` to find:

- `SettingsAgentToolSetUp`, which must be enabled, because `mcp\` is present;
- `SettingsAgentToolStatus`.

Invoke Set up, then confirm that `SettingsAgentToolCommand` holds a `claude mcp add --scope user 626-mod-launcher -- cmd /c "...626-mcp.cmd"` line. Invoke `SettingsAgentToolRemove` and confirm the Set up button returns.

Restore afterwards. Remove the agent tool through the button, so that `%USERPROFILE%\.626modlauncher` is gone. If it's still there, move it to the scratchpad; don't delete it.

Then update the "Not walked on a live tree yet" line to "Walked live YYYY-MM-DD".

- [ ] **Step 6: Commit**

```bash
git add src/ModManager.App/SettingsDialog.xaml src/ModManager.App/SettingsDialog.xaml.cs
git add -f .claude/rules/automation-ids.md
git commit -m "feat(settings): set up the agent tool and copy the Claude command"
```

---

### Task 9: docs say how to get it

**Files:**

- Modify: `README.md`. Replace the stale roadmap line 102 ("Agent access — write tools..."), and add a short "Agent tool" section describing the Settings path.
- Modify: `PRIVACY.md`. Add an agent-tool row and add `%USERPROFILE%\.626modlauncher\` to Removal.
- Modify: `docs/smoke-tests/pending.md`. Add the four smoke cases from Task 10, marked pending.

- [ ] **Step 1: README**

Add under the features or how-it-works area, matching the README's builder-to-builder voice:

```markdown
### Agent tool

626 can hand Claude (or any app that speaks MCP) a passenger seat. In **Settings → Agent tool**, click
**Set up the agent tool**, then run the command it shows once in a terminal:

    claude mcp add --scope user 626-mod-launcher -- cmd /c "C:\Users\<you>\.626modlauncher\bin\626-mcp.cmd"

From then on Claude can list your games and mods, read what changed since your last good setup, and
make changes through the same checks the app uses: a ban-risk game still needs your acknowledgment,
removing a mod still needs an explicit confirm, and every change lands in an audit log. It runs on
your PC only, and only when Claude starts it. **Remove the agent tool** in the same place takes it
back out.
```

Delete the roadmap bullet at line 102, which says write tools are "Next". They have shipped since then.

- [ ] **Step 2: PRIVACY.md**

Add a row or paragraph alongside the existing data-location rows:

```markdown
**Agent tool.** If you set it up, 626 copies its agent-tool program to `%USERPROFILE%\.626modlauncher\`.
It runs only when an app you connected (such as Claude) starts it, talks to that app over a local pipe,
and makes no network connections of its own. It sends nothing to 626Labs. It reads and changes the same
on-device data the launcher does, and logs every call to `agent-log.jsonl` in the launcher's data folder.
```

Append `%USERPROFILE%\.626modlauncher\` to the Removal list.

- [ ] **Step 3: Smoke entries**

Add a "Agent tool in the installers" section to `docs/smoke-tests/pending.md`, with the four cases from Task 10 written as steps and expected outcomes.

- [ ] **Step 4: Commit**

```bash
git add README.md PRIVACY.md docs/smoke-tests/pending.md
git commit -m "docs(agent-tool): how to set it up, privacy row, smoke cases"
```

---

### Task 10: live smokes, and only then the PR

The Store-specific path can only be proven packaged. Every case restores the rig.

- [ ] **Step 1: Fresh-identity packaged install.** This proves the data root.
  - Loose-register the Store build's inner msix under a throwaway identity, the 0.29.0 recipe in `docs/store-listing-0.29.0.md`. Give the manifest a new Name, such as `626LabsLLC.626ModLauncher.SmokeAgent`, and a new DisplayName.
  - **Before launching**, confirm the throwaway can't see the real folders. It will, because `%APPDATA%\ModManagerBuilder` exists on Neb, and an existing real folder means writes pass straight through. So rename `%APPDATA%\ModManagerBuilder` and `%LOCALAPPDATA%\ModManagerBuilder` aside for the duration.
    - **Ask Este first.** That folder holds his real registry, and the running Store app must be closed.
    - The alternative is a clean Windows user account.
  - In the throwaway: add a test game, then click Set up.
  - Read `626-mcp.cmd`. `--data-root` must name `%LOCALAPPDATA%\Packages\<throwaway family>\LocalCache\Roaming\ModManagerBuilder`.
  - Pipe JSON-RPC into `cmd /c "<launcher>"`, exactly as Claude would run it. `list_games` returns the test game, and `get_server_info` reports that LocalCache `dataRoot`.
  - Restore:
    - remove the throwaway package;
    - rename the real folders back, and diff `games.json` against the copy taken before;
    - move `.626modlauncher` to the scratchpad.

- [ ] **Step 2: Update under lock.**
  - Start a stdio server from the launcher and keep it open.
  - Rebuild with a bumped `-p:Version`, and run the app so `RefreshIfSetUp` fires.
  - Expected: a new stamp folder appears, the launcher points at it, and the old folder is still whole while the old server runs, then gone after the next Set up.

- [ ] **Step 3: Velopack.**
  - Build the GitHub flavor with `scripts/build-velopack-release.ps1`, then install, or run the publish output's exe.
  - Click Set up. `--data-root` is `%APPDATA%\ModManagerBuilder`, and `list_games` returns the real registry read-only.

- [ ] **Step 4: A write through the gates.**
  - Through the launcher, call `set_mod_enabled` on a ban-risk game without acknowledgment.
  - It's refused, nothing moves, and the refusal is in `agent-log.jsonl`. Diff `list_mods` before and after (memory: smoke runs touch real mods).

- [ ] **Step 5: The real Claude registration.** Optional, and only with Este's go-ahead, because it edits his Claude config.
  - Run the copied `claude mcp add` line, then confirm `/mcp` in a fresh Claude Code session lists `626-mod-launcher` connected.
  - Remove it afterwards with `claude mcp remove --scope user 626-mod-launcher`.

- [ ] **Step 6: Record the passes.** Mark each case passed in `docs/smoke-tests/pending.md` with the date, then commit.

- [ ] **Step 7: Full suite, seal, then the PR.**
  - `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj` passes.
  - `pwsh scripts/check-store-seal.ps1` passes. This run rebuilds, which is correct for a pre-PR check.
  - Push `feat/agent-tool-in-installers` and open a PR into `master`. The body summarizes the cut and links the spec and this plan.
  - Merge only on Este's OK.

## After merge (release time, not this plan)

- **Store submission:**
  - reviewer letter: the second executable, copy-out on click, local stdio only, no network, what an agent can change and the gates;
  - what's-new;
  - `docs/store-listing-<version>.md`;
  - the size jump of about 35 MB, noted in the listing doc.
- **The 626labs.dev privacy page:** a Hub issue with the agent-tool row, the same text as `PRIVACY.md`.
- **Release notes:** the v0.29.0 sentence becomes true history. The next version's notes say the agent tool ships in both installers.
