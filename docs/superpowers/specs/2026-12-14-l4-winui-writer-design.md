# L4: a WinUI writer for the XAML sweep

Status: done. The dry-run record is `docs/superpowers/research/2026-12-14-l4-winui-dry-run.md`; it measured `CountAll` at 492, not the 493 below. Roadmap step L4. The writer's own design lives in Vibe-Lingual:
`Vibe-Lingual/docs/2026-12-14-winui-stack-design.md` (KTD-8). This spec covers 626's side.

## The result

L4 ships two things. Vibe-Lingual gains a `winui-resw` writer that converts WinUI XAML literals to `x:Uid` and `.resw`
keys. 626 gains a script that turns the writer's output into its own records, plus a zero-write dry run over the 27
XAML files that still hold English. L4 converts no 626 surface. L5 applies the writer one surface per PR.

Este's rulings, 2026-12-14:

- L4 is the writer and a dry run. The sweep is L5, surface by surface, each PR with a walk and the fences.
- The writer is generic. 626's rules reach it through config, and 626's records come from a manifest the writer emits.

## Why a writer at all

After L3c, `XamlProseScanner.CountAll` counts 493 display literals in 27 files. Settings took 70 keys by hand over 3
tasks. A writer that does the mechanical part leaves only the judgment calls (inline text, names a policy cannot
produce) for a person. Vibe-Lingual's WPF writer swept RoRoRo's 29 files at about 99%.

## The hazard to fix first

Vibe-Lingual tags any `.csproj` with a `-windows` TargetFramework as WPF. 626 has one, so it detects as WPF today, and
the WPF writer would write `{x:Static}` references that crash a WinUI app at load. KTD-8 adds a `winui` stack checked
first. **Do not run `vibe-lingual extract` on 626 until L4 lands.**

## What 626 hands the writer

A Vibe-Lingual config for 626, committed at `.vibe-lingual/config.json` (camelCase, like every file 626 writes):

- `winui.uidPolicy`: `automationId-first`. This matches `app-text.md`: a dot-free `AutomationId` is the `x:Uid`;
  otherwise `<Surface><Thing>`.
- `winui.uidPrefix`: per file, where the default is wrong. `MainWindow.xaml` → `Main`, `LibraryView.xaml` →
  `Library`, `Tools/ToolsPanel.xaml` → `Tools`.
- `winui.resw`: `src/ModManager.App/Strings/en-US/Resources.resw`.
- The 23 product nouns (fence 6) are not a writer concern. They stay English inside the values.

## What the writer hands back

A conversion manifest, one row per key: `{ key, literal, file, line, kind, property }`. `literal` is the XAML value
as written, entities not decoded. This matches the ledger's rule for `x:Uid` rows, which compares the XML-decoded
literal to the table value.

## The 626 glue: `scripts/apply-xaml-manifest.ps1`

Input: a manifest. Output, for each XAML file in it:

1. Ledger rows appended to `tests/ModManager.Tests/Text/app-conversion-ledger.txt` under a `# <file>` header, one
   `Key<TAB>literal` per row, in manifest order. A key already in the ledger is refused, not repeated.
2. The file's line in `app-xaml-prose-baseline.txt` is lowered to the fence-1 count left after conversion, or removed
   at 0. The script runs `XamlProseScanner` through a test filter with `MMB_UPDATE_BASELINE=1` to a scratch copy, and
   takes only that file's line. Every other line stays. (L3c found the update rewrites another baseline's line
   endings, so the script never writes the regenerated files in place.)
3. A report of the staged sites (file, line, kind, reason) for the person doing the surface.

The script never edits XAML or `.resw`; the writer does. Running it twice on one manifest changes nothing the second
time.

An xUnit test proves it: `tests/ModManager.Tests/Text/ApplyXamlManifestTests.cs` runs the script on a fixture
manifest against scratch copies, and checks the rows, the baseline line, the refusal of a repeated key, and the second
run's no-op.

## The dry run

Run the writer on 626 with `--dry-run`, from a clean `master`. Record in
`docs/superpowers/research/2026-12-14-l4-winui-dry-run.md`:

- files that would change, keys that would be added, and staged sites with reasons, per file;
- the total against `CountAll`'s 493, with every gap explained (a literal the writer converts that `CountAll` does
  not count, or the reverse);
- proof of zero writes: `git status` clean and every XAML file's hash unchanged.

A gap in the writer found here is fixed in Vibe-Lingual before L4 closes, the same way the WPF dry run fixed a
`FontFamily` false positive.

## Exit criteria

- Vibe-Lingual: KTD-8 merged with its fixtures; the WinUI detection test green; WPF and JS fixtures byte-identical.
- 626: `.vibe-lingual/config.json`, `scripts/apply-xaml-manifest.ps1` and its test merged; the dry-run record
  committed; the roadmap's L4 line marked done with the record's numbers.
- No 626 XAML or `.resw` changed in L4.

## What L5 inherits

- Per surface: run the writer for one file, apply the manifest, hand-convert the staged sites, walk the surface before
  and after, and lower the file's `CountAll` and baseline lines.
- A walk script per surface. `scripts/walk-settings-text.ps1` is Settings-only; L5's first PR generalizes it to take a
  surface name.
- App C# is not touched by the writer. L5 converts it after the XAML, with `Loc`, as L3c did.
