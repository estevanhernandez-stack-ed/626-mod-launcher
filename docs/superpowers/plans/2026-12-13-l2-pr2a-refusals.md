# L2 PR 2a: refusals and failures, implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every sentence Core uses to refuse or report a failure in the intake and toggle paths comes from
`CoreStrings.resx`, with the English byte-identical. This includes the typed exceptions other code catches by type.
DirectInject, Scanner and DropRouter are left for PR 2b.

**Architecture:** PR 1 built the table and `CoreUserException`, but `CoreUserException` is sealed, and nine call sites
catch this surface's failures by type (`HeldFolderLeftException : IOException`, `HeldCopyCollisionException`,
`WorldInGameSaveException`, plain `InvalidOperationException`). So the "has a key" fact becomes an interface,
`ICoreText`. Typed exceptions keep their base classes and implement it, and the English error log checks the interface.
Byte identity is proven two ways. A pure composer is pinned by an English test before it moves. A throw deep in a file
operation gets a line in a conversion ledger, and a test re-renders that line from the table and compares it with the
literal it replaced.

**Tech Stack:** .NET 10, C#, xUnit 2.9, `System.Resources.ResourceManager`.

**Spec:** `docs/superpowers/specs/2026-12-13-l2-core-text-design.md`. **Inventory** (read it, it is the per-line map):
`docs/superpowers/research/2026-12-13-l2-pr2-inventory.md`.

## Global Constraints

- Branch `feat/l2-pr2a-refusals` off `master`. Conventional commits, area `core-text`.
- Every commit ends with: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- Never run bare `dotnet test` or `dotnet build` at the repo root. The suite is
  `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`. App build:
  `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -v q -nologo`. Never build the App while it runs.
- Tests never touch the real `%LOCALAPPDATA%` or `%APPDATA%`.
- The English a person sees is **byte-identical**. No copy edits ride along, including the known quirks. A pin that goes
  red is a conversion bug, never a reason to edit the pin. Never edit or regenerate
  `tests/ModManager.Tests/Text/state-strip-english.golden.txt`.
- Follow `.claude/rules/core-text.md`. Keys are `<Surface>_<Thing>`, plural families `<Key>_one` / `<Key>_other`, no
  leading or trailing spaces in a value.
- **Never change which type is thrown** where the inventory's "Answers §1" lists a catch by type. Keep the type and make
  it carry a key (Task 1). A plain `InvalidOperationException` that is caught by type becomes
  `CoreInvalidOperationException`, which still derives from `InvalidOperationException`.
- **Text that is matched, compared or persisted is not prose.** The OS-message fragments in `ErrorRemedy.Mentions`,
  `DirectInject.LoaderName`, and the `SkippedItem.Reason` tokens stay English. Mark them `// not-prose: <why>`. The
  `SkippedItem` tokens belong to 2b and are not touched here.
