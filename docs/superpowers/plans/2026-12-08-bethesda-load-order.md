# Bethesda load order (Plugins.txt) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make turn on, turn off and Reorder write `Plugins.txt` on Skyrim Special Edition, Fallout 4 and Starfield, add a missing-master chip, and capture `Plugins.txt` in restore points, without breaking any operating law.

**Architecture:** Pure Core units under `src/ModManager.Core/Plugins/` parse and edit `Plugins.txt` byte-exactly, read plugin headers, map game × store to the file, and enforce the engine's order rules. A `PluginsTxtSync` glue class is called from the existing `Scanner` toggle and load-order paths, so every caller (row toggle, bulk, loadouts, Play vanilla, Safe Clear, the agent tool) gets the behavior with no extra wiring. The App adds the load-order group headers, the chip and its action, and a Store-build check that the write wasn't redirected into the package's LocalCache.

**Tech Stack:** .NET 10, C#, xUnit, WinUI 3 (App only).

**Spec:** `docs/superpowers/specs/2026-12-08-bethesda-load-order-design.md`

## Global Constraints

- Core stays pure: no `Microsoft.UI.*` / `Windows.*` / WinRT in `src/ModManager.Core/`. `CorePurityTests` must stay green. `System.Diagnostics.Process` is allowed (it is plain .NET).
- `TreatWarningsAsErrors` is global. Nullable is on everywhere.
- Never run bare `dotnet test` / `dotnet build` at the repo root. Core tests: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. App: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`.
- `Plugins.txt` untouched lines stay byte-exact, line endings and BOM included. Read and write it as Latin-1 (one byte per char), never UTF-8.
- Every write re-reads the file first, edits only the lines it means to change, and never appends a duplicate line.
- Atomic temp + rename for every write. A snapshot of the previous bytes goes to `<c.DataDir>/plugins-txt/<yyyyMMddTHHmmssfffZ>.txt` before each write. The 10 newest are kept. `c.DataDir` is already per game, so the spec's `<gameId>` level is dropped (see the plan note in the spec).
- Refusal sentences, verbatim:
  - No file: `Launch the game once first, so it creates its plugin list.`
  - Running: `Close {GameName} first. It rewrites its plugin list when it exits, and that would undo this change.`
  - Non-ASCII name: `626 can't list "{plugin}" in Plugins.txt yet: its name has characters outside plain English letters and numbers.`
