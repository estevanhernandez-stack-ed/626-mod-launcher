# L7: measure layout in every language

Roadmap line: "A harness lane that walks each surface with `uia-lib` in each culture and fails on clipped or overflowing
text." Status: draft for Este's review, 2026-12-15. Follows L6 (German, Russian and Simplified Chinese tables, merged in
PRs #501 to #503). L8a (live language switch) and L8 (ship) come after.

## What L7 delivers

1. A measuring lane. `scripts/measure-layout.ps1` opens each measurable surface of a Debug build in each culture that has
   tables, and writes one report per culture. It exits 1 when a report holds a finding that is not on the baseline.
2. The date fix. Every date a person reads follows the culture's own order: "Dec 15" in English, "15. Dez." in German,
   "15 дек." in Russian, "12月15日" in Chinese.
3. The fixes for what the lane finds on the measured surfaces, so every culture's report is clean or baselined with a
   reason.

Success: the lane runs clean in en-US, de-DE, ru-RU and zh-Hans on the measured surfaces, at two window sizes. The en-US
text walks (`walk-surface-text.ps1`) stay byte-identical before and after the fixes, except for the date lines.

## Why UIA alone cannot measure this

UIA reports a bounding rectangle. It does not report that a `TextBlock` trimmed its text, or that a parent's clip cut a
label. A trimmed label and a full label have the same rectangle. So the lane has two halves: the harness drives the app
through UIA (`uia-lib.ps1`, as today), and a probe inside the app measures the visual tree.

## The probe (App, Debug only)

`src/ModManager.App/Diagnostics/LayoutProbe.cs`, compiled only under `#if DEBUG`. A Release build carries none of it.

- **On.** The probe starts when the environment variable `MMB_LAYOUT_PROBE` names a folder. Otherwise it does nothing.
- **Trigger.** The harness writes `<folder>/request.json` (`{ surface, size }`). A `FileSystemWatcher` sees it, and the probe
  runs on the UI thread through the `DispatcherQueue` after one idle layout pass. It writes
  `<folder>/<culture>/<surface>.<size>.json` and deletes the request. A file trigger adds no control to the UI and no id to
  the tree.
- **What it walks.** The main window's visual tree and every open popup (`VisualTreeHelper.GetOpenPopupsForXamlRoot`), so a
  `ContentDialog` and a flyout are measured with the window behind them.
- **What it measures.** Every visible `TextBlock` with text, including the ones a control template creates for a button,
  a check box or a header. For each:
  - **Trimmed:** `IsTextTrimmed` is true.
  - **Cut:** a clone `TextBlock` with the same text and font properties, measured with no width limit, is wider than the
    live one's `ActualWidth` plus 1 DIP, and the live one does not wrap.
  - **Overflow:** the live one wraps, and the clone, measured at the live `ActualWidth` with no height limit, is taller
    than the live `ActualHeight` plus 1 DIP.
  - **Outside:** the element's bounds, in window coordinates, end outside its nearest clipping ancestor that is not a
    `ScrollViewer`.

  The clone never enters the live tree, so the probe changes nothing a person sees. Sizes are in DIPs, so the display
  scale does not change a finding.
- **A finding** carries the kind, the text, the element's `AutomationId` (or `x:Name`, or the nearest ancestor's id), the
  type, and the two sizes. The text is in the report so a person can read it without the app.

## The report and the baseline (Core)

`src/ModManager.Core/Diagnostics/LayoutReport.cs`: the records `LayoutReport { culture, surface, size, findings }` and
`LayoutFinding { kind, id, type, text, needed, actual }`, read and written as camelCase JSON (`AtomicJson`), with a
round-trip test. `LayoutBaseline` reads `tests/ModManager.Tests/Text/layout-baseline.txt` (one line per allowed finding:
`culture<TAB>surface<TAB>kind<TAB>id<TAB>reason`) and returns the findings that are not on it. Pure, tested.

Some trimming is on purpose. A mod name or a game name that is too long for its row trims with an ellipsis, and that is
the design. Those go on the baseline with the reason "data, trims by design", per id, once for every culture. A sentence
from the table never goes on the baseline: a trimmed sentence is a bug.

## Choosing the culture without touching settings

`Program.ApplyLanguage` reads `language` from the real `app-settings.json`, and `UiLanguage.Shipped` is still only en-US,
so today no setting can show German. Under `#if DEBUG`, `ApplyLanguage` first reads `MMB_UI_LANGUAGE`. When it names a
culture, the app applies it through `UiLanguage.Apply` and `SetResourceLanguage` and skips `Resolve`, so `Shipped` is
not consulted. Este's settings file is never read for language or written. Release builds ignore the variable. L8's
picker replaces none of this; the variable stays as the harness seam.

## The harness

`scripts/measure-layout.ps1 -Cultures en-US,de-DE,ru-RU,zh-Hans -Out <folder>`.

