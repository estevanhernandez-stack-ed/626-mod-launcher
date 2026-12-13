# L1 spike: how 626 sets its UI language, measured

Roadmap item L1. The question was whether the WinUI resource path (`x:Uid` + `.resw`, `ResourceLoader` in code)
switches language on both shipping builds, restart and live, and what it costs. The answer is yes on both, with four
traps, three of which would have shipped silently. The spike code was throwaway and is gone. Run on Neb, 2026-12-13,
WinAppSDK 2.1.3.

## What was built

- `Strings/en-US/Resources.resw` and `Strings/de-DE/Resources.resw`, one key each for an `x:Uid` on the Settings
  "Show tips again" button (`SpikeShowTipsAgain.Content`) and one for a code string read through
  `Microsoft.Windows.ApplicationModel.Resources.ResourceLoader` and put on the same button's UIA `HelpText`.
- `Program.Main` set `Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride` before
  `Application.Start`, from an env var or, for the packaged launch (which gets no env), a file.
- A flip switch: each Settings open set the override to the other language after `InitializeComponent`, so the next
  open shows whether a rebuilt surface follows a runtime change.
- Read back over UIA (`SettingsShowTipsAgain` Name and HelpText), never off the markup.

## Results

| Build | Startup in German | Live flip (rebuild the surface) | Override survives a relaunch |
|---|---|---|---|
| Debug, unpackaged | yes, both strings | yes, en → de → en | **no**, reads `''` next launch |
| Release publish (the Velopack payload) | yes | yes | no (same as unpackaged) |
| Store MSIX, loose-registered as `626LabsLLC.626ModLauncherSmoke` | yes | yes | **yes**, at the package level |

Live switching needs no second mechanism: change the override, rebuild the surface, and `x:Uid` and a new
`ResourceLoader` both resolve in the new language. An already-built surface keeps its old text, so L8a is "rebuild
every open surface", not a different resource path.

## The traps

1. **`x-generate` declares a language the moment one `.resw` exists.** The Store build's generated `AppxManifest.xml`
   went from `EN-US` to `EN-US` + `DE-DE` with a single German key. Shipping that tells the Store the app speaks
   German. L3 replaces `x-generate` with an explicit list (or gates the culture folders that reach the Store build)
   and a test pins it; L8 is the only item that widens the list.
2. **The packaged build's override is sticky and the WinAppSDK getter hides it.** After one German launch, a launch
   that set nothing still came up German. `Microsoft.Windows.Globalization...PrimaryLanguageOverride` read `''`;
   `Windows.Globalization...PrimaryLanguageOverride` read `de-DE`. The value lives with the package, not the process.
3. **Clearing through the WinAppSDK API crashes the packaged app.** Setting
   `Microsoft.Windows.Globalization...PrimaryLanguageOverride = ""` threw `E_INVALIDARG` from MRT Core
   (`ApplicationLanguages.cpp(46)`), unhandled in `Program.Main`, so the app never started. Clearing through
   `Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = ""` worked and stayed cleared on the next
   launch.
4. **The publish trims WinUI's own languages.** `TrimWinUiLanguages` in `ModManager.App.csproj` deletes every WinUI
   `.mui` folder except `en-us` from the publish output. A German Velopack build would show 626's strings in German
   and WinUI's built-in control text (the TextBox context menu and the like) in English. The trim keeps the shipped
   cultures from L8 on.

## What L3 builds from this

- **One language setting, stored by 626**, in `app-settings.json` (camelCase key, round-trip test), `""` meaning
  "follow Windows". The unpackaged build forgets the override every launch, so 626's own setting is the single source
  of truth on both builds.
- **Applied in `Program.Main` before `Application.Start`, every launch, branched on package identity:**
  - packaged: always write `Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride`, including `""`, so a
    stale package-level value can never outlive the setting;
  - unpackaged: write the WinAppSDK override only when the setting names a language, and never write `""`.
  - Wrapped so a throw falls back to English and logs. A language bug must never stop the app starting (trap 3 did).
- **The manifest declares only finished languages** (trap 1), with a test that reads the built manifest.
- **The trim keeps shipped cultures** (trap 4), driven by the same list as the manifest.

## The L8a estimate

The shell is built once, at `App.xaml.cs` (`new MainWindow()`), and app state lives in DI services and view-models,
not the window. Live switching is therefore "rebuild the window's content in place" plus re-raising the view-models'
computed text properties. Code-set strings in the App are ~125 literal assignments (45 of them in
`SettingsDialog.xaml.cs`), which L5 converts anyway. Keep the `M`.

## Not covered

- Simplified Chinese: fonts and line breaking (L7).
- A real Velopack install and update. The installer ships the same publish folder that was tested, so the resource
  behavior is the same; not worth touching the installed app.
- A Store-signed package from certification. The loose registration ran the build's own files with real package
  identity, the same method as the 0.27.0 packaged smoke.