- On-disk JSON is camelCase (`.claude/rules/camelcase-json-on-disk.md`). New shapes: `anchors: [{ plugin, anchor }]` in the holding `meta.json`, and `pluginsTxt: { path, sha256 }` in the restore-point game archive. Both ship with a key-string round-trip test.
- Every new interactive or asserted control ships with an `AutomationProperties.AutomationId` in the same commit (`.claude/rules/automation-ids.md`): `StateChip.missing-master` (bound from the Core chip id), `LoadOrderGroup.masters`, `LoadOrderGroup.plugins`.
- No emoji in code, commits or UI strings. UI copy is sentence case with a period at the end.
- Commits: conventional (`feat(load-order)`, `test(load-order)`, `docs(load-order)`), each ending with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Work on a `feat/bethesda-load-order` branch cut from `master` after the spec branch merges (or from `docs/bethesda-load-order-spec` if it hasn't yet). Merge via PR only.

## Review Focus

1. **Existing plugin installs from older 626 builds.** Those rows are "on" in 626, but the game appended their lines as inactive. Nothing in this plan auto-activates them. Turning a row off and on fixes it, and so does applying a Reorder (which activates every listed plugin). A reviewer should confirm that neither path throws on such a row, and that the chip's action is absent rather than a no-op button for them. Pinned by `Reorder_activates_an_enabled_row_whose_line_is_inactive` in Task 7.
2. **The game rewrites the file between 626's read and write.** Design: re-read inside `Edit`, refuse while running. Pinned by `Edit_rereads_so_an_outside_change_since_the_last_read_survives` in Task 5.
3. **The same plugin under two capitalizations.** All matching is `OrdinalIgnoreCase`. Pinned by `Activate_matches_an_existing_line_regardless_of_case` in Task 1.
4. **A row with several plugins where a later write step fails.** One `Edit` call covers every plugin in the row, so the file never holds half a row. Pinned by `A_failed_write_during_turn_off_puts_every_file_back_and_leaves_Plugins_txt_as_it_was` in Task 6, using a two-plugin row.
5. **An older `meta.json` without `anchors`.** It must turn on at the end of the list, not throw. Pinned by `A_hold_record_without_anchors_turns_on_at_the_end` in Task 6.

---

## File structure

| File | Responsibility |
|---|---|
| Create `src/ModManager.Core/Plugins/PluginsTxt.cs` | In-memory model of the `*` format. Parse, query, edit, serialize. No I/O. |
| Create `src/ModManager.Core/Plugins/PluginHeader.cs` | TES4 header reader: master flag, light flag, `MAST` list. Unknown → `null`. |
| Create `src/ModManager.Core/Plugins/BethesdaPluginsPath.cs` | `BethesdaGame` / `BethesdaStore` enums, game and store detection, folder table, light flag per game. |
| Create `src/ModManager.Core/Plugins/PluginsTxtEnvironment.cs` | Process-wide defaults plus per-test (`AsyncLocal`) overrides for the LocalAppData root and the running-game probe. |
| Create `src/ModManager.Core/RestorePoints/SystemProcessProbe.cs` | The real `IGameRunningProbe`, moved from the App so Core and the agent tool share it. |
| Create `src/ModManager.Core/Plugins/PluginOrderRules.cs` | Groups, move validation, missing-master detection. Pure. |
| Create `src/ModManager.Core/Plugins/PluginsTxtFile.cs` | File I/O: read, re-read-then-edit, snapshot + prune, atomic write, restore bytes. `PluginsTxtException`. |
| Create `src/ModManager.Core/Plugins/PluginsTxtSync.cs` | Glue for `Scanner`: is this game in scope, which location it governs, guards, deactivate-with-anchors, activate-at-anchors. |
| Create `src/ModManager.Core/Plugins/PluginsTxtRedirect.cs` | Pure check: does a LocalCache counterpart of `Plugins.txt` exist. |
| Modify `src/ModManager.Core/AtomicJson.cs` | Add `WriteBytesAtomic`. |
| Modify `src/ModManager.Core/Scanner.cs` | `DisabledMeta.Anchors`; hooks in `DisableEntry` and `EnableMod`; Plugins.txt mode in `GetLoadOrder` / `ApplyLoadOrder`; `GetPluginLoadOrderAsync`; `FindMissingMastersAsync`. |
| Modify `src/ModManager.Core/LoadOrderSupport.cs` | `LoadOrderMechanism.PluginsTxt`; reworded `BethesdaReason`; `LoadOrderApplyResult.Refusal`. |
| Modify `src/ModManager.Core/GameStateStrip.cs` | `MissingMaster` condition and the `missing-master` chip. |
| Modify `src/ModManager.Core/RestorePoints/RestorePointManifest.cs`, `RestorePointEngine.cs`, `RestorePointOverlay.cs` | Capture and restore `Plugins.txt`. |
| Modify `src/ModManager.App/Services/GameProcessProbe.cs` | Forward to `SystemProcessProbe`. |
| Create `src/ModManager.App/Services/PluginsTxtWriteCheck.cs` | App adapter: the package family name and the LocalCache check. |
| Modify `src/ModManager.App/ViewModels/MainViewModel.cs`, `ModRowViewModel.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs` | Group headers, Plugins.txt reorder flow, chip condition and action, redirect warning. |
| Create tests under `tests/ModManager.Tests/Plugins/` | One file per Core unit, plus `PluginFixture.cs` and `PluginsTxtTestEnvironment.cs` (module initializer). |
| Modify `.claude/rules/camelcase-json-on-disk.md`, `.claude/rules/automation-ids.md`, `docs/smoke-tests/pending.md` | Record the new shapes, ids and live runs. |

---

### Task 0: Pin the external facts the tables depend on

Three values in this plan come from memory, not measurement. Confirm each one before writing the code that uses it. Record what you found in the ledger. Where a source disagrees with this plan, the source wins: change the table and its test to match, and ledger a `Ruling:`.

**Files:** none (research only).

- [ ] **Step 1: The `%LOCALAPPDATA%` folder names for Fallout 4 and Starfield on each store**

Read libloadorder's game settings (`https://github.com/loot/libloadorder`, `src/game_settings.rs`, the function that builds the app-data folder name). Expected, per this plan's table in Task 3:

| Game | Steam | Microsoft | GOG | Epic |
|---|---|---|---|---|
| Skyrim SE | `Skyrim Special Edition` | `Skyrim Special Edition MS` | `Skyrim Special Edition GOG` | `Skyrim Special Edition EPIC` |
| Fallout 4 | `Fallout4` | `Fallout4 MS` | `Fallout4` | `Fallout4 EPIC` |
| Starfield | `Starfield` | `Starfield` | `Starfield` | `Starfield` |

Skyrim SE's Microsoft entry was measured on Neb on 2026-12-08. The rest are unverified.

- [ ] **Step 2: Which flags hoist a plugin into the masters group, and Starfield's light-flag value**

Read esplugin (`https://github.com/Ortham/esplugin`, `src/plugin.rs`: `is_master_file`, `is_light_plugin`) and libloadorder's load-order validity rules. Expected:
- A plugin loads in the masters group when it has the master flag (`0x1`) or a `.esm` / `.esl` extension. **The light flag on its own (a light `.esp`) does not hoist.** The approved spec says light-flagged files group as masters. If esplugin agrees with this plan, the spec is wrong on that line. Fix the spec line in the same commit as Task 4 and tell Este in the final message.
- Light flag: `0x200` for Skyrim SE and Fallout 4. Starfield: confirm the value (believed `0x100`).

- [ ] **Step 3: Record**

Append one ledger line per fact: `Task 0: <fact> — <source URL + function> — <matches plan | Ruling: changed X to Y>`.

---

### Task 1: `PluginsTxt`, the in-memory model

**Files:**
- Create: `src/ModManager.Core/Plugins/PluginsTxt.cs`
- Test: `tests/ModManager.Tests/Plugins/PluginsTxtTests.cs`

**Interfaces:**
- Produces:
  - `sealed class PluginsTxt`:
    - `static PluginsTxt Parse(byte[] bytes)`
    - `byte[] Serialize()`
    - `IReadOnlyList<string> ActiveInOrder { get; }`
    - `bool IsListed(string name)`, `bool IsActive(string name)`
    - `string? AnchorFor(string name)`
    - `void Activate(string name, string? below)`
    - `void Deactivate(string name)`
    - `void Reorder(IReadOnlyList<string> orderedActive)`
    - `static bool IsSafeName(string name)`
    - `static string UnsafeNameMessage(string name)`

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtTests
{
    // The exact bytes Game Pass Skyrim SE 1.7.104 wrote on Neb, 2026-12-08: header only, LF, no BOM.
    internal const string RealHeader =
        "# This file is used by Skyrim to keep track of your downloaded content.\n# Please do not modify this file.\n";

    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    private static string S(byte[] b) => Encoding.Latin1.GetString(b);

    [Theory]
    [InlineData(RealHeader)]
    [InlineData("# header\r\n*A.esp\r\nB.esp\r\n")]
    [InlineData("# x\n*A.esp\n# another tool's note\nB.esp")]  // no trailing newline
    [InlineData("# x\n*A.esp\r\nB.esp\n")]  // mixed endings
    public void Round_trip_without_edits_is_byte_identical(string text)
        => Assert.Equal(B(text), PluginsTxt.Parse(B(text)).Serialize());

    [Fact]
    public void Round_trip_keeps_a_bom_and_an_edit_keeps_it_too()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(B("# x\r\n*A.esp\r\n")).ToArray();
        Assert.Equal(bytes, PluginsTxt.Parse(bytes).Serialize());
        var t = PluginsTxt.Parse(bytes);
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(B("# x\r\n*A.esp\r\n*B.esp\r\n")).ToArray(), t.Serialize());
    }

    [Fact]
    public void A_cp1252_byte_in_another_tools_line_survives_a_round_trip()
    {
        var bytes = B("# caf\u00e9 notes\n*A.esp\n");
        var t = PluginsTxt.Parse(bytes);
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(B("# caf\u00e9 notes\n*A.esp\n*B.esp\n"), t.Serialize());
    }

    [Fact]
    public void ActiveInOrder_lists_only_starred_lines_in_file_order()
    {
        var t = PluginsTxt.Parse(B("# h\n*B.esp\nC.esp\n*A.esm\n"));
        Assert.Equal(new[] { "B.esp", "A.esm" }, t.ActiveInOrder);
        Assert.True(t.IsListed("C.esp"));
        Assert.False(t.IsActive("C.esp"));
    }

    [Fact]
    public void Activate_below_an_anchor_inserts_directly_under_it()
    {
        var t = PluginsTxt.Parse(B(RealHeader + "*A.esp\n*C.esp\n"));
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal(RealHeader + "*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_below_an_anchor_whose_line_is_gone_goes_to_the_end()
    {
        var t = PluginsTxt.Parse(B(RealHeader + "*A.esp\n"));
        t.Activate("B.esp", below: "Gone.esp");
        Assert.Equal(RealHeader + "*A.esp\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_into_a_header_only_file_with_no_trailing_newline_adds_one_first()
    {
        var t = PluginsTxt.Parse(B("# h"));
        t.Activate("A.esp", below: null);
        Assert.Equal("# h\n*A.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_flips_an_existing_inactive_line_in_place_when_there_is_no_anchor()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n*C.esp\n"));
        t.Activate("B.esp", below: null);
        Assert.Equal("# h\n*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_moves_an_existing_line_below_its_anchor_with_no_duplicate()
    {
        // The probe's trap: the game had already appended an inactive line.
        var t = PluginsTxt.Parse(B("# h\n*A.esp\n*C.esp\nB.esp\n"));
        t.Activate("B.esp", below: "A.esp");
        Assert.Equal("# h\n*A.esp\n*B.esp\n*C.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Activate_matches_an_existing_line_regardless_of_case()
    {
        var t = PluginsTxt.Parse(B("# h\nmymod.esp\n"));
        t.Activate("MyMod.esp", below: null);
        Assert.Equal("# h\n*mymod.esp\n", S(t.Serialize()));
        Assert.True(t.IsActive("MYMOD.ESP"));
    }

    [Fact]
    public void Deactivate_removes_the_line_and_leaves_other_tools_lines_in_place()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\n# kept by another tool\n*B.esp\n"));
        t.Deactivate("A.esp");
        Assert.Equal("# h\n# kept by another tool\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void AnchorFor_is_the_nearest_plugin_line_above_active_or_not()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n# note\n*C.esp\n"));
        Assert.Equal("B.esp", t.AnchorFor("C.esp"));
        Assert.Null(t.AnchorFor("A.esp"));
        Assert.Null(t.AnchorFor("Missing.esp"));
    }

    [Fact]
    public void Reorder_refills_the_active_slots_and_leaves_inactive_and_comment_lines_put()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nX.esp\n*B.esp\n# note\n*C.esp\n"));
        t.Reorder(new[] { "C.esp", "A.esp", "B.esp" });
        Assert.Equal("# h\n*C.esp\nX.esp\n*A.esp\n# note\n*B.esp\n", S(t.Serialize()));
    }

    [Fact]
    public void Reorder_activates_a_listed_plugin_that_was_inactive_or_absent()
    {
        var t = PluginsTxt.Parse(B("# h\n*A.esp\nB.esp\n"));
        t.Reorder(new[] { "B.esp", "A.esp", "N.esp" });
        Assert.Equal(new[] { "B.esp", "A.esp", "N.esp" }, t.ActiveInOrder);
        Assert.Equal(3, S(t.Serialize()).Split('\n').Count(l => l.StartsWith('*')));
    }

    [Theory]
    [InlineData("MyMod.esp", true)]
    [InlineData("Unofficial Skyrim Special Edition Patch.esp", true)]
    [InlineData("Caf\u00e9.esp", false)]
    [InlineData("*Star.esp", false)]
    [InlineData("#Hash.esp", false)]
    [InlineData("NotAPlugin.bsa", false)]
    public void IsSafeName_accepts_only_printable_ascii_plugin_names(string name, bool safe)
        => Assert.Equal(safe, PluginsTxt.IsSafeName(name));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtTests"`
Expected: build FAILS with `The type or namespace name 'Plugins' does not exist in the namespace 'ModManager.Core'`.

- [ ] **Step 3: Write the implementation**

```csharp
using System.Text;

namespace ModManager.Core.Plugins;

/// <summary>
/// A <c>Plugins.txt</c> in the asterisk format Skyrim SE, Fallout 4 and Starfield use: a line is a plugin,
/// a leading <c>*</c> means it loads, <c>#</c> starts a comment. Every line keeps its own bytes and its own
/// line ending, so a file 626 didn't change serializes back identically, whatever other tools wrote in it.
///
/// <para>Latin-1 on both sides: one byte per char, so a byte that isn't valid UTF-8 (a Windows-1252 note
/// from another tool) round-trips exactly. 626 refuses to WRITE a name outside printable ASCII
/// (<see cref="IsSafeName"/>), so it never has to guess the encoding of a name it adds.</para>
/// </summary>
public sealed class PluginsTxt
{
    private sealed class Line
    {
        public required string Text;
        public required string End;
        public bool IsPlugin => Text.Length > 0 && !Text.TrimStart().StartsWith('#') && Text.Trim().Length > 0;
        public bool Active => IsPlugin && Text.StartsWith('*');
        public string Name => Text.TrimStart('*').Trim();
    }

    private readonly bool _bom;
    private readonly List<Line> _lines;
    private readonly string _newline;

    private PluginsTxt(bool bom, List<Line> lines, string newline) { _bom = bom; _lines = lines; _newline = newline; }

    public static PluginsTxt Parse(byte[] bytes)
    {
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var text = Encoding.Latin1.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        var lines = new List<Line>();
        var i = 0;
        while (i < text.Length)
        {
            var nl = text.IndexOf('\n', i);
            if (nl < 0) { lines.Add(new Line { Text = text[i..], End = "" }); break; }
            var crlf = nl > i && text[nl - 1] == '\r';
            lines.Add(new Line { Text = text[i..(crlf ? nl - 1 : nl)], End = crlf ? "\r\n" : "\n" });
            i = nl + 1;
        }
        var crlfCount = lines.Count(l => l.End == "\r\n");
        var lfCount = lines.Count(l => l.End == "\n");
        return new PluginsTxt(bom, lines, crlfCount > lfCount ? "\r\n" : "\n");
    }

    public byte[] Serialize()
    {
        var body = Encoding.Latin1.GetBytes(string.Concat(_lines.Select(l => l.Text + l.End)));
        return _bom ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(body).ToArray() : body;
    }

    public IReadOnlyList<string> ActiveInOrder => _lines.Where(l => l.Active).Select(l => l.Name).ToList();

    public bool IsListed(string name) => IndexOf(name) >= 0;

    public bool IsActive(string name) => IndexOf(name) is var i && i >= 0 && _lines[i].Active;

    /// <summary>The nearest plugin line above <paramref name="name"/>'s, active or not. Null when it is the
    /// first plugin or isn't listed.</summary>
    public string? AnchorFor(string name)
    {
        var i = IndexOf(name);
        for (var j = i - 1; j >= 0; j--) if (_lines[j].IsPlugin) return _lines[j].Name;
        return null;
    }

    /// <summary>Make <paramref name="name"/> load. With an anchor that is listed, the line ends up directly
    /// below it; an anchor that is gone, or none, keeps an existing line where it is and appends a new one.
    /// Never leaves two lines for one plugin.</summary>
    public void Activate(string name, string? below)
    {
        var existing = IndexOf(name);
        var anchor = below is null ? -1 : IndexOf(below);
        if (existing >= 0 && anchor < 0)
        {
            _lines[existing].Text = "*" + _lines[existing].Name;
            return;
        }
        if (existing >= 0)
        {
            _lines.RemoveAt(existing);
            if (existing < anchor) anchor--;
        }
        var line = new Line { Text = "*" + name, End = _newline };
        if (anchor >= 0) _lines.Insert(anchor + 1, line);
        else Append(line);
    }

    /// <summary>Remove <paramref name="name"/>'s line. The file is about to leave <c>Data</c>, and the game
    /// drops lines for missing files on its next launch anyway.</summary>
    public void Deactivate(string name)
    {
        var i = IndexOf(name);
        if (i >= 0) _lines.RemoveAt(i);
    }

    /// <summary>Put the active plugins in <paramref name="orderedActive"/>'s order. A listed plugin that is
    /// inactive or absent is activated first. Inactive lines, comments and active plugins not in the list
    /// stay exactly where they are: only the slots the listed plugins occupy are refilled.</summary>
    public void Reorder(IReadOnlyList<string> orderedActive)
    {
        string? previous = null;
        foreach (var name in orderedActive)
        {
            if (!IsActive(name)) Activate(name, previous);
            previous = name;
        }
        var wanted = new HashSet<string>(orderedActive, StringComparer.OrdinalIgnoreCase);
        var slots = _lines.Select((l, i) => (l, i)).Where(x => x.l.Active && wanted.Contains(x.l.Name)).Select(x => x.i).ToList();
        for (var k = 0; k < slots.Count; k++) _lines[slots[k]].Text = "*" + orderedActive[k];
    }

    public static bool IsSafeName(string name)
        => name.Length > 0
           && name.All(ch => ch >= 0x20 && ch <= 0x7E)
           && name[0] is not '*' and not '#'
           && LoadOrderSupport.IsPluginFile(name);

    public static string UnsafeNameMessage(string name)
        => $"626 can't list \"{name}\" in Plugins.txt yet: its name has characters outside plain English letters and numbers.";

    private int IndexOf(string name)
        => _lines.FindIndex(l => l.IsPlugin && string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

    private void Append(Line line)
    {
        if (_lines.Count > 0 && _lines[^1].End.Length == 0) _lines[^1].End = _newline;
        _lines.Add(line);
    }
}
```

Note on `Reorder` slots: the slot count equals `orderedActive.Count` only when every listed name is active by then, which the first loop guarantees. Keep that loop first.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtTests"`
Expected: PASS, every test.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/Plugins/PluginsTxt.cs tests/ModManager.Tests/Plugins/PluginsTxtTests.cs
git commit -m "feat(load-order): byte-exact Plugins.txt model with anchored activate and reorder"
```

---

### Task 2: `PluginHeader` and the plugin fixture builder

**Files:**
- Create: `src/ModManager.Core/Plugins/PluginHeader.cs`
- Create: `tests/ModManager.Tests/Plugins/PluginFixture.cs`
- Test: `tests/ModManager.Tests/Plugins/PluginHeaderTests.cs`

**Interfaces:**
- Produces:
  - `sealed record PluginHeader(bool IsMaster, bool IsLight, IReadOnlyList<string> Masters)`
  - `static PluginHeader? Parse(ReadOnlySpan<byte> bytes, uint lightFlag)`
  - `static PluginHeader? Read(string path, uint lightFlag)`: null when the file is unreadable or malformed.
  - Tests: `PluginFixture.Build(uint flags = 0, params string[] masters) : byte[]` and `PluginFixture.Write(string path, uint flags = 0, params string[] masters)`.

- [ ] **Step 1: Write the fixture builder and the failing tests**

`tests/ModManager.Tests/Plugins/PluginFixture.cs`:

```csharp
using System.Text;

namespace ModManager.Tests.Plugins;

/// <summary>Builds a minimal real plugin: a TES4 record with HEDR, CNAM and one MAST+DATA pair per master.
/// The same layout the 2026-12-08 probe launched Skyrim SE with. Plugins are built, never checked in.</summary>
internal static class PluginFixture
{
    public const uint Master = 0x1;
    public const uint Light = 0x200;

    public static byte[] Build(uint flags = 0, params string[] masters)
    {
        using var data = new MemoryStream();
        using (var w = new BinaryWriter(data, Encoding.ASCII, leaveOpen: true))
        {
            void Sub(string type, byte[] payload)
            {
                w.Write(Encoding.ASCII.GetBytes(type));
                w.Write((ushort)payload.Length);
                w.Write(payload);
            }
            var hedr = new byte[12];
            BitConverter.GetBytes(1.71f).CopyTo(hedr, 0);
            BitConverter.GetBytes(0x800u).CopyTo(hedr, 8);
            Sub("HEDR", hedr);
            Sub("CNAM", Encoding.ASCII.GetBytes("626 probe\0"));
            foreach (var m in masters)
            {
                Sub("MAST", Encoding.ASCII.GetBytes(m + "\0"));
                Sub("DATA", new byte[8]);
            }
        }
        var body = data.ToArray();
        using var rec = new MemoryStream();
        using (var r = new BinaryWriter(rec, Encoding.ASCII, leaveOpen: true))
        {
            r.Write(Encoding.ASCII.GetBytes("TES4"));
            r.Write((uint)body.Length);
            r.Write(flags);
            r.Write(0u);
            r.Write(0u);
            r.Write((ushort)44);
            r.Write((ushort)0);
            r.Write(body);
        }
        return rec.ToArray();
    }

    public static void Write(string path, uint flags = 0, params string[] masters)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Build(flags, masters));
    }
}
```

`tests/ModManager.Tests/Plugins/PluginHeaderTests.cs`:

```csharp
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginHeaderTests
{
    private const uint SseLight = 0x200;

    [Fact]
    public void A_plain_plugin_has_no_flags_and_no_masters()
    {
        var h = PluginHeader.Parse(PluginFixture.Build(), SseLight)!;
        Assert.False(h.IsMaster);
        Assert.False(h.IsLight);
        Assert.Empty(h.Masters);
    }

    [Fact]
    public void The_master_flag_reads_as_master()
        => Assert.True(PluginHeader.Parse(PluginFixture.Build(PluginFixture.Master), SseLight)!.IsMaster);

    [Fact]
    public void The_light_flag_reads_as_light_and_not_as_master()
    {
        var h = PluginHeader.Parse(PluginFixture.Build(PluginFixture.Light), SseLight)!;
        Assert.True(h.IsLight);
        Assert.False(h.IsMaster);
    }

    [Fact]
    public void Two_masters_read_in_order()
        => Assert.Equal(new[] { "Skyrim.esm", "SkyUI_SE.esp" },
            PluginHeader.Parse(PluginFixture.Build(0, "Skyrim.esm", "SkyUI_SE.esp"), SseLight)!.Masters);

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(30)]
    public void A_truncated_file_reads_as_unknown(int keep)
        => Assert.Null(PluginHeader.Parse(PluginFixture.Build(0, "Skyrim.esm").AsSpan(0, keep), SseLight));

    [Fact]
    public void Garbage_reads_as_unknown()
        => Assert.Null(PluginHeader.Parse(Enumerable.Range(0, 200).Select(i => (byte)(i * 37)).ToArray(), SseLight));

    [Fact]
    public void A_missing_file_reads_as_unknown_without_throwing()
        => Assert.Null(PluginHeader.Read(Path.Combine(Path.GetTempPath(), "626-no-such-plugin.esp"), SseLight));
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginHeaderTests"`
Expected: build FAILS, `PluginHeader` not found.

- [ ] **Step 3: Write the implementation**

```csharp
using System.Buffers.Binary;
using System.Text;

namespace ModManager.Core.Plugins;

/// <summary>What a plugin's TES4 header says: its master flag, its light flag and the masters it names.
/// Anything malformed reads as null, "unknown", and callers treat unknown as a regular plugin with no
/// masters to check. A turn-on is never blocked because a header couldn't be read.</summary>
public sealed record PluginHeader(bool IsMaster, bool IsLight, IReadOnlyList<string> Masters)
{
    private const int RecordHeader = 24;
    private const int MaxRead = 1 << 20;

    public static PluginHeader? Read(string path, uint lightFlag)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var head = new byte[RecordHeader];
            if (fs.ReadAtLeast(head, RecordHeader, throwOnEndOfStream: false) < RecordHeader) return null;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(head.AsSpan(4));
            if (size > MaxRead) return null;
            var all = new byte[RecordHeader + (int)size];
            head.CopyTo(all, 0);
            if (fs.ReadAtLeast(all.AsSpan(RecordHeader), (int)size, throwOnEndOfStream: false) < size) return null;
            return Parse(all, lightFlag);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static PluginHeader? Parse(ReadOnlySpan<byte> b, uint lightFlag)
    {
        if (b.Length < RecordHeader || !b[..4].SequenceEqual("TES4"u8)) return null;
        var size = BinaryPrimitives.ReadUInt32LittleEndian(b[4..]);
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(b[8..]);
        if (size > MaxRead || RecordHeader + (long)size > b.Length) return null;
        var data = b.Slice(RecordHeader, (int)size);
        var masters = new List<string>();
        var p = 0;
        while (p < data.Length)
        {
            if (p + 6 > data.Length) return null;
            var type = data.Slice(p, 4);
            var len = BinaryPrimitives.ReadUInt16LittleEndian(data[(p + 4)..]);
            p += 6;
            if (p + len > data.Length) return null;
            if (type.SequenceEqual("MAST"u8))
            {
                var s = data.Slice(p, len);
                var z = s.IndexOf((byte)0);
                masters.Add(Encoding.Latin1.GetString(z >= 0 ? s[..z] : s));
            }
            p += len;
        }
        return new PluginHeader((flags & 0x1) != 0, (flags & lightFlag) != 0, masters);
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginHeaderTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/Plugins/PluginHeader.cs tests/ModManager.Tests/Plugins/PluginFixture.cs tests/ModManager.Tests/Plugins/PluginHeaderTests.cs
git commit -m "feat(load-order): read plugin master and light flags and MAST lists"
```

---

### Task 3: Game and store detection, the folder table, and the test environment

**Files:**
- Create: `src/ModManager.Core/Plugins/BethesdaPluginsPath.cs`
- Create: `src/ModManager.Core/Plugins/PluginsTxtEnvironment.cs`
- Create: `src/ModManager.Core/RestorePoints/SystemProcessProbe.cs`
- Modify: `src/ModManager.App/Services/GameProcessProbe.cs` (forward to Core)
- Create: `tests/ModManager.Tests/Plugins/PluginsTxtTestEnvironment.cs`
- Test: `tests/ModManager.Tests/Plugins/BethesdaPluginsPathTests.cs`

**Interfaces:**
- Consumes: `ManifestIdLookup.EntryFor(GameEntry?)`, `IGameRunningProbe`, `ProcessNameMatch.AnyRunning`.
- Produces:
  - `enum BethesdaGame { SkyrimSE, Fallout4, Starfield }`, `enum BethesdaStore { Steam, Microsoft, Gog, Epic }`.
  - `static class BethesdaPluginsPath`:
    - `BethesdaGame? GameOf(GameEntry game, string gameRoot)`
    - `BethesdaStore StoreOf(string? storeSource, string gameRoot)`
    - `string FolderName(BethesdaGame g, BethesdaStore s)`
    - `string PluginsTxtPath(string localAppData, BethesdaGame g, BethesdaStore s)`
    - `uint LightFlag(BethesdaGame g)`
  - `static class PluginsTxtEnvironment`:
    - `string LocalAppData { get; }`
    - `IGameRunningProbe RunningProbe { get; }`
    - settable `string? DefaultLocalAppData`, settable `IGameRunningProbe DefaultProbe`
    - `IDisposable Use(string? localAppData = null, IGameRunningProbe? probe = null)`
  - `sealed class SystemProcessProbe : IGameRunningProbe`

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class BethesdaPluginsPathTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-bpp-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private string Root(params string[] files)
    {
        var r = Path.Combine(_root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(r);
        foreach (var f in files) File.WriteAllText(Path.Combine(r, f), "x");
        return r;
    }

    [Theory]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Steam, "Skyrim Special Edition")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Microsoft, "Skyrim Special Edition MS")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Gog, "Skyrim Special Edition GOG")]
    [InlineData(BethesdaGame.SkyrimSE, BethesdaStore.Epic, "Skyrim Special Edition EPIC")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Steam, "Fallout4")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Microsoft, "Fallout4 MS")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Gog, "Fallout4")]
    [InlineData(BethesdaGame.Fallout4, BethesdaStore.Epic, "Fallout4 EPIC")]
    [InlineData(BethesdaGame.Starfield, BethesdaStore.Steam, "Starfield")]
    [InlineData(BethesdaGame.Starfield, BethesdaStore.Microsoft, "Starfield")]
    public void Each_game_and_store_maps_to_its_folder(BethesdaGame g, BethesdaStore s, string folder)
        => Assert.Equal(folder, BethesdaPluginsPath.FolderName(g, s));

    [Fact]
    public void PluginsTxtPath_joins_the_root_folder_and_file()
        => Assert.Equal(Path.Combine("C:\\LA", "Skyrim Special Edition MS", "Plugins.txt"),
            BethesdaPluginsPath.PluginsTxtPath("C:\\LA", BethesdaGame.SkyrimSE, BethesdaStore.Microsoft));

    [Theory]
    [InlineData("SkyrimSE.exe", BethesdaGame.SkyrimSE)]
    [InlineData("Fallout4.exe", BethesdaGame.Fallout4)]
    [InlineData("Starfield.exe", BethesdaGame.Starfield)]
    public void A_game_with_no_manifest_identity_is_known_by_its_executable(string exe, BethesdaGame g)
        => Assert.Equal(g, BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", GameName = "Custom" }, Root(exe)));

    [Fact]
    public void A_bethesda_game_outside_scope_is_null()
        => Assert.Null(BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", GameName = "Custom" }, Root("Oblivion.exe")));

    [Fact]
    public void A_manifest_id_wins_without_an_executable()
        => Assert.Equal(BethesdaGame.Fallout4,
            BethesdaPluginsPath.GameOf(new GameEntry { Engine = "bethesda", ManifestId = "fallout-4" }, Root()));

    [Theory]
    [InlineData("xbox", BethesdaStore.Microsoft)]
    [InlineData("gog", BethesdaStore.Gog)]
    [InlineData("epic", BethesdaStore.Epic)]
    [InlineData("steam", BethesdaStore.Steam)]
    public void A_recorded_store_source_wins_over_a_contradicting_install_folder(string source, BethesdaStore s)
        => Assert.Equal(s, BethesdaPluginsPath.StoreOf(source, Root("MicrosoftGame.config")));

    [Theory]
    [InlineData("MicrosoftGame.config", BethesdaStore.Microsoft)]
    [InlineData("appxmanifest.xml", BethesdaStore.Microsoft)]
    [InlineData("Galaxy64.dll", BethesdaStore.Gog)]
    [InlineData("EOSSDK-Win64-Shipping.dll", BethesdaStore.Epic)]
    [InlineData("steam_api64.dll", BethesdaStore.Steam)]
    public void With_no_recorded_store_the_install_folder_decides(string marker, BethesdaStore s)
        => Assert.Equal(s, BethesdaPluginsPath.StoreOf("manual", Root(marker)));

    [Fact]
    public void An_unknown_install_folder_falls_back_to_steam()
        => Assert.Equal(BethesdaStore.Steam, BethesdaPluginsPath.StoreOf(null, Root()));

    [Fact]
    public void Starfield_uses_its_own_light_flag()
        => Assert.NotEqual(BethesdaPluginsPath.LightFlag(BethesdaGame.SkyrimSE), BethesdaPluginsPath.LightFlag(BethesdaGame.Starfield));
}
```

Apply the Task 0 results to the folder table rows and the Starfield light-flag test before running.

`tests/ModManager.Tests/Plugins/PluginsTxtTestEnvironment.cs`:

```csharp
using System.Runtime.CompilerServices;
using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;

namespace ModManager.Tests.Plugins;

/// <summary>No test may ever read or write the real %LOCALAPPDATA% Plugins.txt (Neb has a live Skyrim SE),
/// or ask the real process list. Set once for the whole test assembly; a test that needs a Plugins.txt
/// uses <see cref="PluginsTxtEnvironment.Use"/> with its own temp folder.</summary>
internal static class PluginsTxtTestEnvironment
{
    [ModuleInitializer]
    internal static void Init()
    {
        PluginsTxtEnvironment.DefaultLocalAppData = TestSupport.TempDir("mmb-localappdata-");
        PluginsTxtEnvironment.DefaultProbe = new FixedProbe(false);
    }

    internal sealed class FixedProbe(bool running) : IGameRunningProbe
    {
        public bool AnyRunning(GameEntry game) => running;
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~BethesdaPluginsPathTests"`
Expected: build FAILS, `BethesdaPluginsPath` not found.

- [ ] **Step 3: Write the implementation**

`src/ModManager.Core/Plugins/BethesdaPluginsPath.cs`:

```csharp
namespace ModManager.Core.Plugins;

public enum BethesdaGame { SkyrimSE, Fallout4, Starfield }
public enum BethesdaStore { Steam, Microsoft, Gog, Epic }

/// <summary>Which in-scope Creation Engine game this is, which store it came from, and where its Plugins.txt
/// lives. Skyrim SE's Microsoft folder ("Skyrim Special Edition MS") was measured on Game Pass, 2026-12-08;
/// the rest follow libloadorder (see the plan's Task 0 ledger lines).</summary>
public static class BethesdaPluginsPath
{
    public static BethesdaGame? GameOf(GameEntry game, string gameRoot)
    {
        var byId = ManifestIdLookup.EntryFor(game)?.Id switch
        {
            "skyrim-se" => BethesdaGame.SkyrimSE,
            "fallout-4" => BethesdaGame.Fallout4,
            "starfield" => BethesdaGame.Starfield,
            _ => (BethesdaGame?)null,
        };
        if (byId is not null) return byId;
        foreach (var g in Enum.GetValues<BethesdaGame>())
            if (File.Exists(Path.Combine(gameRoot, ExeName(g)))) return g;
        return null;
    }

    public static BethesdaStore StoreOf(string? storeSource, string gameRoot)
    {
        switch (storeSource?.ToLowerInvariant())
        {
            case "xbox": return BethesdaStore.Microsoft;
            case "gog": return BethesdaStore.Gog;
            case "epic": return BethesdaStore.Epic;
            case "steam": return BethesdaStore.Steam;
        }
        bool Has(string f) => File.Exists(Path.Combine(gameRoot, f));
        if (Has("MicrosoftGame.config") || Has("appxmanifest.xml")) return BethesdaStore.Microsoft;
        if (Has("Galaxy64.dll") || Directory.EnumerateFiles(gameRoot, "goggame-*.info").Any()) return BethesdaStore.Gog;
        if (Has("EOSSDK-Win64-Shipping.dll")) return BethesdaStore.Epic;
        return BethesdaStore.Steam;
    }

    public static string FolderName(BethesdaGame g, BethesdaStore s) => (g, s) switch
    {
        (BethesdaGame.SkyrimSE, BethesdaStore.Steam) => "Skyrim Special Edition",
        (BethesdaGame.SkyrimSE, BethesdaStore.Microsoft) => "Skyrim Special Edition MS",
        (BethesdaGame.SkyrimSE, BethesdaStore.Gog) => "Skyrim Special Edition GOG",
        (BethesdaGame.SkyrimSE, BethesdaStore.Epic) => "Skyrim Special Edition EPIC",
        (BethesdaGame.Fallout4, BethesdaStore.Microsoft) => "Fallout4 MS",
        (BethesdaGame.Fallout4, BethesdaStore.Epic) => "Fallout4 EPIC",
        (BethesdaGame.Fallout4, _) => "Fallout4",
        (BethesdaGame.Starfield, _) => "Starfield",
        _ => throw new ArgumentOutOfRangeException(nameof(g)),
    };

    public static string PluginsTxtPath(string localAppData, BethesdaGame g, BethesdaStore s)
        => Path.Combine(localAppData, FolderName(g, s), "Plugins.txt");

    public static uint LightFlag(BethesdaGame g) => g == BethesdaGame.Starfield ? 0x100u : 0x200u;

    public static string ExeName(BethesdaGame g) => g switch
    {
        BethesdaGame.SkyrimSE => "SkyrimSE.exe",
        BethesdaGame.Fallout4 => "Fallout4.exe",
        _ => "Starfield.exe",
    };
}
```

`Directory.EnumerateFiles` throws on a missing root. Guard with `Directory.Exists(gameRoot) &&` in that line.

`src/ModManager.Core/RestorePoints/SystemProcessProbe.cs`: move the body of `src/ModManager.App/Services/GameProcessProbe.cs` (both methods, unchanged, including the fail-closed comment) into a Core class `public sealed class SystemProcessProbe : IGameRunningProbe` in namespace `ModManager.Core.RestorePoints`. Then reduce the App file to:

```csharp
using ModManager.Core;
using ModManager.Core.RestorePoints;

namespace ModManager.App.Services;

/// <summary>App-side IGameRunningProbe. The logic lives in Core (<see cref="SystemProcessProbe"/>) so the
/// Plugins.txt guard and the agent tool share it.</summary>
public sealed class GameProcessProbe : IGameRunningProbe
{
    private readonly SystemProcessProbe _inner = new();
    public bool AnyRunning(GameEntry game) => _inner.AnyRunning(game);
}
```

`src/ModManager.Core/Plugins/PluginsTxtEnvironment.cs`:

```csharp
using ModManager.Core.RestorePoints;

namespace ModManager.Core.Plugins;

/// <summary>Where 626 looks for Plugins.txt and how it asks whether the game is running. Process-wide
/// defaults for the app and the agent tool; a per-flow override for tests, which must never touch the
/// real LocalAppData.</summary>
public static class PluginsTxtEnvironment
{
    private static readonly AsyncLocal<string?> LocalOverride = new();
    private static readonly AsyncLocal<IGameRunningProbe?> ProbeOverride = new();

    public static string? DefaultLocalAppData { get; set; }
    public static IGameRunningProbe DefaultProbe { get; set; } = new SystemProcessProbe();

    public static string LocalAppData => LocalOverride.Value ?? DefaultLocalAppData
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static IGameRunningProbe RunningProbe => ProbeOverride.Value ?? DefaultProbe;

    public static IDisposable Use(string? localAppData = null, IGameRunningProbe? probe = null)
    {
        var (oldLocal, oldProbe) = (LocalOverride.Value, ProbeOverride.Value);
        if (localAppData is not null) LocalOverride.Value = localAppData;
        if (probe is not null) ProbeOverride.Value = probe;
        return new Restore(() => { LocalOverride.Value = oldLocal; ProbeOverride.Value = oldProbe; });
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass, then the purity guard**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~BethesdaPluginsPathTests|FullyQualifiedName~CorePurityTests"`
Expected: PASS.

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64` (app not running).
Expected: Build succeeded, 0 warnings.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/Plugins/BethesdaPluginsPath.cs src/ModManager.Core/Plugins/PluginsTxtEnvironment.cs src/ModManager.Core/RestorePoints/SystemProcessProbe.cs src/ModManager.App/Services/GameProcessProbe.cs tests/ModManager.Tests/Plugins/PluginsTxtTestEnvironment.cs tests/ModManager.Tests/Plugins/BethesdaPluginsPathTests.cs
git commit -m "feat(load-order): find Plugins.txt per game and store; move the process probe into Core"
```

---

### Task 4: `PluginOrderRules`

**Files:**
- Create: `src/ModManager.Core/Plugins/PluginOrderRules.cs`
- Test: `tests/ModManager.Tests/Plugins/PluginOrderRulesTests.cs`
- Modify (only if Task 0 Step 2 confirmed it): `docs/superpowers/specs/2026-12-08-bethesda-load-order-design.md`, the `PluginOrderRules` row and Review focus item 3, to say a light `.esp` without the master flag groups as a regular plugin.

**Interfaces:**
- Consumes: `PluginHeader`.
- Produces:
  - `enum PluginGroup { Masters, Plugins }`
  - `sealed record PluginFacts(string Name, PluginHeader? Header)`
  - `sealed record MissingMaster(string Plugin, string Master, string? OffRow)`
  - `static class PluginOrderRules`:
    - `PluginGroup GroupOf(string name, PluginHeader? header)`
    - `string? Validate(IReadOnlyList<PluginFacts> order)`: null when valid, else the refusal sentence.
    - `string GroupRefusal(string plugin, string master)`
    - `IReadOnlyList<MissingMaster> FindMissing(IReadOnlyList<PluginFacts> active, Func<string, bool> isImplicit, Func<string, string?> offRowFor)`

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginOrderRulesTests
{
    private static PluginHeader H(bool master = false, bool light = false, params string[] masters) => new(master, light, masters);
    private static PluginFacts F(string name, PluginHeader? h = null) => new(name, h);

    [Theory]
    [InlineData("A.esm", false, false, PluginGroup.Masters)]
    [InlineData("A.esl", false, false, PluginGroup.Masters)]
    [InlineData("A.esp", true, false, PluginGroup.Masters)]
    [InlineData("A.esp", false, true, PluginGroup.Plugins)]   // a light .esp is not hoisted (Task 0)
    [InlineData("A.esp", false, false, PluginGroup.Plugins)]
    public void Group_follows_the_engine_rule(string name, bool master, bool light, PluginGroup g)
        => Assert.Equal(g, PluginOrderRules.GroupOf(name, H(master, light)));

    [Fact]
    public void An_unreadable_header_groups_by_extension_alone()
    {
        Assert.Equal(PluginGroup.Plugins, PluginOrderRules.GroupOf("A.esp", null));
        Assert.Equal(PluginGroup.Masters, PluginOrderRules.GroupOf("A.esm", null));
    }

    [Fact]
    public void Masters_first_then_plugins_is_valid()
        => Assert.Null(PluginOrderRules.Validate(new[] { F("M.esm"), F("A.esp"), F("B.esp") }));

    [Fact]
    public void A_plugin_above_a_master_is_refused_with_its_sentence()
    {
        var why = PluginOrderRules.Validate(new[] { F("A.esp"), F("M.esm") });
        Assert.Equal("A.esp is a regular plugin, so it loads after every master. 626 won't place it above M.esm.", why);
    }

    [Fact]
    public void A_plugin_above_its_own_master_is_refused_with_its_sentence()
    {
        var why = PluginOrderRules.Validate(new[] { F("Patch.esp", H(masters: "Base.esp")), F("Base.esp") });
        Assert.Equal("Patch.esp needs Base.esp, so it has to load after it. 626 won't move it above Base.esp.", why);
    }

    [Fact]
    public void A_master_named_but_not_in_the_list_is_not_an_order_problem()
        => Assert.Null(PluginOrderRules.Validate(new[] { F("Patch.esp", H(masters: "Skyrim.esm")) }));

    [Fact]
    public void Missing_masters_are_found_and_implicit_ones_are_not()
    {
        var active = new[] { F("A.esp", H(masters: new[] { "Skyrim.esm", "SkyUI_SE.esp", "Lib.esm" })), F("Lib.esm") };
        var missing = PluginOrderRules.FindMissing(active, m => m == "Skyrim.esm", _ => null);
        Assert.Equal(new[] { new MissingMaster("A.esp", "SkyUI_SE.esp", null) }, missing);
    }

    [Fact]
    public void A_master_that_is_installed_but_off_names_its_row()
    {
        var active = new[] { F("A.esp", H(masters: "SkyUI_SE.esp")) };
        var missing = PluginOrderRules.FindMissing(active, _ => false, m => m == "SkyUI_SE.esp" ? "SkyUI_SE" : null);
        Assert.Equal("SkyUI_SE", Assert.Single(missing).OffRow);
    }

    [Fact]
    public void Master_matching_ignores_case()
        => Assert.Empty(PluginOrderRules.FindMissing(new[] { F("A.esp", H(masters: "lib.ESM")), F("Lib.esm") }, _ => false, _ => null));

    [Fact]
    public void An_unreadable_header_is_never_reported_missing_anything()
        => Assert.Empty(PluginOrderRules.FindMissing(new[] { F("A.esp", null) }, _ => false, _ => null));
}
```

If Task 0 found that the light flag DOES hoist, flip the fourth `InlineData` row to `PluginGroup.Masters`, keep the spec as written, and ledger the Ruling.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginOrderRulesTests"`
Expected: build FAILS, `PluginOrderRules` not found.

- [ ] **Step 3: Write the implementation**

```csharp
namespace ModManager.Core.Plugins;

public enum PluginGroup { Masters, Plugins }

public sealed record PluginFacts(string Name, PluginHeader? Header);

/// <param name="OffRow">The 626 row holding <paramref name="Master"/> turned off, when there is one. The chip
/// offers "Turn on" only then.</param>
public sealed record MissingMaster(string Plugin, string Master, string? OffRow);

/// <summary>The engine's own order rules and nothing more: masters load before regular plugins whatever
/// the file says, and a plugin can't load before a master it names. 626 refuses an order that breaks
/// either, and never sorts one into shape behind the user's back.</summary>
public static class PluginOrderRules
{
    public static PluginGroup GroupOf(string name, PluginHeader? header)
    {
        var ext = Path.GetExtension(name);
        if (ext.Equals(".esm", StringComparison.OrdinalIgnoreCase) || ext.Equals(".esl", StringComparison.OrdinalIgnoreCase))
            return PluginGroup.Masters;
        return header?.IsMaster == true ? PluginGroup.Masters : PluginGroup.Plugins;
    }

    public static string GroupRefusal(string plugin, string master)
        => $"{plugin} is a regular plugin, so it loads after every master. 626 won't place it above {master}.";

    public static string MasterRefusal(string plugin, string master)
        => $"{plugin} needs {master}, so it has to load after it. 626 won't move it above {master}.";

    public static string? Validate(IReadOnlyList<PluginFacts> order)
    {
        var lastMaster = -1;
        for (var i = 0; i < order.Count; i++)
            if (GroupOf(order[i].Name, order[i].Header) == PluginGroup.Masters) lastMaster = i;
        for (var i = 0; i < lastMaster; i++)
            if (GroupOf(order[i].Name, order[i].Header) == PluginGroup.Plugins)
                return GroupRefusal(order[i].Name, order[lastMaster].Name);

        var index = order.Select((f, i) => (f.Name, i))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < order.Count; i++)
            foreach (var m in order[i].Header?.Masters ?? Array.Empty<string>())
                if (index.TryGetValue(m, out var j) && j > i)
                    return MasterRefusal(order[i].Name, order[j].Name);
        return null;
    }

    public static IReadOnlyList<MissingMaster> FindMissing(IReadOnlyList<PluginFacts> active,
        Func<string, bool> isImplicit, Func<string, string?> offRowFor)
    {
        var on = new HashSet<string>(active.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        var result = new List<MissingMaster>();
        foreach (var f in active)
            foreach (var m in f.Header?.Masters ?? Array.Empty<string>())
                if (!on.Contains(m) && !isImplicit(m))
                    result.Add(new MissingMaster(f.Name, m, offRowFor(m)));
        return result;
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginOrderRulesTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/Plugins/PluginOrderRules.cs tests/ModManager.Tests/Plugins/PluginOrderRulesTests.cs docs/superpowers/specs/2026-12-08-bethesda-load-order-design.md
git commit -m "feat(load-order): masters-first and needs-its-master rules, missing-master finder"
```

---

### Task 5: `PluginsTxtFile`, the I/O layer

**Files:**
- Modify: `src/ModManager.Core/AtomicJson.cs` (add `WriteBytesAtomic`)
- Create: `src/ModManager.Core/Plugins/PluginsTxtFile.cs`
- Test: `tests/ModManager.Tests/Plugins/PluginsTxtFileTests.cs`

**Interfaces:**
- Consumes: `PluginsTxt`.
- Produces:
  - `AtomicJson.WriteBytesAtomic(string file, byte[] bytes)`
  - `sealed class PluginsTxtException : InvalidOperationException` with ctor `(string message)`
  - `static class PluginsTxtFile`:
    - `const string NoFileMessage`
    - `PluginsTxt Read(string path)`, throws `PluginsTxtException(NoFileMessage)` when the file is missing
    - `byte[] ReadBytes(string path)`
    - `void Edit(string path, string snapshotDir, Action<PluginsTxt> change)`: re-reads, applies, snapshots, writes atomically, and skips the write when the bytes are unchanged
    - `void WriteBytes(string path, string snapshotDir, byte[] bytes)`
    - `[ThreadStatic] internal static Action<string>? BeforeWriteForTests`

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtFileTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptf-");
    private string FilePath => Path.Combine(_root, "Skyrim Special Edition MS", "Plugins.txt");
    private string Snaps => Path.Combine(_root, "data", "plugins-txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private void Seed(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllBytes(FilePath, Encoding.Latin1.GetBytes(text));
    }

    [Fact]
    public void A_missing_file_is_refused_with_the_launch_first_sentence()
    {
        var e = Assert.Throws<PluginsTxtException>(() => PluginsTxtFile.Read(FilePath));
        Assert.Equal("Launch the game once first, so it creates its plugin list.", e.Message);
        Assert.Throws<PluginsTxtException>(() => PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null)));
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Edit_writes_the_change_and_snapshots_the_previous_bytes()
    {
        Seed(PluginsTxtTests.RealHeader);
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null));
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n", File.ReadAllText(FilePath, Encoding.Latin1));
        var snap = Assert.Single(Directory.GetFiles(Snaps, "*.txt"));
        Assert.Equal(PluginsTxtTests.RealHeader, File.ReadAllText(snap, Encoding.Latin1));
    }

    [Fact]
    public void Edit_rereads_so_an_outside_change_since_the_last_read_survives()
    {
        Seed("# h\n*A.esp\n");
        var stale = PluginsTxtFile.Read(FilePath);
        Seed("# h\n*A.esp\n*FromTheGame.esp\n");   // the game rewrote it
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("B.esp", "A.esp"));
        Assert.Equal("# h\n*A.esp\n*B.esp\n*FromTheGame.esp\n", File.ReadAllText(FilePath, Encoding.Latin1));
        Assert.Single(stale.ActiveInOrder);
    }

    [Fact]
    public void An_edit_that_changes_nothing_writes_nothing_and_snapshots_nothing()
    {
        Seed("# h\n*A.esp\n");
        var before = File.GetLastWriteTimeUtc(FilePath);
        PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("A.esp", null));
        Assert.Equal(before, File.GetLastWriteTimeUtc(FilePath));
        Assert.False(Directory.Exists(Snaps) && Directory.GetFiles(Snaps).Length > 0);
    }

    [Fact]
    public void Only_the_ten_newest_snapshots_are_kept_and_the_live_file_is_never_touched_by_pruning()
    {
        Seed("# h\n");
        for (var i = 0; i < 12; i++)
            PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate($"P{i}.esp", null));
        Assert.Equal(10, Directory.GetFiles(Snaps, "*.txt").Length);
        Assert.Contains("*P11.esp", File.ReadAllText(FilePath, Encoding.Latin1));
    }

    [Fact]
    public void A_failed_write_leaves_the_file_byte_identical()
    {
        Seed("# h\n*A.esp\n");
        var before = File.ReadAllBytes(FilePath);
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try
        {
            Assert.Throws<IOException>(() => PluginsTxtFile.Edit(FilePath, Snaps, t => t.Activate("B.esp", null)));
        }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void WriteBytes_restores_exact_bytes_with_a_snapshot_first()
    {
        Seed("# h\n*Changed.esp\n");
        var original = Encoding.Latin1.GetBytes("# h\r\n*A.esp\r\n");
        PluginsTxtFile.WriteBytes(FilePath, Snaps, original);
        Assert.Equal(original, File.ReadAllBytes(FilePath));
        Assert.Single(Directory.GetFiles(Snaps, "*.txt"));
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtFileTests"`
Expected: build FAILS, `PluginsTxtFile` not found.

- [ ] **Step 3: Write the implementation**

Add to `AtomicJson` (same pattern as `WriteTextAtomic`):

```csharp
    /// <summary>Atomically write raw bytes (Plugins.txt, which is byte-exact Latin-1): temp file, then rename.</summary>
    public static void WriteBytesAtomic(string file, byte[] bytes)
    {
        var dir = Path.GetDirectoryName(file);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = file + ".tmp-" + Environment.ProcessId;
        try
        {
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, file, overwrite: true);
        }
        catch
        {
            try { File.Delete(tmp); } catch { /* nothing to clean up */ }
            throw;
        }
    }
```

`src/ModManager.Core/Plugins/PluginsTxtFile.cs`:

```csharp
namespace ModManager.Core.Plugins;

public sealed class PluginsTxtException(string message) : InvalidOperationException(message);

/// <summary>Reads and writes Plugins.txt. Every edit re-reads the file first (the game rewrites it on every
/// launch, so a copy read earlier may be stale), snapshots the old bytes, then writes atomically. 626
/// never creates the file: the game does, on first launch.</summary>
public static class PluginsTxtFile
{
    public const string NoFileMessage = "Launch the game once first, so it creates its plugin list.";
    internal const int KeepSnapshots = 10;

    [ThreadStatic] internal static Action<string>? BeforeWriteForTests;

    public static byte[] ReadBytes(string path)
    {
        if (!File.Exists(path)) throw new PluginsTxtException(NoFileMessage);
        return File.ReadAllBytes(path);
    }

    public static PluginsTxt Read(string path) => PluginsTxt.Parse(ReadBytes(path));

    public static void Edit(string path, string snapshotDir, Action<PluginsTxt> change)
    {
        var before = ReadBytes(path);
        var t = PluginsTxt.Parse(before);
        change(t);
        var after = t.Serialize();
        if (after.AsSpan().SequenceEqual(before)) return;
        Write(path, snapshotDir, before, after);
    }

    public static void WriteBytes(string path, string snapshotDir, byte[] bytes)
    {
        var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (before is not null && before.AsSpan().SequenceEqual(bytes)) return;
        Write(path, snapshotDir, before, bytes);
    }

    private static void Write(string path, string snapshotDir, byte[]? before, byte[] after)
    {
        if (before is not null) Snapshot(snapshotDir, before);
        BeforeWriteForTests?.Invoke(path);
        AtomicJson.WriteBytesAtomic(path, after);
    }

    private static void Snapshot(string dir, byte[] bytes)
    {
        Directory.CreateDirectory(dir);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'");
        var file = Path.Combine(dir, stamp + ".txt");
        for (var n = 1; File.Exists(file); n++) file = Path.Combine(dir, $"{stamp}-{n}.txt");
        AtomicJson.WriteBytesAtomic(file, bytes);
        // Prune 626's own snapshots only: this folder holds nothing else, and the live file is elsewhere.
        foreach (var old in Directory.GetFiles(dir, "*.txt").OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeepSnapshots))
            try { File.Delete(old); } catch { /* a kept extra snapshot is harmless */ }
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtFileTests|FullyQualifiedName~AtomicJsonTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/AtomicJson.cs src/ModManager.Core/Plugins/PluginsTxtFile.cs tests/ModManager.Tests/Plugins/PluginsTxtFileTests.cs
git commit -m "feat(load-order): re-read, snapshot and atomic write for Plugins.txt"
```

---

### Task 6: Turn on and turn off write Plugins.txt

**Files:**
- Create: `src/ModManager.Core/Plugins/PluginsTxtSync.cs`
- Modify: `src/ModManager.Core/Scanner.cs`: `DisabledMeta` (~line 585), `DisableEntry` (~line 840 to 1045), `EnableMod` (~line 1213 to 1400)
- Modify: `.claude/rules/camelcase-json-on-disk.md`
- Test: `tests/ModManager.Tests/Plugins/PluginsTxtToggleTests.cs`

**Interfaces:**
- Consumes: `PluginsTxtFile`, `PluginsTxt`, `BethesdaPluginsPath`, `PluginsTxtEnvironment`, `GameContext`, `ModLocationCtx`.
- Produces:
  - `sealed record PluginAnchor(string Plugin, string? Anchor)`
  - `sealed class PluginsTxtSync`:
    - `static PluginsTxtSync? For(GameContext c)`
    - `static bool InScope(GameContext c)`
    - `string Path { get; }`, `string SnapshotDir { get; }`, `string DataAbs { get; }`, `BethesdaGame Game { get; }`
    - `bool Governs(ModLocationCtx loc)`
    - `static IReadOnlyList<string> PluginsOf(IEnumerable<string> files)`
    - `void GuardWritable(GameEntry game, IEnumerable<string> plugins)`
    - `(List<PluginAnchor> Anchors, byte[] Before) Deactivate(IReadOnlyList<string> plugins)`
    - `void Activate(IReadOnlyList<string> plugins, IReadOnlyList<PluginAnchor>? anchors)`
    - `void RestoreBytes(byte[] before)`
    - `static string RunningMessage(string? gameName)`
  - `Scanner.DisabledMeta.Anchors : List<PluginAnchor>?`, on disk as camelCase `anchors: [{ plugin, anchor }]`, omitted when null.

- [ ] **Step 1: Write the failing integration tests**

```csharp
using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

/// <summary>Real files in temp folders: a Skyrim SE install (known by SkyrimSE.exe), its Plugins.txt under a
/// fake LocalAppData, and the real Scanner toggle path every caller goes through.</summary>
public class PluginsTxtToggleTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptt-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Data => Path.Combine(GameRoot, "Data");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition MS", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt = PluginsTxtTests.RealHeader, params string[] mods)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(GameRoot, "MicrosoftGame.config"), "<Game/>");
        File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
        foreach (var m in mods) PluginFixture.Write(Path.Combine(Data, m));
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-test", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    private string Txt() => File.ReadAllText(PluginsPath, Encoding.Latin1);

    [Fact]
    public async Task Turning_a_plugin_on_writes_its_star_line_and_off_removes_it()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        Assert.DoesNotContain("MyMod.esp", Txt());
        await Scanner.EnableModAsync("MyMod", c);
        Assert.EndsWith("*MyMod.esp\n", Txt());
    }

    [Fact]
    public async Task Off_then_on_returns_the_plugin_to_the_same_place()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n*C.esp\n", "A.esp", "MyMod.esp", "C.esp");
        var before = Txt();
        await Scanner.DisableModAsync("MyMod", c);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*C.esp\n", Txt());
        await Scanner.EnableModAsync("MyMod", c);
        Assert.Equal(before, Txt());
    }

    [Fact]
    public async Task The_hold_record_names_the_anchors_in_camelCase()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", "A.esp", "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        var meta = File.ReadAllText(Path.Combine(c.DisabledRoot, "MyMod", "meta.json"));
        Assert.Contains("\"anchors\"", meta);
        Assert.Contains("\"plugin\": \"MyMod.esp\"", meta);
        Assert.Contains("\"anchor\": \"A.esp\"", meta);
        Assert.DoesNotContain("\"Anchors\"", meta);
    }

    [Fact]
    public async Task A_hold_record_without_anchors_turns_on_at_the_end()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", "A.esp", "MyMod.esp");
        await Scanner.DisableModAsync("MyMod", c);
        var metaPath = Path.Combine(c.DisabledRoot, "MyMod", "meta.json");
        var stripped = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(metaPath), "\"anchors\"\\s*:\\s*\\[[^\\]]*\\],?", "");
        File.WriteAllText(metaPath, stripped);  // an older build's record
        await Scanner.EnableModAsync("MyMod", c);
        Assert.Equal(PluginsTxtTests.RealHeader + "*A.esp\n*MyMod.esp\n", Txt());
    }

    [Fact]
    public async Task A_failed_write_during_turn_on_moves_nothing_and_leaves_Plugins_txt_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp", "MyMod.esm");
        await Scanner.DisableModAsync("MyMod", c);
        var txt = File.ReadAllBytes(PluginsPath);
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try { await Assert.ThrowsAnyAsync<Exception>(() => Scanner.EnableModAsync("MyMod", c)); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.False(File.Exists(Path.Combine(Data, "MyMod.esp")));
        Assert.False(File.Exists(Path.Combine(Data, "MyMod.esm")));
        Assert.True(File.Exists(Path.Combine(c.DisabledRoot, "MyMod", "MyMod.esp")));
    }

    [Fact]
    public async Task A_failed_write_during_turn_off_puts_every_file_back_and_leaves_Plugins_txt_as_it_was()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esm\n*MyMod.esp\n", "MyMod.esp", "MyMod.esm");
        var txt = File.ReadAllBytes(PluginsPath);
        var esp = File.ReadAllBytes(Path.Combine(Data, "MyMod.esp"));
        PluginsTxtFile.BeforeWriteForTests = _ => throw new IOException("disk full");
        try { await Assert.ThrowsAnyAsync<Exception>(() => Scanner.DisableModAsync("MyMod", c)); }
        finally { PluginsTxtFile.BeforeWriteForTests = null; }
        Assert.Equal(txt, File.ReadAllBytes(PluginsPath));
        Assert.Equal(esp, File.ReadAllBytes(Path.Combine(Data, "MyMod.esp")));
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esm")));
    }

    [Fact]
    public async Task A_running_game_is_refused_before_anything_moves()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esp\n", "MyMod.esp");
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.DisableModAsync("MyMod", c));
        Assert.Equal("Close Skyrim Test first. It rewrites its plugin list when it exits, and that would undo this change.", e.Message);
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esp")));
        Assert.Contains("*MyMod.esp", Txt());
    }

    [Fact]
    public async Task No_Plugins_txt_yet_refuses_with_the_launch_first_sentence_and_moves_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader, "MyMod.esp");
        File.Delete(PluginsPath);
        var e = await Assert.ThrowsAsync<PluginsTxtException>(() => Scanner.DisableModAsync("MyMod", c));
        Assert.Equal(PluginsTxtFile.NoFileMessage, e.Message);
        Assert.True(File.Exists(Path.Combine(Data, "MyMod.esp")));
    }

    [Fact]
    public async Task A_bethesda_game_outside_scope_toggles_exactly_as_before_and_never_reads_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim(PluginsTxtTests.RealHeader + "*MyMod.esp\n", "MyMod.esp");
        File.Delete(Path.Combine(GameRoot, "SkyrimSE.exe"));
        c = Scanner.GameContext(c.Game);
        await Scanner.DisableModAsync("MyMod", c);
        Assert.Contains("*MyMod.esp", Txt());
    }
}
```

The non-ASCII refusal and the Vortex/MO2 case need no test of their own here: `PluginsTxt.IsSafeName` is covered in Task 1, `GuardWritable` throws `PluginsTxt.UnsafeNameMessage`, and owned rows never reach `DisableEntry`/`EnableMod` past their existing `ReadOnly` / `OwnershipState.Owned` returns. Add one more test only if you change either of those early returns.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtToggleTests"`
Expected: build FAILS on `PluginsTxtSync` / the anchors assertions, or the tests FAIL on `Assert.EndsWith("*MyMod.esp\n", ...)`. The out-of-scope test may already pass. That is correct, since it pins existing behavior.

- [ ] **Step 3: Write `PluginsTxtSync`**

```csharp
namespace ModManager.Core.Plugins;

public sealed record PluginAnchor(string Plugin, string? Anchor);

/// <summary>The one place the Scanner's toggle and load-order paths reach Plugins.txt. Null from
/// <see cref="For"/> means this game isn't one 626 edits Plugins.txt for, and the caller behaves exactly as
/// it did before this feature.</summary>
public sealed class PluginsTxtSync
{
    public string Path { get; }
    public string SnapshotDir { get; }
    public string DataAbs { get; }
    public BethesdaGame Game { get; }

    private PluginsTxtSync(string path, string snapshotDir, string dataAbs, BethesdaGame game)
        => (Path, SnapshotDir, DataAbs, Game) = (path, snapshotDir, dataAbs, game);

    public static bool InScope(GameContext c)
        => string.Equals(c.Game.Engine, "bethesda", StringComparison.OrdinalIgnoreCase)
           && BethesdaPluginsPath.GameOf(c.Game, c.GameRoot) is not null;

    public static PluginsTxtSync? For(GameContext c)
    {
        if (!string.Equals(c.Game.Engine, "bethesda", StringComparison.OrdinalIgnoreCase)) return null;
        if (BethesdaPluginsPath.GameOf(c.Game, c.GameRoot) is not { } game) return null;
        var store = BethesdaPluginsPath.StoreOf(c.Game.StoreSource, c.GameRoot);
        return new PluginsTxtSync(
            BethesdaPluginsPath.PluginsTxtPath(PluginsTxtEnvironment.LocalAppData, game, store),
            System.IO.Path.Combine(c.DataDir, "plugins-txt"),
            System.IO.Path.GetFullPath(System.IO.Path.Combine(c.GameRoot, "Data")),
            game);
    }

    public bool Governs(ModLocationCtx loc)
        => string.Equals(System.IO.Path.GetFullPath(loc.Abs).TrimEnd('\\', '/'), DataAbs.TrimEnd('\\', '/'),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>The top-level plugin files among a row's entries, in the row's order.</summary>
    public static IReadOnlyList<string> PluginsOf(IEnumerable<string> files)
        => files.Where(f => f.IndexOfAny(new[] { '/', '\\' }) < 0 && LoadOrderSupport.IsPluginFile(f)).ToList();

    public static string RunningMessage(string? gameName)
        => $"Close {(string.IsNullOrWhiteSpace(gameName) ? "the game" : gameName)} first. It rewrites its plugin list when it exits, and that would undo this change.";

    public void GuardWritable(GameEntry game, IEnumerable<string> plugins)
    {
        foreach (var p in plugins)
            if (!PluginsTxt.IsSafeName(p)) throw new PluginsTxtException(PluginsTxt.UnsafeNameMessage(p));
        if (!File.Exists(Path)) throw new PluginsTxtException(PluginsTxtFile.NoFileMessage);
        if (PluginsTxtEnvironment.RunningProbe.AnyRunning(game)) throw new PluginsTxtException(RunningMessage(game.GameName));
    }

    /// <summary>Removes each plugin's line in ONE write, after recording what sat above it.</summary>
    public (List<PluginAnchor> Anchors, byte[] Before) Deactivate(IReadOnlyList<string> plugins)
    {
        var before = PluginsTxtFile.ReadBytes(Path);
        var anchors = new List<PluginAnchor>();
        PluginsTxtFile.Edit(Path, SnapshotDir, t =>
        {
            foreach (var p in plugins.Where(t.IsListed)) anchors.Add(new PluginAnchor(p, t.AnchorFor(p)));
            foreach (var p in plugins) t.Deactivate(p);
        });
        return (anchors, before);
    }

    /// <summary>Activates each plugin in ONE write: the ones with an anchor first, in the order they were
    /// recorded (so a row's second plugin can anchor on its first), then any without, at the end.</summary>
    public void Activate(IReadOnlyList<string> plugins, IReadOnlyList<PluginAnchor>? anchors)
    {
        var wanted = new HashSet<string>(plugins, StringComparer.OrdinalIgnoreCase);
        var recorded = (anchors ?? Array.Empty<PluginAnchor>()).Where(a => wanted.Contains(a.Plugin)).ToList();
        var rest = plugins.Where(p => !recorded.Any(a => string.Equals(a.Plugin, p, StringComparison.OrdinalIgnoreCase)));
        PluginsTxtFile.Edit(Path, SnapshotDir, t =>
        {
            foreach (var a in recorded) t.Activate(a.Plugin, a.Anchor);
            foreach (var p in rest) t.Activate(p, null);
        });
    }

    public void RestoreBytes(byte[] before) => PluginsTxtFile.WriteBytes(Path, SnapshotDir, before);
}
```

Note: the `anchors` list is built inside the `Edit` callback. If the write then throws, the caller never sees the tuple, which is fine because the caller treats the throw as "nothing changed".

- [ ] **Step 4: Wire `DisableEntry`**

In `Scanner.DisabledMeta` add:

```csharp
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<Plugins.PluginAnchor>? Anchors { get; set; }
```

In `DisableEntry`, directly before `var destExisted = Directory.Exists(dest);`, add:

```csharp
        // Plugins.txt (Skyrim SE / Fallout 4 / Starfield): guard, record each plugin's anchor and remove its
        // line BEFORE any file moves. A refusal here leaves the game exactly as it was.
        var pluginSync = Plugins.PluginsTxtSync.For(c) is { } ps && ps.Governs(loc) ? ps : null;
        var pluginFiles = pluginSync is null ? Array.Empty<string>() : Plugins.PluginsTxtSync.PluginsOf(files);
        if (pluginFiles.Count == 0) pluginSync = null;
        List<Plugins.PluginAnchor>? anchors = null;
        byte[]? pluginsBefore = null;
        if (pluginSync is not null)
        {
            pluginSync.GuardWritable(c.Game, pluginFiles);
            (anchors, pluginsBefore) = pluginSync.Deactivate(pluginFiles);
        }
```

In the Phase 1 `catch (Exception e)` block, after the rollback loop computes `stranded` and `strandedExtras`, add:

```csharp
            // Every file went back: put Plugins.txt back too. Anything still held stays off, so its lines stay out.
            if (pluginSync is not null && stranded.Count == 0 && stuckExtra is null)
                try { pluginSync.RestoreBytes(pluginsBefore!); } catch { /* the message below still stands */ }
```

and add `Anchors = anchors,` to the `DisabledMeta` written for stranded files. In `WriteMeta()` (Phase 2) add `Anchors = anchors` to the initializer.

The turn-off order is: guard, then Plugins.txt, then move. If the Plugins.txt write throws, nothing has moved yet, so the exception simply propagates. This is what `A_failed_write_during_turn_off...` pins.

- [ ] **Step 5: Wire `EnableMod`**

After `var loc = LocByName(meta.Location, c);` and its ownership check, add:

```csharp
        var heldNames = Directory.GetFileSystemEntries(src).Select(Path.GetFileName).OfType<string>()
            .Where(n => n != "meta.json").ToList();
        var pluginSync = Plugins.PluginsTxtSync.For(c) is { } ps && ps.Governs(loc) ? ps : null;
        var pluginFiles = pluginSync is null ? Array.Empty<string>() : Plugins.PluginsTxtSync.PluginsOf(heldNames);
        if (pluginFiles.Count == 0) pluginSync = null;
        pluginSync?.GuardWritable(c.Game, pluginFiles);
```

At the END of the main `try` block (after the `foreach (var x in heldExtras)` move loop, still inside `try`), add:

```csharp
            // Last step inside the try: a Plugins.txt failure rolls every copied file back like any other.
            pluginSync?.Activate(pluginFiles, meta.Anchors);
```

The held copies are only removed after the `try`, so a failed activate leaves the mod off and intact in holding. This is what `A_failed_write_during_turn_on...` pins.

- [ ] **Step 6: Run the new tests, then the whole suite**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtToggleTests"`
Expected: PASS.

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > .superpowers/task6-suite.txt 2>&1; tail -5 .superpowers/task6-suite.txt`
Expected: `Passed!` with 0 failed. If an existing Bethesda test now fails with `Launch the game once first...`, its fixture is identified as Skyrim SE / Fallout 4 / Starfield (manifest id or exe) and has no Plugins.txt. Fix the FIXTURE: give it a `PluginsTxtEnvironment.Use(<temp>)` and a header-only Plugins.txt. Ledger it as `Ruling: fixture <name> gained a Plugins.txt`. Never weaken the refusal.

- [ ] **Step 7: Record the shape, commit**

Append to `.claude/rules/camelcase-json-on-disk.md`, under the surfaces list:

```markdown
- Holding record `meta.json` `anchors` (`src/ModManager.Core/Scanner.cs` — `DisabledMeta.Anchors`,
  `[{ plugin, anchor }]`: on Skyrim SE / Fallout 4 / Starfield, the Plugins.txt line each plugin sat below when it
  was turned off, so turning it on puts it back there; omitted when null, and an older record turns on at the end;
  covered by `PluginsTxtToggleTests.The_hold_record_names_the_anchors_in_camelCase`)
```

```bash
git add src/ModManager.Core/Plugins/PluginsTxtSync.cs src/ModManager.Core/Scanner.cs tests/ModManager.Tests/Plugins/PluginsTxtToggleTests.cs .claude/rules/camelcase-json-on-disk.md
git commit -m "feat(load-order): turning a plugin on or off writes Plugins.txt, and off-then-on keeps its place"
```

---

### Task 7: Reorder writes Plugins.txt

**Files:**
- Modify: `src/ModManager.Core/LoadOrderSupport.cs`
- Modify: `src/ModManager.Core/Scanner.cs` (`GetLoadOrder`, `ApplyLoadOrder`, new `GetPluginLoadOrderAsync`)
- Test: `tests/ModManager.Tests/Plugins/PluginsTxtReorderTests.cs`

**Interfaces:**
- Consumes: `PluginsTxtSync`, `PluginOrderRules`, `PluginHeader`, `BethesdaPluginsPath.LightFlag`.
- Produces:
  - `LoadOrderMechanism.PluginsTxt`
  - `LoadOrderApplyResult` gains a trailing optional `string? Refusal = null`. `Describe()` returns it first when set.
  - `sealed record PluginOrderRow(string Key, PluginGroup Group, IReadOnlyList<PluginFacts> Plugins)`
  - `Scanner.GetPluginLoadOrderAsync(GameContext c) : Task<IReadOnlyList<PluginOrderRow>>`: enabled, non-base, non-read-only rows in the governed `Data` location that hold a plugin, ordered by their earliest active line, then masters before plugins.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text;
using ModManager.Core;
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtReorderTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptr-");
    private string GameRoot => Path.Combine(_root, "game");
    private string Data => Path.Combine(GameRoot, "Data");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt)
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        File.WriteAllText(Path.Combine(Data, "Skyrim.esm"), "base");
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-reorder", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    private string Txt() => File.ReadAllText(PluginsPath, Encoding.Latin1);

    [Fact]
    public void An_in_scope_game_reorders_through_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        Assert.Equal(LoadOrderMechanism.PluginsTxt, LoadOrderSupport.For(c).Mechanism);
    }

    [Fact]
    public async Task Apply_writes_the_new_order_and_renames_nothing()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A" });
        Assert.Null(result.Refusal);
        Assert.Equal("# h\n*B.esp\n*A.esp\n", Txt());
        Assert.True(File.Exists(Path.Combine(Data, "A.esp")));
        Assert.False(File.Exists(c.LoadOrderPath));
    }

    [Fact]
    public async Task GetLoadOrder_reads_the_order_from_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*B.esp\n*A.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        Assert.Equal(new[] { "B", "A" }, await Scanner.GetLoadOrderAsync(c));
    }

    [Fact]
    public async Task A_regular_plugin_dragged_above_a_master_is_refused_and_nothing_is_written()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Lib.esm\n*A.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Lib.esm"), PluginFixture.Master);
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        var before = File.ReadAllBytes(PluginsPath);
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "A", "Lib" });
        Assert.Equal(PluginOrderRules.GroupRefusal("A", "Lib"), result.Refusal);
        Assert.Equal(before, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public async Task A_plugin_moved_above_its_own_master_is_refused_with_the_plugin_names()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Base.esp\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Base.esp"));
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Base.esp");
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "Patch", "Base" });
        Assert.Equal(PluginOrderRules.MasterRefusal("Patch.esp", "Base.esp"), result.Refusal);
    }

    [Fact]
    public async Task Reorder_activates_an_enabled_row_whose_line_is_inactive()
    {
        // An older 626 build placed this plugin and the game appended it inactive.
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*A.esp\nOld.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "Old.esp"));
        var order = await Scanner.GetLoadOrderAsync(c);
        Assert.Contains("Old", order);
        await Scanner.ApplyLoadOrderAsync(c, order);
        Assert.Contains("*Old.esp", Txt());
    }

    [Fact]
    public async Task A_running_game_refuses_apply_with_its_sentence()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData, new PluginsTxtTestEnvironment.FixedProbe(true));
        var c = Skyrim("# h\n*A.esp\n*B.esp\n");
        PluginFixture.Write(Path.Combine(Data, "A.esp"));
        PluginFixture.Write(Path.Combine(Data, "B.esp"));
        var result = await Scanner.ApplyLoadOrderAsync(c, new[] { "B", "A" });
        Assert.Equal(PluginsTxtSync.RunningMessage("Skyrim Test"), result.Refusal);
    }
}
```

`GroupRefusal` in the group test is called with ROW keys (`"A"`, `"Lib"`), because the group check runs on rows (Step 3). The master check runs on plugin files, so it names files.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtReorderTests|FullyQualifiedName~LoadOrderNoRenameTests"`
Expected: build FAILS on `LoadOrderMechanism.PluginsTxt` and `Refusal`. `LoadOrderNoRenameTests` must keep passing once the build is fixed: its "Sky" game has no exe and no manifest id, so it stays out of scope.

- [ ] **Step 3: Implement**

`LoadOrderSupport.cs`:
- Add `/// <summary>The game's own Plugins.txt (Skyrim SE, Fallout 4, Starfield).</summary> PluginsTxt,` to the enum.
- Replace `BethesdaReason` with:

```csharp
    public const string BethesdaReason =
        "626 arranges plugins through Plugins.txt on Skyrim Special Edition, Fallout 4 and Starfield. On this game it won't rename them, because the game would stop finding them.";
```

- In `For`, replace the plugin-game line with:

```csharp
        if (IsPluginGame(c.Game.Engine, c.DeclaredExts))
            return Plugins.PluginsTxtSync.InScope(c)
                ? new(LoadOrderMechanism.PluginsTxt, null)
                : new(LoadOrderMechanism.NotSupported, BethesdaReason);
```

- `LoadOrderApplyResult`: add the trailing parameter `string? Refusal = null` and make `Describe()` begin with `if (Refusal is not null) return Refusal;`.

`Scanner.cs`, beside `GetLoadOrder`:

```csharp
    public sealed record PluginOrderRow(string Key, Plugins.PluginGroup Group, IReadOnlyList<Plugins.PluginFacts> Plugins);

    public static Task<IReadOnlyList<PluginOrderRow>> GetPluginLoadOrderAsync(GameContext c) => Task.FromResult(GetPluginLoadOrder(c));

    private static IReadOnlyList<PluginOrderRow> GetPluginLoadOrder(GameContext c)
    {
        var sync = Plugins.PluginsTxtSync.For(c) ?? throw new InvalidOperationException(LoadOrderSupport.BethesdaReason);
        var txt = Plugins.PluginsTxtFile.Read(sync.Path);
        var light = Plugins.BethesdaPluginsPath.LightFlag(sync.Game);
        var pos = txt.ActiveInOrder.Select((n, i) => (n, i))
            .GroupBy(x => x.n, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().i, StringComparer.OrdinalIgnoreCase);
        return BuildModList(c)
            .Where(m => m.Enabled && !m.IsBase && !m.ReadOnly && sync.Governs(LocByName(m.Location, c)))
            .Select(m => (m.Name, Files: Plugins.PluginsTxtSync.PluginsOf(m.Files)))
            .Where(r => r.Files.Count > 0)
            .Select(r =>
            {
                var facts = r.Files.Select(f => new Plugins.PluginFacts(f, Plugins.PluginHeader.Read(Path.Combine(sync.DataAbs, f), light))).ToList();
                var group = facts.Any(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Masters)
                    ? Plugins.PluginGroup.Masters : Plugins.PluginGroup.Plugins;
                var first = r.Files.Select(f => pos.TryGetValue(f, out var i) ? i : int.MaxValue).Min();
                return (Row: new PluginOrderRow(r.Name, group, facts), First: first);
            })
            .OrderBy(x => x.Row.Group).ThenBy(x => x.First).ThenBy(x => x.Row.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Row).ToList();
    }
```

At the top of `GetLoadOrder`:

```csharp
        if (LoadOrderSupport.For(c).Mechanism == LoadOrderMechanism.PluginsTxt)
            return GetPluginLoadOrder(c).Select(r => r.Key).ToList();
```

At the top of `ApplyLoadOrder`, after `support` is computed:

```csharp
        if (support.Mechanism == LoadOrderMechanism.PluginsTxt) return ApplyPluginsTxtOrder(c, support, orderedKeys);
```

and add:

```csharp
    private static LoadOrderApplyResult ApplyPluginsTxtOrder(GameContext c, LoadOrderSupport support, IReadOnlyList<string> orderedKeys)
    {
        LoadOrderApplyResult Refused(string why) => new(support, 0, Array.Empty<(string, string)>(), Saved: false, Refusal: why);
        var sync = Plugins.PluginsTxtSync.For(c)!;
        var rows = GetPluginLoadOrder(c).ToDictionary(r => r.Key);
        var ordered = orderedKeys.Where(rows.ContainsKey).Select(k => rows[k]).ToList();

        // Rows first: a regular-plugin row above a master row is the move the two groups refuse.
        var lastMaster = ordered.FindLastIndex(r => r.Group == Plugins.PluginGroup.Masters);
        var firstPlugin = ordered.FindIndex(r => r.Group == Plugins.PluginGroup.Plugins);
        if (firstPlugin >= 0 && firstPlugin < lastMaster)
            return Refused(Plugins.PluginOrderRules.GroupRefusal(ordered[firstPlugin].Key, ordered[lastMaster].Key));

        // Then files: a row holding a master and a plugin puts each in its own group, row order kept.
        var flat = ordered.SelectMany(r => r.Plugins).Where(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Masters)
            .Concat(ordered.SelectMany(r => r.Plugins).Where(f => Plugins.PluginOrderRules.GroupOf(f.Name, f.Header) == Plugins.PluginGroup.Plugins))
            .ToList();
        if (Plugins.PluginOrderRules.Validate(flat) is { } why) return Refused(why);

        try { sync.GuardWritable(c.Game, flat.Select(f => f.Name)); }
        catch (Plugins.PluginsTxtException e) { return Refused(e.Message); }
        Plugins.PluginsTxtFile.Edit(sync.Path, sync.SnapshotDir, t => t.Reorder(flat.Select(f => f.Name).ToList()));
        return new LoadOrderApplyResult(support, ordered.Count, Array.Empty<(string, string)>(), Saved: true);
    }
```

- [ ] **Step 4: Run the tests, then the load-order suites**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtReorderTests|FullyQualifiedName~LoadOrder"`
Expected: PASS. A test elsewhere that asserts the old `BethesdaReason` text by literal string (not the constant) must be updated to the constant. Ledger it.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/LoadOrderSupport.cs src/ModManager.Core/Scanner.cs tests/ModManager.Tests/Plugins/PluginsTxtReorderTests.cs
git commit -m "feat(load-order): Reorder on Skyrim SE, Fallout 4 and Starfield writes Plugins.txt, masters first"
```

---

### Task 8: Missing-master detection and the chip

**Files:**
- Modify: `src/ModManager.Core/Scanner.cs` (new `FindMissingMastersAsync`)
- Modify: `src/ModManager.Core/GameStateStrip.cs`
- Test: `tests/ModManager.Tests/Plugins/MissingMastersTests.cs`
- Test: `tests/ModManager.Tests/GameStateStripTests.cs` (append)

**Interfaces:**
- Consumes: `PluginOrderRules.FindMissing`, `BaseGameFiles.IsBethesdaBaseMaster`, `BaseGameFiles.ReadCreationClub`.
- Produces:
  - `Scanner.FindMissingMastersAsync(GameContext c) : Task<IReadOnlyList<MissingMaster>>`: empty when out of scope or there's no Plugins.txt yet. Never throws for a missing file.
  - `GameStateConditions.MissingMasters : IReadOnlyList<MissingMaster>?`
  - Chip id `missing-master`, severity `Warning`, tone `Caution`, label `MISSING MASTER`, not dismissible, action `Turn on {Master}` only when `OffRow` is set.

- [ ] **Step 1: Write the failing tests**

`tests/ModManager.Tests/Plugins/MissingMastersTests.cs`. Use the same `Skyrim(...)` fixture shape as `PluginsTxtReorderTests` (copy it into this class: same fields, same method):

```csharp
    [Fact]
    public async Task An_active_plugin_whose_master_is_absent_is_reported()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm", "SkyUI_SE.esp");
        var m = Assert.Single(await Scanner.FindMissingMastersAsync(c));
        Assert.Equal(("Patch.esp", "SkyUI_SE.esp", (string?)null), (m.Plugin, m.Master, m.OffRow));
    }

    [Fact]
    public async Task A_master_turned_off_in_626_names_its_row()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*SkyUI_SE.esp\n*Patch.esp\n");
        PluginFixture.Write(Path.Combine(Data, "SkyUI_SE.esp"));
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "SkyUI_SE.esp");
        await Scanner.DisableModAsync("SkyUI_SE", c);
        Assert.Equal("SkyUI_SE", Assert.Single(await Scanner.FindMissingMastersAsync(c)).OffRow);
    }

    [Fact]
    public async Task Base_masters_and_creation_club_content_count_as_present()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n*Patch.esp\n");
        File.WriteAllText(Path.Combine(GameRoot, "Skyrim.ccc"), "ccBGSSSE001-Fish.esm\r\n");
        File.WriteAllText(Path.Combine(Data, "ccBGSSSE001-Fish.esm"), "cc");
        PluginFixture.Write(Path.Combine(Data, "Patch.esp"), 0, "Skyrim.esm", "Update.esm", "ccBGSSSE001-Fish.esm");
        Assert.Empty(await Scanner.FindMissingMastersAsync(c));
    }

    [Fact]
    public async Task No_Plugins_txt_yet_reports_nothing_and_does_not_throw()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        File.Delete(PluginsPath);
        Assert.Empty(await Scanner.FindMissingMastersAsync(c));
    }