1. If any `ModManager.App` process runs, stop with "Close 626 first." The harness never closes an app it did not start.
2. For each culture: start the Debug build with `MMB_UI_LANGUAGE` and `MMB_LAYOUT_PROBE` set, and wait for `SettingsButton`.
3. For each size, 1280×800 and 1024×700 DIPs (`TransformPattern.Resize`): for each measurable surface, open it the way
   `walk-surfaces.psd1` says, write the request, wait up to 10 seconds for the report, then close the surface.
4. Close the app with `WindowPattern.Close()` in a `finally`.
5. Compare every report with the baseline through a small `tools/L10n` command, `layout-check --in <folder>`, which calls
   `LayoutBaseline`. Print each new finding as one line. Exit 1 if there is one.

The lane needs a desktop session, so CI does not run it. It runs like the smoke scripts: by hand, before a release that
changes a surface or a table, and at the end of L7.

## Which surfaces are measured

The lane reuses the openers in `walk-surfaces.psd1`: Settings, the library, Updates, the main window with a game open,
and Profiles. Opening a surface for layout needs less than walking its text: no button inside is pressed. So L7 adds a
`LayoutOpen` field to surfaces that are marked `none` today but open and close safely, each checked by hand in the plan.
Candidates: `AddGameDialog` (open, then Cancel), `SavesDialog` (open, then Close, with no button pressed). A surface that
writes when it opens, such as `LibraryCheckDialog`, stays out. The report names every unmeasured surface, so absence is
said out loud and never read as clean.

## The date fix

Today seven sites force English order: `"MMM d"` in `KnownGood.cs` (2), `GameStateStrip.cs`, `BrokenModLogs.cs` and
`MainViewModel.cs`, and `{0:MMM d, yyyy}` or `{2:MMM d}` in three App keys (`NexusCatalogView_Updated`,
`NexusModDetail_Updated`, `SaveOffer_SourceLabel`). Fence 4 pins the format token in every table, so a translator cannot
fix it.

- Core gets `DisplayDates.MonthDay(DateTime, CultureInfo)` and `DisplayDates.Date(DateTime, CultureInfo)`. `MonthDay`
  takes the culture's `MonthDayPattern` with `MMMM` shortened to `MMM`. `Date` takes the `LongDatePattern` without the
  weekday, with `MMMM` shortened to `MMM`. Both give today's English exactly ("Dec 15", "Dec 15, 2026").
- The five Core and App code sites call them.
- The three keys change to `{0}` (or `{2}`) in all four tables, and the code passes the formatted string. Fence 4 then
  holds again on the new tokens.
- Tests pin the output in en-US, de-DE, ru-RU and zh-Hans, so an ICU change shows up as a red test.

## How a finding gets fixed

In this order, and the en-US walk stays identical:

1. Let it wrap. Most clips are a fixed width or `NoWrap` on a sentence. Change the layout, not the words.
2. Give it room. A fixed `Width` becomes `MinWidth`, or a column becomes `Auto`.
3. Shorten the translation. Only where the layout cannot move (a segmented control, a chip). The new text goes through
   the L6 pipeline: catalog edit, an independent verdict, `apply`, `generate`. The review log records why.

## Carries from L6 that L7 takes

- Month-first dates under de-DE, ru-RU and zh-Hans (dashboard task-1797352750311-50t82q3k0).
- Long Russian labels (task-1797354243524-88lqau77m).
- Two long German Nexus sort labels.
- Chinese font fallback and line breaking. The probe measures what the font actually renders. A zh-Hans report also
  lists every `TextBlock` whose `FontFamily` is not a CJK-capable family, as kind `font`, so a fallback gap is found by
  measurement and not by eye.

## Not in L7

- A pseudo-locale (stretched English) that would find clips before a translation exists. Worth it before the next
  language; carried to L8 as a note.
- Display scales other than the machine's own. Sizes are in DIPs, and Este's Windows settings are not changed.
- CI. The lane needs a desktop and a built App.
- Surfaces that write when they open.

## Rulings to confirm

| Ruling | Cost if wrong |
|---|---|
| The probe lives in the App under `#if DEBUG`, triggered by a request file, not a UIA control. | A Release-only clip would go unseen. Layout does not differ between Debug and Release, so the risk is low. |
| `MMB_UI_LANGUAGE` bypasses `Shipped` in Debug only. | None for users; a Debug build can show a half-made table, which is the point. |
| Two window sizes, 1280×800 and 1024×700 DIPs. | A narrower window can still clip. Adding a size is one line in the harness. |
| Dates use the culture's own pattern, with the month shortened. | A culture whose long pattern is odd gives an odd short date. Pinned by tests per culture. |
| L7 fixes what it finds, not only reports it. | L7 grows past M if German clips widely. The plan splits the fixes per surface so they can ship in parts. |
