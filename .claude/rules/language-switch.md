# Rule: the language switch swaps the window

Spec: `docs/superpowers/specs/2026-12-15-l8a-live-language-switch-design.md`. Picking a language in Settings builds a new
`MainWindow` in the new culture and retires the old one. Nothing refreshes in place. `LanguageSwitch`
(`src/ModManager.App/Services/LanguageSwitch.cs`) owns the order.

## Status lines

- A status line goes through `SetStatus(() => ...)`. The composer captures locals, never `this`, a field, a view-model member or a
  named control. `StatusLineFenceTests` scans every composer form and fails on those captures.
- An opaque line (a service sentence the App cannot recompose) is `ShowFixedStatus(reason); // fixed: <why>`. The new window
  drops a fixed status.
- Other setters: `SetStatusOver`, `RefreshThenSayAsync`, `RefreshThenSayFixedAsync`. `CarryStatus` is for the switch only.
  `ShowStatus(HeldText)` is private. `HeldText.Fixed(` needs a `// fixed:` reason.
- A sentence a surface keeps showing is a `HeldText`. It rides in `WindowState` and the new window recomposes it.
- A message from a keyed exception goes through `CoreTextLog.Shown`. A Core record that holds a sentence stores kind and data and
  composes when read (`LibraryFinding` is the reference).

## Subscriptions and singletons

- A singleton subscription goes through `Subscriptions`: `_hooks.Add(_hooks.Guard(...), h => X.E += h, h => X.E -= h)`.
  `ViewModelUnhookTests` holds it.
- Anything per-window that a singleton or a static holds (`App.MainWindow`, `LibraryCheckService.OperationInProgress`,
  `MoveExecutor`, the probe) is assigned by the window, never by `App.OnLaunched`.

## The order

The switch is synchronous and posted. The cultures ride an `AsyncLocal`, so the culture must be set on the thread that builds the new window, with no await between.

1. Capture the window state.
2. Apply the culture and `Loc.Reset`.
3. Release the tray.
4. Read `Bloom.Mark`.
5. Build the new window.
6. `App.SetMainWindow`.
7. Activate.
8. Retire the old window, `Bloom.DetachBefore`, close the old window.

The old window retires only after the new one activates.

## Failure

- A failed switch writes the previous language setting back and keeps the old window. Failures: a constructor throw, an `Activate`
  throw, a failed post.
- A throw after a successful `Activate` is logged, not rolled back.
- The new window reopens Settings only once its content has a `XamlRoot`. On first activation it has none, and a `ContentDialog`
  throws.
- A chip stays expanded across a switch only if it is at least as severe as the lead chip (`GameStateStrip.ExpandedFor`), the same
  as any rebuild.

## Shipped languages and WinUI's own text (L8)

- 626 ships en-US, de-DE, ru-RU and zh-Hans. `UiLanguage.Shipped`, the csproj's `ShippedUiLanguage` items and the manifest's
  `Resource` list name the same four (`ShippedLanguagesAgreeTests`), and a language ships exactly when `Strings/<tag>` exists.
- Each `ShippedUiLanguage` carries `Mui`, the folder WinUI keeps its own control text in, and `TrimWinUiLanguages` keeps
  those folders. It equals `UiLanguage.WinUiFolder(tag)`. WinUI's Simplified Chinese is `zh-CN`, not `zh-Hans`.
- WinUI's own text (a text box's context menu, the date picker) loads through Windows' MUI loader, which reads neither the .NET
  culture nor the MRT override. `LanguageApply.SetResourceLanguage` also sets the process's and the thread's preferred UI
  languages to the `Mui` folder.
- Known limit: WinUI caches its own strings the first time it loads them. After a live switch they stay in the language they first
  loaded in until 626 restarts. A fresh start is always right (measured on a Release build, 2026-12-15).

## The relaunch key

- The single-instance key is released only when 626 quits.
- Never unregister the `AppInstance` key and register it again in one process. In WinAppSDK 2.1.3 the second registration is
  invisible to other processes: `FindOrRegisterForKey` returns null, so a relaunch starts a second 626.

## How to check it

1. Close 626. The scripts refuse to run while `ModManager.App` runs.
2. Build the Debug App: `dotnet build src/ModManager.App/ModManager.App.csproj -p:Platform=x64 -p:Version=0.31.0`.
3. `pwsh scripts/smoke-language-switch.ps1 -Exe <Debug exe> -Out <new folder>`. Add `-Extended` for the Refresh, ru-RU, zh-Hans and
   Follow Windows checks. Exit 0 passes. The script backs up and restores `app-settings.json` and `games.json`, and it turns
   close-to-tray off itself through Settings before it closes the App.
4. The layout lane through the picker: `pwsh scripts/measure-layout.ps1 -Out <new folder> -SwitchFrom en-US`
   (`layout-lane.md`).

5. On a Release build, which reads neither `MMB_UI_LANGUAGE` nor the layout probe:
   `pwsh scripts/check-release-languages.ps1 -Exe <Release exe> -Out <new folder>`. It checks the picker lists the four
   languages, and per language picks it, starts fresh, and reads Settings and WinUI's context menu in it. Run it on a publish
   before a release that changes the shipped languages.

Manual only: Busy greys the picker, the chip carry on a game with two equal-severity chips, the failure arms (no fault hook),
the window does not visibly jump, and the screen reader reads each language name in its own language.