```

Append to `tests/ModManager.Tests/GameStateStripTests.cs`:

```csharp
    [Fact]
    public void A_missing_master_shows_an_amber_chip_that_says_what_the_game_will_do()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = new[] { new ModManager.Core.Plugins.MissingMaster("Patch.esp", "SkyUI_SE.esp", "SkyUI_SE") },
        }), ch => ch.Id == "missing-master");
        Assert.Equal("MISSING MASTER", chip.Label);
        Assert.Equal("Patch.esp needs SkyUI_SE.esp, which isn't turned on. The game will switch Patch.esp off when it starts.", chip.Detail);
        Assert.Equal("Turn on SkyUI_SE.esp", chip.ActionLabel);
        Assert.Equal(GameStateTone.Caution, chip.Tone);
        Assert.False(chip.Dismissible);
    }

    [Fact]
    public void A_missing_master_626_does_not_hold_has_no_action_and_counts_the_rest()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = new[]
            {
                new ModManager.Core.Plugins.MissingMaster("Patch.esp", "SkyUI_SE.esp", null),
                new ModManager.Core.Plugins.MissingMaster("Other.esp", "Lib.esm", null),
            },
        }), ch => ch.Id == "missing-master");
        Assert.Null(chip.ActionLabel);
        Assert.EndsWith(" 1 more plugin has the same problem.", chip.Detail);
    }
