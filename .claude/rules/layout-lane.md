# Rule: measure layout in every language

Spec: `docs/superpowers/specs/2026-12-15-l7-layout-in-every-language-design.md`. The lane finds text that a translation
clips, trims or overflows, and text in a face that cannot draw it. It runs on the Debug App only.

## What it measures

- The Debug App has a layout probe and the `MMB_UI_LANGUAGE` switch. Release has neither. The probe and the switch are
  absent from a Release build.
- `scripts/measure-layout.ps1` starts the App once per culture (en-US, de-DE, ru-RU, zh-Hans), resizes it to each size
  (1280x800 and 1024x700) and opens each surface by its `AutomationId`.
- The probe writes one report per culture, size and surface. A finding has one of five kinds (`LayoutKinds`, decided by
  `LayoutRules`; 1 DIP of rounding is allowed):
  - `trimmed`: the text shows an ellipsis.
  - `cut`: NoWrap text is wider than its box, with no ellipsis.
  - `overflow`: wrapped text is taller than its box.
  - `outside`: the element ends past its clipping parent (a `ScrollViewer` does not count).
  - `font`: Han text in a face that cannot draw it. Checked in zh-Hans only.
- `L10n layout-check` compares every report with the baseline and prints the new findings.
- The lane measures the surfaces in `scripts/walk-surfaces.psd1` that open read-only. It writes every other surface to
  `unmeasured.txt` with its reason.
- The harness never moves the active game. It reads `activeGameId` from `games.json`. With no active game, it lists the
  game-view surfaces as unmeasured.
- The harness sends no keystroke. Escape through SendKeys reaches whatever window is in front, and that can be the
  person's own. The probe hides a ContentDialog when it reads a `{action:"close"}` request.

## How to run it

1. Close 626. The harness refuses to start while `ModManager.App` runs, and it never closes an app it did not start.
2. After a XAML edit, delete `src/ModManager.App/obj` and `bin`, then build:
   `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`.
3. Run `pwsh scripts/measure-layout.ps1 -Out <new folder>`. The harness refuses a non-empty `-Out` unless you pass `-Clean`.
4. Exit 0 means no new finding and no harness failure. Exit 1 means a failure or a new finding. Exit 2 means it refused to start.

## The switch run and parity (L8a)

- `-SwitchFrom <culture>` starts one App in that culture, then reaches each culture in `-Cultures` through the Settings language
  picker (a live switch) and measures it there. A culture equal to the running one is measured without a switch.
- The run backs up `app-settings.json` outside `-Out` and restores it byte-identical, since a switch writes `language`.
- A report that lands under another culture's folder after a switch fails the run: the culture did not take.
- `-SwitchFrom` needs the probe. It cannot run with `-NoProbe`.
- `-ParityWith <folder>` compares each `<culture>/<surface>.<size>.json` under `-Out` with the same file in the folder of a
  launch-per-culture run, by the set of kind plus id over its findings. Each difference is a failure. The folder must differ
  from `-Out`.
- The proof is two runs: a launch-per-culture run into one folder, then a `-SwitchFrom` run with `-ParityWith` that folder.

## The baseline

- The baseline is `tests/ModManager.Tests/Text/layout-baseline.txt`. A line has 5 tab fields: culture, surface, kind, id, reason.
- A baseline line holds data only: a game name, a mod name, a path. Culture `*` matches every culture.
- Never baseline a sentence from the table. A row that holds a table sentence wraps.
- An id with a row index (`1>10`) or a machine path breaks when the library changes. Do not baseline it.

## The fix order

1. Wrap the text.
2. Give the control room: `MinWidth`, an `Auto` column, a `WrapPanel`.
3. Shorten the translation, through the L6 pipeline (`todo`, translate, `merge`, `generate`) and a verdict review.
4. Baseline it, only if it is data that trims by design.

A Chinese `font` finding means the face cannot draw Han. Add `Microsoft YaHei UI` to the end of the family.

## What the lane cannot see

- The Nexus catalog and the mod detail need sign-in. Read their XAML.
- `SavesDialog` is excluded, because opening it can write `games.json`. Read its XAML.
- State-strip chips appear only for some games. Read the XAML for the rest.
- A fixed `Width`, a `MaxWidth` or `TextTrimming` that the longest translation cannot fit is a finding by reading. Fix it by layout.

## Gotchas

- A new control ships with its `AutomationId` in the same commit (`automation-ids.md`). The harness opens a surface by id.
- Rows in a virtualized list read as the window that is realised, not the whole list.
- A transient tooltip `Popup` can block a surface in one run. Run again before you call it a bug.
