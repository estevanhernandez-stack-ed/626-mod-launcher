# L8a: switch the language live

Roadmap line: "Picking a language in Settings reloads every open surface in place, the main window, the library and any
open dialog, without a restart." Status: draft for Este's review, 2026-12-15. Follows L7 (layout measured in every
language, PR #504). L8 (declare the languages and ship) comes after, and is the only item that widens
`UiLanguage.Shipped`.

## Este's rulings, 2026-12-15

1. **Live switching comes first.** L8 then ships German, Russian and Simplified Chinese on Velopack and the Store together.
2. **Swap the window.** A switch builds a new `MainWindow` in the new language and closes the old one.
3. **Recompose held messages.** Nothing on screen stays in the old language.
4. **Fresh view models, carried state.** The new window creates its own view models, as a launch does. A small record
   carries what a person would notice losing.

## What L8a delivers

1. A **Language** setting in Settings: "Follow Windows" plus each language in the build's list, each named in its own
   language ("English", "Deutsch", "Русский", "简体中文").
2. **The switch.** Choosing a language writes it to `app-settings.json`, closes Settings, applies the language, and
   replaces the main window with one in the new language, at the same place and size and on the same view. Settings then
   reopens in the new window, scrolled to the Language row. The person sees one redraw.
3. **Recomposed messages.** The status line, the library check's notices and findings, and the tray tooltip come back
   in the new language.
4. **A lane that switches.** The L7 harness can switch through the picker and then measure, so the lane runs once per
   switch as well as once per launch.

Success: on a Debug build, a person in English picks Deutsch, and every text the en-US walks read comes back in German
with no restart. This holds for the main window, the library and Settings. The status line written before the switch now
reads in German. One process, one tray icon, one instance key. The layout lane reports the same results after a switch as
after a launch in that language. Switching back to English gives text walks byte-identical to a fresh English launch,
except the status line.

## The picker (Settings)

- A `ComboBox` in Settings' appearance group, `x:Uid` and `AutomationId` `SettingsLanguage`, in the backdrop picker's
  pattern (seed guard, `Tag` per item).
- The items:
  - **Follow Windows** (`Settings_LanguageFollowWindows`, keyed and translated). Its tag is empty, and it writes `null`.
  - One item per language in the list. Each is named in its own language and stays the same in every table. These names
    are data in `UiLanguage` (`UiLanguage.NativeName(tag)`), marked `// not-prose`, not table keys. A person who cannot
    read the current language can still find their own.
- **The list.**
  - Release: `UiLanguage.Shipped`.
  - Debug: every culture that has an App table under `Strings/`, so L8a can be tested before L8 widens `Shipped`.
  - With one language in the list (Release until L8), the picker is hidden. A one-item picker is noise.
- **Busy.** While `MainViewModel.IsBusy` is true, the picker is disabled. A line under it says why
  (`Settings_LanguageBusy`, keyed). A dialog or a long operation that is awaiting a delegate captured window 1's
  `XamlRoot`, so a swap mid-operation would strand it.
- **The write.** `AppSettingsService.SetLanguage(string?)` writes the `language` key through `AppSettingsFile.WriteKey`,
  in the pattern of `SetCloseToTray`. `null` means follow Windows. The key's camelCase round-trip is already covered
  (`AppSettingsFileTests`).

## The switch (App)

Settings never swaps the window itself: one `ContentDialog` per `XamlRoot` governs the app. It uses the existing
flag-then-Hide hand-off. Settings sets `LanguageChangeRequested` and calls `Hide()`. `ShowSettingsAsync` sees the flag
after `ShowAsync()` returns, when no dialog is open on window 1. It then posts `LanguageSwitch.Run(oldWindow, setting, previousSetting)`
through the DispatcherQueue (synchronous, no await), which runs in this order:

1. **Capture.** `oldWindow.CaptureState()` runs first, because it only reads, and returns a `WindowState` record:
   - Bounds: `AppWindow` position and size, and the presenter state (maximized or not).
   - The view: `Library`, `Game`, or `Updates`. The Nexus catalog falls back to `Game`: it is built fresh on each open.
   - Search and filters: `ModFilterText`, and the library's `SearchText`, `SourceFilter`, `TierFilter` and `BanRiskOnly`.
   - Loadout: `ActiveMode`, `IsLoadOrderMode`, and the grouping as an id (below).
   - The expanded chip id and the dismissed chip ids.
   - `_suppressOwnedToggleWarning`.
   - The status line, as a `HeldText` (below).

   The active game needs no carrying: it is in the registry, and `LoadAsync` reads it.