```

If `GameStateStripTests` uses a different `Assert.Single` filter style, follow its style.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~MissingMastersTests|FullyQualifiedName~GameStateStripTests"`
Expected: build FAILS on `FindMissingMastersAsync` / `MissingMasters`.

- [ ] **Step 3: Implement**

In `Scanner.cs`:

```csharp
    public static Task<IReadOnlyList<Plugins.MissingMaster>> FindMissingMastersAsync(GameContext c) => Task.FromResult(FindMissingMasters(c));

    private static IReadOnlyList<Plugins.MissingMaster> FindMissingMasters(GameContext c)
    {
        var sync = Plugins.PluginsTxtSync.For(c);
        if (sync is null || !File.Exists(sync.Path)) return Array.Empty<Plugins.MissingMaster>();
        var txt = Plugins.PluginsTxtFile.Read(sync.Path);
        var light = Plugins.BethesdaPluginsPath.LightFlag(sync.Game);
        var inData = Directory.Exists(sync.DataAbs)
            ? new HashSet<string>(Directory.GetFiles(sync.DataAbs).Select(Path.GetFileName).OfType<string>(), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cc = BaseGameFiles.ReadCreationClub(c.GameRoot);
        var active = txt.ActiveInOrder.Where(inData.Contains)
            .Select(p => new Plugins.PluginFacts(p, Plugins.PluginHeader.Read(Path.Combine(sync.DataAbs, p), light))).ToList();
        var offRows = BuildModList(c).Where(m => !m.Enabled)
            .SelectMany(m => m.Files.Select(f => (File: f, Row: m.Name)))
            .GroupBy(x => x.File, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Row, StringComparer.OrdinalIgnoreCase);
        return Plugins.PluginOrderRules.FindMissing(active,
            isImplicit: m => BaseGameFiles.IsBethesdaBaseMaster(m) || (cc.Contains(m) && inData.Contains(m)),
            offRowFor: m => offRows.GetValueOrDefault(m));
    }
```