- Anything written to disk from an exception message writes English: `CoreTextLog.English(ex)` (Task 1).
- The prose baseline is lowered in the same commit as each conversion (`MMB_UPDATE_BASELINE=1` for that one command
  only, then read the diff: only the task's files move, and only down).
- Dates keep their current invariant format. No translations. `docs/cart-runs/` stays untracked.

## Review Focus

1. **A typed refusal on a non-English Windows after L3.** `HeldFolderLeftException` must still be caught by the two
   typed catch sites, show the localized sentence, and log English. Pinned in Task 1 and Task 5.
2. **`ErrorRemedy.Describe` wrapping a converted exception.** The generic branch appends "If it keeps happening, try
   again after a Refresh." to `e.Message`. Expected: the same English as before for an English user, and no double
   period. Pinned in Task 3.
3. **A converted message that reaches a file on disk** (restore-point `leftInPlace[].reason`, `turnOffSkipped`, the
   agent audit). Expected: English on disk whatever the UI language, so a restore point written in German still reads
   in English. Pinned in Task 8.
4. **A refusal that is also control flow** (`SaveModInstaller` `RequireSafeGuid`, caught at `SaveModStore.cs:61,74`).
   Expected: the catch still fires. Pinned in Task 7.
5. **A literal that moved with a changed hole order or format specifier** (`{count:N0}`). Expected: the conversion
   ledger catches it. Pinned in Task 2's own tests.

---

### Task 1: `ICoreText`, so typed exceptions can carry a key

**Files:**
- Modify: `src/ModManager.Core/Text/CoreTextException.cs`
- Create: `src/ModManager.Core/Text/ICoreText.cs`
- Create: `tests/ModManager.Tests/Text/CoreTextInterfaceTests.cs`

**Interfaces:**
- Consumes: `CoreText.Format`, `CoreText.FormatInvariant` (PR 1).
- Produces:
  - `public interface ICoreText { string TextKey { get; } IReadOnlyList<object?> TextArgs { get; } string EnglishMessage { get; } }`
  - `public readonly record struct CoreTextParts(string Key, object?[] Args)`, with `string Localized` and
    `string English`.
  - `public class CoreInvalidOperationException : InvalidOperationException, ICoreText` with a `(string textKey,
    object?[] textArgs, Exception? inner = null)` constructor.
  - `CoreTextException` implements `ICoreText`.
  - `CoreTextLog.Describe` treats any `ICoreText` link as a Core link.
  - `public static string CoreTextLog.English(Exception ex)` returns `EnglishMessage` for an `ICoreText` and
    `ex.Message` otherwise, never throws, and is for writing a message to disk.

- [ ] **Step 1: Write the failing tests**

```csharp
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class CoreTextInterfaceTests
{
    private sealed class HeldThing(string name)
        : IOException(new CoreTextParts("CoreText_ProbeError", [name]).Localized), ICoreText
    {
        private readonly CoreTextParts _parts = new("CoreText_ProbeError", [name]);
        public string TextKey => _parts.Key;
        public IReadOnlyList<object?> TextArgs => _parts.Args;
        public string EnglishMessage => _parts.English;
    }

    [Fact]
    public void A_typed_exception_keeps_its_base_and_logs_English()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        Exception ex = new HeldThing("Thing");
        Assert.IsAssignableFrom<IOException>(ex);
        Assert.StartsWith("[", ex.Message);
        Assert.DoesNotContain("[", CoreTextLog.Describe(ex));
        Assert.Contains("[CoreText_ProbeError]", CoreTextLog.Describe(ex));
    }

    [Fact]
    public void CoreInvalidOperationException_is_still_an_InvalidOperationException()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        Exception ex = new CoreInvalidOperationException("CoreText_ProbeError", ["Thing"]);
        Assert.IsAssignableFrom<InvalidOperationException>(ex);
        Assert.StartsWith("[", ex.Message);
        Assert.Equal(((ICoreText)ex).EnglishMessage, CoreTextLog.English(ex));
    }

    [Fact]
    public void English_is_the_message_for_an_exception_with_no_key()
        => Assert.Equal("plain", CoreTextLog.English(new IOException("plain")));

    [Fact]
    public void A_wrapper_around_a_typed_exception_logs_its_English()
    {
        using var _ = CoreText.UseTable(new PseudoTable());
        var wrapped = new InvalidOperationException("outer", new HeldThing("Thing"));
        Assert.DoesNotContain("[Couldn't", CoreTextLog.Describe(wrapped));
    }
}
```

`CoreText_ProbeError` is PR 1's probe key: `Couldn't probe {0}.`

- [ ] **Step 2: Run them and watch them fail**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~CoreTextInterfaceTests"`
Expected: build fails, `ICoreText` / `CoreTextParts` not found.

- [ ] **Step 3: Implement**

`src/ModManager.Core/Text/ICoreText.cs`:

```csharp
namespace ModManager.Core.Text;

/// <summary>An exception whose message comes from the table. Implemented by <see cref="CoreTextException"/> and by
/// typed exceptions that other code catches by type, so they keep their base class (IOException,
/// InvalidOperationException) and still log English.</summary>
public interface ICoreText
{
    string TextKey { get; }
    IReadOnlyList<object?> TextArgs { get; }
    string EnglishMessage { get; }
}

/// <summary>The key and arguments a typed exception carries. Pass <see cref="Localized"/> to the base constructor and
/// keep the parts for <see cref="ICoreText"/>.</summary>
public readonly record struct CoreTextParts(string Key, object?[] Args)
{
    public string Localized => CoreText.Format(Key, Args);
    public string English => CoreText.FormatInvariant(Key, Args);
}

/// <summary>A refusal that callers catch as <see cref="InvalidOperationException"/>. Use where a plain
/// InvalidOperationException was thrown and something catches that type; otherwise use <see cref="CoreUserException"/>.</summary>
public class CoreInvalidOperationException(string textKey, object?[] textArgs, Exception? inner = null)
    : InvalidOperationException(CoreText.Format(textKey, textArgs), inner), ICoreText
{
    public string TextKey { get; } = textKey;
    public IReadOnlyList<object?> TextArgs { get; } = textArgs;
    public string EnglishMessage => CoreText.FormatInvariant(TextKey, [.. TextArgs]);
}
```

In `CoreTextException.cs`:
- declare `public class CoreTextException : Exception, ICoreText`;
- in `CoreTextLog.Compose` and `ComposeChain`, replace every `is CoreTextException` / `CoreTextException c` test with
  `is ICoreText` / `ICoreText c` (the header uses `c.GetType().FullName` via the exception, so keep the exception
  variable for the type name);
- add:

```csharp
    /// <summary>The message to write to disk: English for a keyed exception, the message itself otherwise. Never
    /// throws. A restore point or audit line written on a German Windows still reads in English.</summary>
    public static string English(Exception ex)
    {
        try { return ex is ICoreText t ? t.EnglishMessage : ex.Message; }
        catch { return ex.GetType().FullName ?? "Exception"; }
    }
```

- [ ] **Step 4: Run the filter, then the CoreText filter**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~ModManager.Tests.Text"`
Expected: PASS. The PR 1 `CoreTextExceptionTests` stay green, parity test included.

- [ ] **Step 5: Lower the baseline if `Text/` moved, run the suite, commit**

```bash
git add src/ModManager.Core/Text/ tests/ModManager.Tests/Text/CoreTextInterfaceTests.cs
git commit -m "feat(core-text): typed exceptions carry a key and keep their base class"
```

---

### Task 2: The conversion ledger

**Files:**
- Create: `tests/ModManager.Tests/Text/conversion-ledger.txt`
- Create: `tests/ModManager.Tests/Text/ConversionLedgerTests.cs`

**Interfaces:**
- Produces: the ledger format, which every later task appends to. One line per converted literal, tab-separated:
  `Key<TAB>literal`. `literal` is the C# string body exactly as it stood in source, without the quotes and without the
  `$` prefix. Escapes stay as written (`\"`, `\\`). Holes stay as written (`{name}`, `{count:N0}`,
  `{(x ? "a" : "b")}`). Blank lines and `#` comment lines are ignored.

The test renders each key's English with the n-th `{…}` of the resx value replaced by the hole the ledger literal has at
that position, then unescapes both, and asserts the two are equal. A changed word, a lost space, a swapped hole order
or a dropped format specifier fails.

- [ ] **Step 1: Write the tests (the checker and its own cases)**

```csharp
using System.Text.RegularExpressions;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

/// <summary>Every literal L2 moved out of Core, beside the key it became. The table's English, with its {0} {1} holes
/// replaced by the literal's own holes in order, must equal the literal: the byte-identity proof for text no test can
/// reach without a real game folder. The reviewer checks that each literal appears as a removed line in the diff.</summary>
public class ConversionLedgerTests
{
    private static readonly Regex TableHole = new(@"\{(\d+)(:[^}]*)?\}", RegexOptions.Compiled);

    internal static IEnumerable<string> Holes(string literal)
    {
        // A C# interpolation hole: { … } with nested braces/quotes inside; "{{" and "}}" are escaped braces, not holes.
        for (var i = 0; i < literal.Length; i++)
        {
            if (literal[i] != '{') continue;
            if (i + 1 < literal.Length && literal[i + 1] == '{') { i++; continue; }
            var depth = 0; var start = i;
            for (; i < literal.Length; i++)
            {
                if (literal[i] == '{') depth++;
                else if (literal[i] == '}' && --depth == 0) break;
            }
            yield return literal[start..(i + 1)];
        }
    }

    internal static string Render(string tableValue, string literal)
    {
        var holes = Holes(literal).ToList();
        string Spec(string hole) => hole.Contains(':') && !hole.Contains('"') ? hole[hole.LastIndexOf(':')..^1] : "";
        return TableHole.Replace(tableValue, m =>
        {
            var n = int.Parse(m.Groups[1].Value);
            if (n >= holes.Count) return $"<<missing hole {n}>>";
            var spec = m.Groups[2].Success ? m.Groups[2].Value : "";
            return spec == Spec(holes[n]) ? holes[n] : $"<<spec {spec} vs {holes[n]}>>";
        }).Replace("{{", "{").Replace("}}", "}");
    }

    private static string Unescape(string s) => s.Replace("\\\"", "\"").Replace("\\\\", "\\").Replace("{{", "{").Replace("}}", "}");

    [Theory]
    [InlineData("Couldn't move {0}.", "Couldn't move {name}.", true)]
    [InlineData("{0} of {1}", "{done} of {total}", true)]
    [InlineData("{1} of {0}", "{done} of {total}", false)]
    [InlineData("{0:N0} files", "{count:N0} files", true)]
    [InlineData("{0} files", "{count:N0} files", false)]
    [InlineData("Couldnt move {0}.", "Couldn't move {name}.", false)]
    public void The_checker_tells_a_faithful_move_from_a_changed_one(string table, string literal, bool same)
        => Assert.Equal(same, Unescape(Render(table, literal)) == Unescape(literal));

    public static IEnumerable<object[]> Lines()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Text", "conversion-ledger.txt");
        foreach (var raw in File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith('#')) continue;
            var tab = raw.IndexOf('\t');
            yield return [raw[..tab], raw[(tab + 1)..]];
        }
    }

    [Theory]
    [MemberData(nameof(Lines))]
    public void Each_moved_literal_reads_the_same_from_the_table(string key, string literal)
        => Assert.Equal(Unescape(literal), Unescape(Render(CoreText.RawEnglish(key), literal)));

    [Fact]
    public void The_ledger_is_not_empty_once_a_surface_moved()
        => Assert.NotEmpty(Lines());
}
```

Add to `CoreText` (it reads the default table, never the test override, and throws on a missing key so a typo in the
ledger is red):

```csharp
    internal static string RawEnglish(string key)
        => DefaultTable.Get(key, CultureInfo.InvariantCulture) ?? throw new KeyNotFoundException(key); // not-prose
```

A raw read is needed because `FormatInvariant` would fill the holes.

Seed `conversion-ledger.txt` with a header comment explaining the format, and one real line from Task 1's probe only if
it is a moved literal. Otherwise leave only the comment, and mark `The_ledger_is_not_empty_once_a_surface_moved` with
`Skip = "until Task 3"`. Task 3 removes the skip.

Copy the ledger to the output directory: add
`<None Update="Text\conversion-ledger.txt" CopyToOutputDirectory="PreserveNewest" />` to the test csproj, or read it
from the source tree the way `CoreProseFenceTests.BaselinePath()` does. Prefer the source tree, for the same reason the
fence does.

- [ ] **Step 2: Run, see the checker theory pass and the member theory empty or skipped**

Run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj --filter "FullyQualifiedName~ConversionLedgerTests"`
Expected: the six checker rows PASS. If one fails, fix the checker, never the row.

- [ ] **Step 3: Commit**

```bash
git add tests/ModManager.Tests/Text/ConversionLedgerTests.cs tests/ModManager.Tests/Text/conversion-ledger.txt src/ModManager.Core/Text/CoreText.cs
git commit -m "test(core-text): a ledger proves each moved literal reads the same from the table"
```

---

## Tasks 3 to 7: the conversions

Each conversion task follows the same seven steps. The inventory gives every counted line with its class, display path
and pin.

1. **Pin first.** For each UI or AGENT line the inventory marks UNPINNED, PARTIAL or TYPE-only and that a pure call can
   reach (a composer, a refusal thrown before any file operation, a result record built from arguments), write an
   English test that asserts the full sentence with `Assert.Equal`. Run it against today's code: it must PASS before
   anything moves. Lines only a real file operation can reach go in the ledger instead (step 3).
2. **Convert.** Literal to `CoreText.Get/Format/Plural`. A thrown message:
   - `throw new CoreUserException(key, [args])` where nothing catches the type;
   - `new CoreInvalidOperationException(key, [args])` where something catches `InvalidOperationException`;
   - the typed exception itself, made to implement `ICoreText` through `CoreTextParts`, where it is caught by its own
     type.
   An inline `n == 1 ? "" : "s"` becomes a `Plural` family. Pin both n=1 and n=2 in step 1 first.
3. **Ledger.** One line per literal moved, in the task's own block, headed `# <file>`.
4. **Reads the table.** A `PseudoTable` test per converted branch that a pure call can reach. The model is
   `tests/ModManager.Tests/Text/StateStripReadsTheTableTests.cs`.
5. **Not prose.** Lines the inventory classes INTERNAL or LOG get `// not-prose: <why>`.
6. **Baseline.** Regenerate. Only this task's files move, all down. Record the new total in the report.
7. **Suite, commit.** Full suite green. Commit message `refactor(core-text): <surface> reads its sentences from the
   table`.

A literal built from fragments, or with English grammar in code, moves as-is into whole-sentence keys where the English
allows it byte-identically. Where it doesn't (a fragment shared between two sentences), key the fragments, keep the
English identical, and list the site under "Left for L6" in the report.

### Task 3: `ErrorRemedy`, `AntiCheat`, `HoldingName`, `SafeMove`

**Files:** `src/ModManager.Core/ErrorRemedy.cs`, `AntiCheat.cs`, `HoldingName.cs`, `SafeMove.cs`, `CoreStrings.resx`,
tests under `tests/ModManager.Tests/Text/`, the ledger, the baseline.

- `ErrorRemedy`:
  - Its five UI bodies move, and the `"{action} — {body}"` join becomes `ErrorRemedy_WithAction` = `{0} — {1}`.
  - The generic suffix " If it keeps happening, try again after a Refresh." becomes a key, joined after `Sentence(…)`
    with `" "`. Pin `Describe` for each branch, with and without an action, before moving. That includes a
    `CoreUserException` through the generic branch, which must read exactly as an `InvalidOperationException` with
    the same message did.
  - `Mentions` fragments (lines 34 and 36) are not prose.
  - The `HeldCopyCollisionException => e.Message` pass-through branches stay as they are.
- `SafeMove`: its two LOG lines (inner IOExceptions reached only through `InnerException`) are not prose. The UI lines
  move. **Keep the `ExceptionDispatchInfo` rethrow at line 153 exactly as it is.** The original IOException and its
  HResult must survive, and `ErrorRemedy` reads that HResult.

### Task 4: `MissingGameFile`, `EditedGameFile`

**Files:** `src/ModManager.Core/MissingGameFile.cs`, `EditedGameFile.cs`, plus the same test, ledger and baseline
files. These feed state-strip chip details and actions. The strip golden pins the chip labels, so pin these details
and actions first.

### Task 5: `ModToggle`, `ModUninstall`

**Files:** `src/ModManager.Core/ModToggle.cs`, `ModUninstall.cs`, the same test, ledger and baseline files.

- `HeldFolderLeftException` keeps `: IOException` and implements `ICoreText` via `CoreTextParts`. Pin that the catch
  sites at `MainViewModel.cs:1825-1829` and `GameWriteTools.cs:218-229` still catch it. A Core-side test catching it
  as `HeldFolderLeftException` and as `IOException` is enough, since those App and agent sites catch by that type.
- `ModToggle.cs:217-218` swallows an IOException with a bare catch. Leave it.

### Task 6: `FrameworkInstaller`, `Ue4ssLuaInstaller`

**Files:** `src/ModManager.Core/Frameworks/FrameworkInstaller.cs`, `src/ModManager.Core/Ue4ssLuaInstaller.cs`, the same
test, ledger and baseline files.

- The two `FileNotFoundException`s with two-word messages (`FrameworkInstaller.cs:115`, `Ue4ssLuaInstaller.cs:30`)
  stay `FileNotFoundException`, because `ErrorRemedy` maps the type to its own sentence. Mark their messages not prose
  only if the inventory classes them INTERNAL. Otherwise subclass `FileNotFoundException` with `ICoreText`.

### Task 7: `SaveModFlow`, `SaveModInstaller`

**Files:** `src/ModManager.Core/SaveModFlow.cs`, `SaveModInstaller.cs`, the same test, ledger and baseline files.

- `WorldInGameSaveException` and `WorldAlreadyPresentException` keep their types and implement `ICoreText`, because
  `SaveModFlow.cs:128-129` and the tests match them by type.
- `RequireSafeGuid` (lines 211 and 220) is control flow caught at `SaveModStore.cs:61,74`. Throw
  `CoreInvalidOperationException`. Pin that `SaveModStore`'s catch still fires.

---

### Task 8: English on disk

**Files:**
- Modify: `src/ModManager.Core/RestorePoints/RestorePointRemainder.cs` (the `leftInPlace[].reason` write near
  lines 408-411).
- Modify: the `turnOffSkipped` writer and the agent audit writer, wherever an exception's `.Message` is persisted. Find
  them with `grep -rn "\.Message" src/ModManager.Core src/ModManager.Mcp`, then read each site.
- Test: `tests/ModManager.Tests/Text/EnglishOnDiskTests.cs`

Every persisted exception message goes through `CoreTextLog.English(ex)`.
- [ ] Write a test per site: a `CoreUserException` thrown under `PseudoTable` and de-DE, so the persisted record holds
  the unwrapped English. Use the site's own pure builder if it has one; otherwise drive it with a temp data root. Watch
  each fail first.
- [ ] Convert each site. Run the suite and commit
  `fix(core-text): a keyed failure is written to disk in English`.

A persisted composed sentence is a spec violation in its own right ("never persist a composed sentence"). Writing
English keeps restore points readable and stable, which is the minimum this PR owes. Storing kind and data instead is
PR 3's job, and the report must say so.

### Task 9: Docs

**Files:** `.claude/rules/core-text.md`, `docs/roadmap.md` (L2 entry), the spec's *Order of work*.

- Rule: add `ICoreText` / `CoreTextParts` / `CoreInvalidOperationException` (typed exceptions keep their base type),
  `CoreTextLog.English` for anything written to disk, and the conversion ledger.
- Spec, *Order of work*: item 2 becomes **2a** (this plan) and **2b**. 2b is `DirectInject`, `Scanner` and
  `DropRouter`, with the `SkippedItem.Reason` status tokens moved to a code field first (`'kept existing'` is compared at
  `IntakeTools.cs:224` and in four tests), and `DirectInject.LoaderName` kept English as an identity.
- Roadmap: one progress line for 2a, with the baseline total.
- Run the suite and commit `docs(core-text): typed refusals, the ledger, and English on disk`.