2. **Resolve and apply.** `UiLanguage.Resolve(setting, Windows languages, list)`, then `UiLanguage.Apply(tag)` on the UI
   thread, then `SetResourceLanguage(tag)`: the same two halves `Program.ApplyLanguage` runs, moved to one shared method
   that both call. Then `Loc.Reset()` drops the cached `ResourceLoader`, so the next `Loc` call builds one in the new
   language. L1 proved that a new `ResourceLoader` and a new element's `x:Uid` resolve in the changed override, packaged
   and unpackaged.
3. **Release the tray.** `oldWindow.ReleaseTray()` sets `_swapping`, so `AppWindow.Closing` does not cancel and hide,
   and disposes the tray icon, so window 2 can put up its own. The instance key stays with the process, which is the same
   across the swap: WinAppSDK 2.1.3 never lets a process that unregistered the key register it again where another
   launch finds it (measured in Task 11). The key is released only when the process quits. Steps 2 and 3 and the build
   share one rollback.
4. **Build the new window.** `new MainWindow(state)`:
   - The constructor applies the bounds before `Activate()`, so the window does not jump.
   - It applies the avatar icon as well as the bundled one: today only Settings' close applies the avatar, a latent bug the
     swap would expose.
   - With a `WindowState`, `OnFirstActivated` takes a light attach path. It skips the once-only startup: the interrupted
     clear and restore dialogs, `RecoverInterruptedMoves`, and the Nexus legacy-key dialog. It runs `LoadAsync`, then
     restores the view, filters, loadout, chips and status line.
5. **Repoint the statics.**
   - `App.MainWindow` points at the new window.
   - The `AppInstance.Activated` handler reads `App.MainWindow` instead of the captured `shell`.
   - `LibraryCheckService.OperationInProgress` and `MoveExecutor` are assigned per window, from a method the constructor
     calls, not from `App.OnLaunched`.
   - The Debug layout probe re-attaches to the new window.
6. **Activate the new window, then retire and close the old one.** WinUI exits when the last window closes, so the order
   is fixed. The old window retires only after the new one activates, so a failed `Activate` can still hand back a whole
   old window. `oldWindow.Retire()`:
   - Unhooks every subscription it made on a singleton: `BackdropChanged`, `CloseToTrayChanged`, `RegistryChanged`, and
     the library view model's events, and disposes both view models.
   - Closes open popups and stops x:Bind tracking (`Bindings.StopTracking()`).

   Then `Bloom.DetachBefore(mark)` drops its `Bloom` visuals from the restyle list, and `CloseForSwap` closes it. The old
   window's `Closed` skips `ReleaseInstanceKey` when `_swapping` is set: the process keeps the key.
7. **Reopen Settings** on the new window. A new optional argument scrolls it to `SettingsLanguage` (`BringIntoView`) and
   focuses the picker.

If any step from 2 up to and including the new window's `Activate` throws, the switch logs it
(`AppDiagnostics.Log("language", e)`) and rolls back: the old window stays the main window, in the old language, with
its tray, and the old setting is written back. After a successful `Activate`, the new window is up and the switch is
done: a throw in `old.Retire`, `Bloom.DetachBefore` or `old.CloseForSwap` is logged, not rolled back. A language that breaks
the window build must not break every later launch, so a failed switch never leaves it on disk (controller ruling,
Task 11 review I1). A language bug never closes the app: the L1 trap 3 lesson.

### View models dispose

`MainViewModel` and `LibraryViewModel` stay `AddTransient`, and both become `IDisposable`. `Dispose` unhooks what each
subscribed on a singleton:
- `MainViewModel`: `_hints.Changed`, `_patchDay.RestorePointSettled` and `appSettings.ThemeSavedElsewhere`.
- `LibraryViewModel`: `_hints.Changed` and `_check.Changed`.

A disposed view model ignores late callbacks. A test per view model proves that after `Dispose`, raising each service
event changes nothing.

### Grouping gets an id