In `GameStateStrip.cs`:
- `GameStateConditions`: add `public IReadOnlyList<Plugins.MissingMaster>? MissingMasters { get; init; }` with a one-line doc comment.
- `GameStateChip.Tone`: add `"missing-master" => GameStateTone.Caution,` with the comment `// The game will quietly switch the plugin off: amber, like the other "this won't load" chips.`
- In `For`, directly after the `missing-game-file` block (1c), add:

```csharp
        // 1d. An active plugin names a master that isn't on. The game doesn't crash: it switches the plugin
        // off at startup without a word (measured on Skyrim SE, 2026-12-08), so this is the only place it shows.
        if (c.MissingMasters is { Count: > 0 } missingMasters)
        {
            var first = missingMasters[0];
            var more = missingMasters.Count - 1;
            var detail = $"{first.Plugin} needs {first.Master}, which isn't turned on. The game will switch {first.Plugin} off when it starts."
                + (more == 0 ? "" : more == 1 ? " 1 more plugin has the same problem." : $" {more} more plugins have the same problem.");
            chips.Add(new GameStateChip("missing-master", GameStateSeverity.Warning, "MISSING MASTER", detail,
                first.OffRow is null ? null : $"Turn on {first.Master}", Dismissible: false));
        }
```

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~MissingMastersTests|FullyQualifiedName~GameStateStrip"`
Expected: PASS. A strip test that pins the full chip order or count may need the new chip excluded. It only appears when `MissingMasters` is set, so none should change.

- [ ] **Step 5: Commit**

```bash
git add src/ModManager.Core/Scanner.cs src/ModManager.Core/GameStateStrip.cs tests/ModManager.Tests/Plugins/MissingMastersTests.cs tests/ModManager.Tests/GameStateStripTests.cs
git commit -m "feat(load-order): missing-master chip says the game will switch the plugin off"
```

---

### Task 9: Restore points capture and restore Plugins.txt

**Files:**
- Modify: `src/ModManager.Core/RestorePoints/RestorePointManifest.cs` (`GameArchive` gains `PluginsTxt`; new record `PluginsTxtRecord`)
- Modify: `src/ModManager.Core/RestorePoints/RestorePointEngine.cs` (`CaptureGame`, `ReplayGame`, new `RestorePluginsTxt`)
- Modify: `src/ModManager.Core/RestorePoints/RestorePointOverlay.cs` (`ApplyOverlay` calls `RestorePluginsTxt`)
- Modify: `.claude/rules/camelcase-json-on-disk.md`
- Test: `tests/ModManager.Tests/RestorePoints/PluginsTxtRestorePointTests.cs`

**Interfaces:**
- Consumes: `PluginsTxtSync`, `PluginsTxtFile.WriteBytes`.
- Produces:
  - `sealed record PluginsTxtRecord(string Path, string Sha256)`
  - `GameArchive` trailing optional parameter `PluginsTxtRecord? PluginsTxt = null`, with `[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]`
  - Captured bytes at `<gameArchiveDir>/plugins-txt/Plugins.txt`
  - `RestorePointEngine.RestorePluginsTxt(GameArchive ga, string gameArchiveDir, GameContext liveCtx) : string?`: null on success or nothing to do, else a one-line reason