`GroupMode` is a translated string used as identity (`MainViewModel.cs:1490`, `:1500`). After any language change it
would match nothing. It becomes an enum (`ModGrouping.Category | Class | None`), with the label read from the table when
shown. The ComboBox binds to items that carry both. This is a bug fix in its own right, and the `WindowState` record
carries the id.

## Held messages

A held message is a sentence composed once and kept. Rows, chips, section headers, the library's Patch Day lines and every
computed property are not held: the new window rebuilds them in the new language. The held ones are:

| Held message | Where | How it recomposes |
|---|---|---|
| Status line | `MainViewModel.StatusText`, 172 sets | `HeldText` |
| Library check message and undo message | `LibraryViewModel._checkMessage`, `_checkUndoMessage` | `HeldText` |
| Library check findings | `LibraryFinding.Problem` / `Fix` in the singleton `LibraryCheckService.LatestResult` | Kind and data, composed when read |
| Tray tooltip | `TrayIcon` constructor | rebuilt with the new window |

**`HeldText`** (App): a record holding a `Func<string>` that composes the message, plus the last text it produced.
- A status set becomes `SetStatus(() => Loc.Format("Key", arg))` instead of `StatusText = Loc.Format(...)`.
- An error status captures its exception: `() => ErrorRemedy.Describe(e)`.
- A Core composition captures its inputs: `() => BulkSnapshot.Reassurance(...)`.
- `Recompose()` calls the function again under the current culture.

The two sites that read the old status back (`:1908`, `:4083`) compose from the previous `HeldText`'s function, not its
text. The function captures values, not the view model, so the carried function works after the old view model is
disposed. A test per kind of site (table, error, Core composition, read-back) proves the recompose under `PseudoTable`.
The 172 sites are a mechanical conversion. `AppProseFenceTests` and fence 9 still hold every key.

**`LibraryFinding`** (Core) follows core-text's rule: store the kind and data, compose when shown. `Problem` and `Fix`
become properties composed from a stored key and arguments (`StoredText`, in memory). They are not strings fixed at the
pass. `LibraryCheckNotice.Sentence` follows. A Core test proves a finding made under one culture reads in another.

## Testing

- **Core:**
  - `UiLanguage.NativeName` for every listed culture.
  - The Debug list reads the cultures from the table folders.
  - `LibraryFinding` recomposes across cultures.
  - `ModGrouping` labels per culture.
  - `WindowState` is in memory only, never written to disk, so it needs no JSON test.
- **App (headless where possible, as today):**
  - `HeldText` recomposes for each site kind.
  - Each view model's `Dispose` unhooks.
  - `SetLanguage` round-trips the key.
  - Fence 7 and the per-surface done-test cover the new picker keys.
- **Live (Debug x64, `-p:Version=0.31.0`), by UIA:**
  - Switch en-US to de-DE to en-US through `SettingsLanguage`.
  - The main window, the library and the reopened Settings read in the new language.
  - The status line written before the switch is in the new language.
  - One `ModManager.App` process and one tray icon, before and after.
  - With close-to-tray on, a second launch still finds the running instance after a switch.
  - Bounds kept.
- **The lane:** `measure-layout.ps1 -SwitchFrom en-US` launches in English, switches to each culture through the picker,
  and measures. Its reports must match the launch-per-culture run. The en-US walk after switching back is byte-identical
  to a fresh launch's, except the status line.
- New keys (`Settings_Language*`) carry their de-DE, ru-RU and zh-Hans translations in the same PR, through the L6
  pipeline with an independent verdict (fences 3 and 8).

## Not in L8a

- Widening `UiLanguage.Shipped`, the manifest, the publish trim, the Store listing: L8.
- Restoring scroll position: no surface tracks it today. The new window opens at the top. A later nicety if anyone
  notices.
- The agent tool: it stays English (ruling D, 2026-12-13).
- Message boxes Windows draws (file pickers): they follow Windows, not 626.

## Risks

- **A handler missed in Retire.** It keeps window 1 alive, or spawns a second tray icon (`CloseToTrayChanged`). The live
  test toggles close-to-tray after a switch and counts tray icons.
- **A cached culture on a worker thread.** Code on the thread pool reads the process default culture, which `Apply` sets.
  A thread that set its own culture keeps it. The live test runs a Refresh after a switch and reads its status line.
- **An await in flight.** The busy gate keeps the swap from starting while 626 works. A swap requested while busy is not
  queued; the picker is simply disabled.