- [ ] **Step 1: Write the failing tests**

```csharp
using System.Text;
using System.Text.Json;
using ModManager.Core;
using ModManager.Core.Plugins;
using ModManager.Core.RestorePoints;
using ModManager.Tests.Plugins;

namespace ModManager.Tests.RestorePoints;

public class PluginsTxtRestorePointTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-ptrp-");
    private string GameRoot => Path.Combine(_root, "game");
    private string LocalAppData => Path.Combine(_root, "localappdata");
    private string PluginsPath => Path.Combine(LocalAppData, "Skyrim Special Edition", "Plugins.txt");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private GameContext Skyrim(string pluginsTxt)
    {
        Directory.CreateDirectory(Path.Combine(GameRoot, "Data"));
        File.WriteAllText(Path.Combine(GameRoot, "SkyrimSE.exe"), "exe");
        Directory.CreateDirectory(Path.GetDirectoryName(PluginsPath)!);
        File.WriteAllBytes(PluginsPath, Encoding.Latin1.GetBytes(pluginsTxt));
        var game = new GameEntry
        {
            Id = "sse-rp", GameName = "Skyrim Test", Engine = "bethesda", GameRoot = GameRoot,
            FileExtensions = new[] { "esp", "esl", "esm", "bsa" }, GroupingRule = "filename_no_ext",
            DataDir = Path.Combine(_root, "data"),
            ModLocations = new[] { new ModLocation("mods", "Data", "Data") },
        };
        Directory.CreateDirectory(game.DataDir!);
        return Scanner.GameContext(game);
    }

    [Fact]
    public void Capture_then_change_then_restore_puts_Plugins_txt_back_byte_for_byte()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\r\n*A.esp\r\n*B.esp\r\n");
        var original = File.ReadAllBytes(PluginsPath);
        var dir = Path.Combine(_root, "rp", "games", c.Game.Id);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), dir);
        Assert.NotNull(ga.PluginsTxt);
        File.WriteAllText(PluginsPath, "# h\n*Changed.esp\n");
        Assert.Null(RestorePointEngine.RestorePluginsTxt(ga, dir, c));
        Assert.Equal(original, File.ReadAllBytes(PluginsPath));
    }

    [Fact]
    public void An_out_of_scope_game_captures_no_Plugins_txt()
    {
        using var env = PluginsTxtEnvironment.Use(LocalAppData);
        var c = Skyrim("# h\n");
        File.Delete(Path.Combine(GameRoot, "SkyrimSE.exe"));
        c = Scanner.GameContext(c.Game);
        var ga = RestorePointEngine.CaptureGame(new GameCaptureInput(c.Game, c, "modsActive"), Path.Combine(_root, "rp2"));
        Assert.Null(ga.PluginsTxt);
    }

    [Fact]
    public void The_record_round_trips_as_camelCase_and_is_omitted_when_null()
    {
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var with = new PluginsTxtRecord("C:\\LA\\Skyrim Special Edition\\Plugins.txt", "ABC123");
        var json = JsonSerializer.Serialize(with, opts);
        Assert.Contains("\"path\"", json);
        Assert.Contains("\"sha256\"", json);
        Assert.DoesNotContain("\"Path\"", json);
        Assert.Equal(with, JsonSerializer.Deserialize<PluginsTxtRecord>(json, opts));
    }
}
```

Also add one assertion to whichever existing test serializes a whole `GameArchive` with the manifest's own options (search `GameArchive(` under `tests/ModManager.Tests/RestorePoints/`): a manifest with `PluginsTxt = null` contains no `"pluginsTxt"` key, and one with a record contains `"pluginsTxt"`.

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtRestorePointTests"`
Expected: build FAILS on `PluginsTxt` / `PluginsTxtRecord` / `RestorePluginsTxt`.

- [ ] **Step 3: Implement**

`RestorePointManifest.cs`: add after `GameArchive`:

```csharp
/// <summary>The game's Plugins.txt as it was at capture: where it lives and the SHA-256 of the copy kept at
/// games/&lt;id&gt;/plugins-txt/Plugins.txt. Skyrim SE, Fallout 4 and Starfield only.</summary>
public sealed record PluginsTxtRecord(string Path, string Sha256);
```

and append the trailing parameter to `GameArchive`:

```csharp
    // Skyrim SE / Fallout 4 / Starfield: Plugins.txt lives in AppData, outside every mod location, so it is
    // captured explicitly. Null = not one of those games, no file yet, or an older manifest.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PluginsTxtRecord? PluginsTxt = null
```

(Keep the existing `LeftInPlace` parameter's default and add a comma before this one.)

`RestorePointEngine.CaptureGame`: before the `return new GameArchive(`, add:

```csharp
        PluginsTxtRecord? pluginsTxt = null;
        if (Plugins.PluginsTxtSync.For(c) is { } sync && File.Exists(sync.Path))
        {
            var dest = Path.Combine(gameArchiveDir, "plugins-txt", "Plugins.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            var bytes = File.ReadAllBytes(sync.Path);
            File.WriteAllBytes(dest, bytes);
            pluginsTxt = new PluginsTxtRecord(sync.Path, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)));
        }
```

and pass `PluginsTxt: pluginsTxt` in the constructor call.

Add:

```csharp
    /// <summary>Writes the captured Plugins.txt back, snapshotting the live one first. Runs LAST, after the
    /// mods are back on, so the file names the plugins actually in Data. Null on success or nothing to do.</summary>
    public static string? RestorePluginsTxt(GameArchive ga, string gameArchiveDir, GameContext liveCtx)
    {
        if (ga.PluginsTxt is null) return null;
        var kept = Path.Combine(gameArchiveDir, "plugins-txt", "Plugins.txt");
        if (!File.Exists(kept)) return "Plugins.txt: the restore point's copy is missing.";
        var bytes = File.ReadAllBytes(kept);
        if (!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), ga.PluginsTxt.Sha256, StringComparison.OrdinalIgnoreCase))
            return "Plugins.txt: the restore point's copy doesn't match what was captured, so 626 left the current one.";
        var target = Plugins.PluginsTxtSync.For(liveCtx)?.Path ?? ga.PluginsTxt.Path;
        try
        {
            Plugins.PluginsTxtFile.WriteBytes(target, Path.Combine(liveCtx.DataDir, "plugins-txt"), bytes);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Plugins.txt: {e.Message}";
        }
    }
```

In `ReplayGame`, between step 5 (`TurnBackOn`) and step 6, add:

```csharp
        // 5b. Plugins.txt, last of the game's state: the plugins it names are back in Data by now.
        if (RestorePluginsTxt(ga, gameArchiveDir, ctx) is { } ptxt)
            remainderIssues = remainderIssues.Append(new ClearSkip("Plugins.txt", ptxt)).ToList();
```

Adapt to `remainderIssues`' real type: it is a list of `ClearSkip`. If it's declared as `IReadOnlyList<ClearSkip>`, build a new list as shown. If it's a `List<ClearSkip>`, call `.Add`.

In `RestorePointOverlay.ApplyOverlay`, at the end before `return`, call `RestorePluginsTxt(ga, gameArchiveDir, liveCtx)` and add a non-null result to the list of issues it returns. If `ApplyOverlay` has no `GameArchive` in scope, read `plan`'s archive field. Ledger what you found.

- [ ] **Step 4: Run the tests, then the restore-point suites**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~RestorePoint|FullyQualifiedName~SafeClear"`
Expected: PASS.

- [ ] **Step 5: Record the shape, commit**

Append to `.claude/rules/camelcase-json-on-disk.md`:

```markdown
- Restore-point game archive `pluginsTxt` (`src/ModManager.Core/RestorePoints/RestorePointManifest.cs` —
  `PluginsTxtRecord { path, sha256 }`, the Plugins.txt captured at `games/<id>/plugins-txt/Plugins.txt` for Skyrim SE /
  Fallout 4 / Starfield; omitted when null; covered by
  `PluginsTxtRestorePointTests.The_record_round_trips_as_camelCase_and_is_omitted_when_null`)
```

```bash
git add src/ModManager.Core/RestorePoints tests/ModManager.Tests/RestorePoints/PluginsTxtRestorePointTests.cs .claude/rules/camelcase-json-on-disk.md
git commit -m "feat(restore-points): capture and restore Plugins.txt for Skyrim SE, Fallout 4 and Starfield"
```

---

### Task 10: App surface: groups, chip action, Store-build check

App-layer code is not headless-testable. The Core logic it calls is tested in Tasks 1 to 9. This task's gate is a clean build, a UIA walk, and the pure redirect check.

**Files:**
- Create: `src/ModManager.Core/Plugins/PluginsTxtRedirect.cs`
- Test: `tests/ModManager.Tests/Plugins/PluginsTxtRedirectTests.cs`
- Create: `src/ModManager.App/Services/PluginsTxtWriteCheck.cs`
- Modify: `src/ModManager.App/ViewModels/ModRowViewModel.cs`, `src/ModManager.App/ViewModels/MainViewModel.cs`, `src/ModManager.App/MainWindow.xaml`, `src/ModManager.App/MainWindow.xaml.cs`
- Modify: `.claude/rules/automation-ids.md`

**Interfaces:**
- Consumes: `Scanner.GetPluginLoadOrderAsync`, `Scanner.FindMissingMastersAsync`, `Scanner.EnableModWithOutcomeAsync`, `PluginsTxtSync.For`, `DataRootProbe.CacheCounterpart`, the `PackageFamilyName()` helper `AgentToolService` already uses.
- Produces:
  - `PluginsTxtRedirect.IsRedirected(string localAppData, string cacheCounterpartLocal, string pluginsTxtPath) : bool`
  - `PluginsTxtWriteCheck.Redirected(GameContext c) : bool`
  - `ModRowViewModel.SectionAutomationId : string`, `ModRowViewModel.PluginGroup : PluginGroup?`
  - `MainViewModel.TurnOnMissingMasterCommand`

- [ ] **Step 1: The pure redirect check, test first**

```csharp
using ModManager.Core.Plugins;

namespace ModManager.Tests.Plugins;

public class PluginsTxtRedirectTests : IDisposable
{
    private readonly string _root = TestSupport.TempDir("mmb-redir-");
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    [Fact]
    public void A_copy_in_the_package_cache_means_the_write_was_redirected()
    {
        var la = Path.Combine(_root, "Local");
        var cache = Path.Combine(_root, "Packages", "Fam", "LocalCache", "Local");
        var real = Path.Combine(la, "Skyrim Special Edition MS", "Plugins.txt");
        Assert.False(PluginsTxtRedirect.IsRedirected(la, cache, real));
        TestSupport.Write(Path.Combine(cache, "Skyrim Special Edition MS", "Plugins.txt"), "# h\n");
        Assert.True(PluginsTxtRedirect.IsRedirected(la, cache, real));
    }
}
```

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~PluginsTxtRedirectTests"`
Expected: build FAILS, `PluginsTxtRedirect` not found.

```csharp
namespace ModManager.Core.Plugins;

/// <summary>A packaged (Store) 626 may have its AppData writes redirected into its own LocalCache, where the
/// game never looks. A Plugins.txt there means 626's edit missed the real file.</summary>
public static class PluginsTxtRedirect
{
    public static bool IsRedirected(string localAppData, string cacheCounterpartLocal, string pluginsTxtPath)
        => File.Exists(Path.Combine(cacheCounterpartLocal, Path.GetRelativePath(localAppData, pluginsTxtPath)));
}
```

Run it again. Expected: PASS.

- [ ] **Step 2: The App adapter**

`src/ModManager.App/Services/PluginsTxtWriteCheck.cs`:

```csharp
using ModManager.Core;
using ModManager.Core.AgentTool;
using ModManager.Core.Plugins;

namespace ModManager.App.Services;

/// <summary>Store build only: did 626's Plugins.txt edit land in the package's LocalCache instead of the real
/// %LOCALAPPDATA%? Unpackaged builds have no LocalCache and always answer false.</summary>
public static class PluginsTxtWriteCheck
{
    public const string RedirectedMessage =
        "626's change to Plugins.txt landed in the Store app's private copy, so the game won't see it. Nothing in your game was changed.";

    public static bool Redirected(GameContext c)
    {
        var family = AgentToolService.PackageFamilyName();
        if (family is null || PluginsTxtSync.For(c) is not { } sync) return false;
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return PluginsTxtRedirect.IsRedirected(localAppData, DataRootProbe.CacheCounterpart(localAppData, family, "Local"), sync.Path);
    }
}
```

If `PackageFamilyName()` is private in `AgentToolService`, make it `internal static` and keep its body unchanged. Ledger it.

- [ ] **Step 3: Row view-model fields**

In `ModRowViewModel.cs`, beside `SectionHeader`:

```csharp
    /// <summary>Load-order mode on a Plugins.txt game: which group this row sits in.</summary>
    public Plugins.PluginGroup? PluginGroup { get; set; }

    /// <summary>The section header's automation id: LoadOrderGroup.masters / LoadOrderGroup.plugins in
    /// Plugins.txt load-order mode, empty everywhere else.</summary>
    public string SectionAutomationId { get; set; } = "";
```

(Use `ModManager.Core.Plugins` in the `using` list rather than the qualified name if the file already imports `ModManager.Core`.)

- [ ] **Step 4: Load-order mode on a Plugins.txt game**

In `MainViewModel.EnterLoadOrderAsync`, add a branch before the `else` that calls `GetLoadOrderAsync`:

```csharp
        else if (support.Mechanism == LoadOrderMechanism.PluginsTxt)
        {
            IReadOnlyList<Scanner.PluginOrderRow> pluginRows;
            try { pluginRows = await Scanner.GetPluginLoadOrderAsync(_ctx); }
            catch (Exception e) { StatusText = ErrorRemedy.Describe(e); return; }
            var byKey = _allRows.Where(m => m.Enabled).GroupBy(m => m.Mod.Name).ToDictionary(g => g.Key, g => g.First());
            ordered = pluginRows.Where(r => byKey.ContainsKey(r.Key)).Select(r => { var row = byKey[r.Key]; row.PluginGroup = r.Group; return row; }).ToList();
        }
```

After `foreach (var r in ordered) { r.InLoadOrder = true; r.IsFirstSectionHeader = false; }`, call `RegroupHeaders(ordered)`, and add:

```csharp
    /// <summary>Plugins.txt mode: "Masters" over the first master row and "Plugins" over the first plugin row.
    /// Re-run after every drag. The headers name groups; they don't move rows. A row dragged into the wrong
    /// group is refused at Apply with the reason.</summary>
    private static void RegroupHeaders(IReadOnlyList<ModRowViewModel> rows)
    {
        foreach (var r in rows) { r.SectionHeader = null; r.SectionAutomationId = ""; }
        if (rows.FirstOrDefault(r => r.PluginGroup == Plugins.PluginGroup.Masters) is { } m) { m.SectionHeader = "Masters"; m.SectionAutomationId = "LoadOrderGroup.masters"; }
        if (rows.FirstOrDefault(r => r.PluginGroup == Plugins.PluginGroup.Plugins) is { } p) { p.SectionHeader = "Plugins"; p.SectionAutomationId = "LoadOrderGroup.plugins"; }
    }
```

In `Renumber()`, when `IsLoadOrderMode` and any row has a `PluginGroup`, call `RegroupHeaders(Mods.ToList())` and then `Mods = new ObservableCollection<ModRowViewModel>(Mods.ToList());`. The template's `x:Bind` is OneTime, so a fresh collection is what re-renders the headers.

On leaving load-order mode (`ApplyLoadOrderAsync` success, `CancelLoadOrderAsync`), clear `PluginGroup`, `SectionHeader` and `SectionAutomationId` on every row before `ReloadModsAsync`. The reload rebuilds rows anyway, so verify whether rows are rebuilt; if they are, this step is a no-op and needs no code. Ledger which.

In `ApplyLoadOrderAsync`, replace the scanner branch so a refusal keeps the mode open:

```csharp
                var result = await Scanner.ApplyLoadOrderAsync(_ctx, order);
                if (result.Refusal is not null) { StatusText = result.Refusal; return; }
                status = result.Describe();
                if (PluginsTxtWriteCheck.Redirected(_ctx)) status = PluginsTxtWriteCheck.RedirectedMessage;
```

The `finally` already clears `IsBusy`, so the early `return` is safe.

- [ ] **Step 5: Header automation id in the row template**

In `MainWindow.xaml`, on the section header `TextBlock` (`Text="{x:Bind SectionHeader}"`, near line 506), add:

```xml
AutomationProperties.AutomationId="{x:Bind SectionAutomationId}"
```

It's a `TextBlock`, a `Text` control element, so the id surfaces. Don't put it on the wrapping `Grid` (see `.claude/rules/automation-ids.md`).

- [ ] **Step 6: Missing-master condition, chip action, toggle redirect check**

In `MainViewModel`:
- Add the field `private IReadOnlyList<Plugins.MissingMaster>? _missingMasters;`.
- In `ReloadModsAsync`, next to the `MissingGameFileOffer` computation, add `_missingMasters = _ctx is not null && Plugins.PluginsTxtSync.InScope(_ctx) ? await Scanner.FindMissingMastersAsync(_ctx) : null;`. Wrap it in try/catch to null: a chip must never break a reload.
- Add `MissingMasters = _missingMasters,` to the `GameStateConditions` initializer (near line 604).
- Add the command, following `PutMissingGameFileBackCommand`'s pattern:

```csharp
    [RelayCommand]
    private async Task TurnOnMissingMasterAsync()
    {
        if (_ctx is null || _missingMasters is not { Count: > 0 } mm || mm[0].OffRow is not { } row) return;
        try
        {
            var outcome = await Scanner.EnableModWithOutcomeAsync(row, _ctx);
            await ReloadModsAsync();
            StatusText = PluginsTxtWriteCheck.Redirected(_ctx) ? PluginsTxtWriteCheck.RedirectedMessage
                : outcome.Enabled ? $"Turned on {mm[0].Master}." : $"626 couldn't turn on {mm[0].Master}: {outcome.Reason}.";
        }
        catch (Exception e) { StatusText = ErrorRemedy.Describe(e); }
    }
```

Match `EnableOutcome`'s real member names: read the record before writing this, and ledger any rename. If the view-model doesn't use `[RelayCommand]`, follow whatever pattern `PutMissingGameFileBackCommand` uses.

- After a single row toggle completes (the method `MainWindow` calls for a row's switch), add: `if (_ctx is not null && PluginsTxtWriteCheck.Redirected(_ctx)) StatusText = PluginsTxtWriteCheck.RedirectedMessage;`

In `MainWindow.xaml.cs`, in the chip-action switch near line 1888, add:

```csharp
            // Turns on the 626 row that holds the master this plugin needs; the reversible toggle, on the user's click only.
            case "missing-master": ViewModel.TurnOnMissingMasterCommand.Execute(null); break;
```

The chip's own id `StateChip.missing-master` comes from the existing binding off `GameStateChip.Id`. No XAML is needed for it.

- [ ] **Step 7: Build clean**

Stop the app if it's running. Delete `src/ModManager.App/obj` and `src/ModManager.App/bin` (XAML was edited: see the stale-codegen rule). Then:

Run: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64`
Expected: Build succeeded, 0 warnings, 0 errors.

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj > .superpowers/task10-suite.txt 2>&1; tail -5 .superpowers/task10-suite.txt`
Expected: `Passed!`, 0 failed.

- [ ] **Step 8: Record the ids, commit**

Append to `.claude/rules/automation-ids.md`:

```markdown
Added with Bethesda load order (Plugins.txt): the strip chip `StateChip.missing-master` (bound off the Core chip id) and its
action "Turn on <master>" through the singleton `StateChipAction`, shown only when 626 holds the master turned off; and, in
load-order mode on Skyrim SE / Fallout 4 / Starfield, the section headers `LoadOrderGroup.masters` and `LoadOrderGroup.plugins`
on the header `TextBlock` (bound from `ModRowViewModel.SectionAutomationId`, empty outside that mode). Not walked on a live
tree yet.
```

```bash
git add src/ModManager.Core/Plugins/PluginsTxtRedirect.cs tests/ModManager.Tests/Plugins/PluginsTxtRedirectTests.cs src/ModManager.App .claude/rules/automation-ids.md
git commit -m "feat(load-order): masters and plugins groups, missing-master action, Store redirect check"
```

---

### Task 11: Live runs on Game Pass Skyrim and the Store-build gate

These steps need Este at the keyboard for the launches. Never skip one and call it done. If a step can't be run, the final message says so, by name.

**Files:**
- Modify: `docs/smoke-tests/pending.md`
- Modify: `.claude/rules/automation-ids.md` (flip "Not walked on a live tree yet" to the walk date once walked)

- [ ] **Step 1: Add the smoke entry**

Append to `docs/smoke-tests/pending.md`:

```markdown
## Bethesda load order (Plugins.txt) — Game Pass Skyrim SE on Neb

Before: copy `%LOCALAPPDATA%\Skyrim Special Edition MS\Plugins.txt` aside. Restore it at the end and compare its hash.

1. Install a small real plugin mod through 626 and turn it on. `Plugins.txt` gains a `*` line for it. Launch to the
   main menu and quit. The `*` line is still there (the game kept it loaded). Today's build fails exactly this.
2. Turn it off: its line is gone. Turn it on: the line is back in the same place.
3. With two plugin mods on, open Reorder. "Masters" and "Plugins" headers show where they apply. Swap the two, apply,
   launch, quit. The order survived the game's rewrite.
4. Drag a regular plugin above a master and apply. Refused with the sentence, nothing written, mode stays open.
5. Install a plugin whose master isn't installed. The MISSING MASTER chip shows before launch. Launch and quit: the
   game has removed the plugin's `*`, as predicted.
6. Create a restore point, change the order, restore. `Plugins.txt` matches the captured one byte for byte.
7. Play vanilla, then bring mods back. Every plugin is back on, each in its place.
8. With the game running, try to turn a plugin off. Refused with "Close Skyrim Special Edition first...".

Expected outcome: every step as written. Walk the new ids with a UIA walk (`StateChip.missing-master`,
`LoadOrderGroup.masters`, `LoadOrderGroup.plugins`).
```

- [ ] **Step 2: Run steps 1 to 8 with Este**

Use a Release build stamped with the current version (`-p:Version=<current>`, see the debug-build version memory). Record each step's result in the ledger.

- [ ] **Step 3: Store-build gate (blocks release)**

Build and install the packaged Store build on Neb. Turn a plugin on in Skyrim. From outside the package (a plain PowerShell), check that:
- `%LOCALAPPDATA%\Skyrim Special Edition MS\Plugins.txt` changed (hash differs from before, and the new `*` line is in it), and
- `%LOCALAPPDATA%\Packages\<626 family>\LocalCache\Local\Skyrim Special Edition MS\Plugins.txt` does not exist.

If either check fails, the feature is not shippable in the Store build. Stop, report it to Este, and log the gotcha to the dashboard. Do not ship a workaround without his call (the known fix, `unvirtualizedResources`, was set aside for Store review reasons).

- [ ] **Step 4: Commit**

```bash
git add docs/smoke-tests/pending.md .claude/rules/automation-ids.md
git commit -m "docs(load-order): live smoke steps and Store-build gate for Plugins.txt"
```

---

## Self-review notes

- **Spec coverage:** components (Tasks 1 to 6), wiring (6, 7), App (10), data and safety (5, 6, 9), restore points (9), Play vanilla / Safe Clear / bring back (6: they reach `DisableEntry` / `EnableMod` through `VanillaLaunchOps` and `ModToggle`; walked in Task 11 step 7), missing-master chip (8, 10), testing (all), Store gate (11).
- **Deviations from the spec, each to confirm with Este:**
  1. The holding record field is `anchors: [{ plugin, anchor }]`, not a single `anchor`, because one row can hold several plugins.
  2. Snapshots go to `<c.DataDir>/plugins-txt/` (already per game), not `<dataDir>/plugins-txt/<gameId>/`.
  3. A light `.esp` without the master flag groups as a regular plugin, if Task 0 confirms the engine rule. The spec says light files group as masters.
  4. The Skyrim Store ID manifest addition is dropped from this plan. Nothing reads `XboxStoreId`, and the embedded manifest is regenerated from the `626-game-manifest` feed repo, so the edit belongs in a data PR there.
- **Known gap, not in the spec:** existing installs from older builds have inactive lines. Covered by Reorder and off-then-on (Review Focus 1), with no automatic fix.
