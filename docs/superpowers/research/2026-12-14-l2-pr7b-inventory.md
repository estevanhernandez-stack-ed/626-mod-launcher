# L2 PR 7b inventory: launch

Source: scanner replica (a line-for-line Python port of `CoreProseScanner`: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the eight 7b files plus `ReforgedLaunch.cs` and `Stores/MicrosoftStoreArt.cs`. 40 counted segments in the spec's scope, and every file matches `core-prose-baseline.txt` exactly (LaunchOptions 13, LaunchVerification 8, HomePlay 6, LaunchScan 4, LaunchTargetPicker 4, LaunchStatus 1, LongOperationSlot 2, Stores/MicrosoftStoreInstall 2). `ReforgedLaunch.cs` scans to its baseline 1 and `Stores/MicrosoftStoreArt.cs` to its baseline 1. No mismatch. A second pass for literals the fence cannot see is in *Hand-convert list*.

Class: UI = a person reads it in the App; AGENT = the MCP tool returns it (`+A` = the agent also reads it); LOG = thrown or logged but never read by a person; INTERNAL = matcher, token, identity, format string, fence false positive (gets a `// not-prose` marker); PERSISTED = written to disk; CATALOG = data in a catalog record (names, descriptions).
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing. A test that compares a function to itself is UNPINNED for the English and is marked SELF.

A segment is a regex capture, not a sentence. One sentence spread over `+`-joined lines is several segments (LaunchOptions 60-64 is one paragraph, five segments). A ternary inside an interpolation hole hides its arms from the fence: LaunchStatus 10 counts once and its `"without"` / `"with"` arms count zero, LaunchVerification 125 counts once and `"its loader"` / `$"all {ran} loaders"` count zero. The source has em-dash characters (shown as `-` here).

Abbreviations. MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, LVM `src/ModManager.App/ViewModels/LibraryViewModel.cs`, MW `src/ModManager.App/MainWindow.xaml.cs`, LV `src/ModManager.App/Services/LaunchVerifier.cs`, LC `src/ModManager.Core/LibraryCheck/LibraryChecker.cs`, OBH `src/ModManager.Core/RestorePoints/OffBoardingHydrator.cs`, GWT `src/ModManager.Mcp/Tools/GameWriteTools.cs`, IT `src/ModManager.Mcp/Tools/IntakeTools.cs`. Tests under `tests/ModManager.Tests/`: LOT LaunchOptionsTests, AC8 Ac8LaunchTests, LVT LaunchVerificationTests, LVFT LaunchVerificationForcedTests, LST LaunchStatusTests, LOST LongOperationSlotTests, HPT HomePlayTests, LTPT LaunchTargetPickerTests, GPAT Stores/GamePassAddTests, LCFT LibraryCheck/LibraryCheckFindTests.

## How text reaches a person on this surface (read this first)

Three routes, and none of them is a thrown exception. **7b has no Core `throw` carrying a sentence**, so there is no keyed stand-in, no `ICoreText` retrofit and no `Assert.Throws` to move to `ThrowsAny`.

- **The status line.** `LaunchStatus.Launched` (MVM:2712, 2744), `LaunchVerification.Summarize` (LV:60, then `KnownGood.Explain` appends what changed, MVM:2781, then `StatusText` at MVM:2799) and `LongOperationSlot.RefusalMessage` (MVM:357, `AnswerStatus`). Plain strings composed at the call, shown once, never stored. The keyed form is `CoreText.Format` / `Plural` at the same site.
- **The Launch options dialog.** `LaunchOption.Title` and `.Detail` render as a card heading and body (MW:1821-1822). The dialog title, "Play this", "Copy" and the Steam instruction are App literals (L3). `LaunchOptions.Catalog` is a `switch` expression that builds fresh arrays on every call, so a `CoreText` read there is not frozen: it resolves at call time.
- **`LaunchTarget.Label`: data first, display second.** Every label Core writes (`LaunchScan`, `MicrosoftStoreInstall.LaunchLabel`, `LaunchOption.Title` through `LaunchScan:49`) lands in `GameEntry.LaunchTargets`, which is **persisted** in games.json, in each restore point's manifest (`RestorePointManifest.cs:52`), and inside the library check's skip **fingerprint** (LC:125, written to library-check.json). It is **compared by value**: `LC.SameTargets` (LC:129-133) decides whether the `LaunchStale` finding fires, and MVM:2566-2567 picks the mechanism name by `label.Contains("Seamless")` / `Contains("Mod Engine")`. The agent writes it too (`register_game` GWT:131, redetect IT:143) under `McpCulture.Pin`, and returns it (GWT:158, IT:245). The App deliberately does **not** show it on the Play button or the launch menu (MVM:2536-2579 builds "Play modded (Seamless Co-op)" / "Launch via Steam" from Kind and mechanism instead). It reaches a person in exactly three places: spliced into `LaunchStatus.Launched` (MVM:2744), as the launch-menu fallback when no mechanism name comes out (MVM:2578), and in the off-boarding sheet (`OBH:146`, read back from a restore point a previous build wrote). So a localized label would make the library check re-offer "a different way to launch" every time the UI language changes, would expire every skip, and would disagree with what the agent wrote.

Agent reach (`src/ModManager.Mcp` grep for LaunchOptions, LaunchVerification, LaunchStatus, HomePlay, LongOperationSlot, LaunchTargetPicker, MicrosoftStoreInstall, ReforgedLaunch: **no hits**). The agent has no launch tool. It reaches 7b through one door: `LaunchScan.Detect`, via `GameRegistration.Add` (`register_game`, GWT:131) and `GameRegistration.Redetect` (IT:143), whose target labels it both **persists** to games.json and **returns** as `launchTargets[].label`. Nothing in 7b is written to the agent audit or the error log.

## LaunchOptions.cs (13: UI 10, INTERNAL 3)

Display: MW:1821 (Title, card heading), MW:1822 (Detail, card body), in the Launch options dialog only. The Elden Ring option is `AntiCheatToggle`, filtered out of the Store SKU by `For` (lines 37-47), so it is seen only in the GitHub (FULL) build; tests build FULL (`ModManager.Core.csproj:9-14`). AC8's `Title` is **also a persisted label**: `LaunchScan:49` (`new LaunchTarget(opt.Title, ...)`) and MVM:3020 (`RunInternalOption`). `LaunchOption` is constructed only in this file (grep: 2 sites, none in tests). Not agent-visible except AC8's Title as a label via `register_game`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 21 | needs a launch option | INTERNAL | no | **fence false positive**: a quoted phrase inside a trailing `//` comment on a code line (`public bool Recommended { get; init; } // surface a "needs a launch option" highlight`). The scanner only skips lines that *start* with `//`. Reword the comment with single quotes (comment-only edit) rather than add a second trailing comment | n/a | none |
| 59 | Online vs offline mode (anti-cheat) | UI | no | Elden Ring title, FULL only. Whole, one key | UNPINNED | MW:1821 |
| 60-64 | EasyAntiCheat blocks file-based Elden Ring mods. The trade: anti-cheat ON means official online multiplayer works but mods don't load; anti-cheat OFF means Play launches in offline mode with mods loaded. Seamless Co-op is its own path - it ships a bypass and runs its own multiplayer, so Seamless works either way. Fully reversible. | UI | no | five segments, one paragraph, em-dash, trailing spaces inside segments (the join is in the literal, so the key holds the whole paragraph). Product names (EasyAntiCheat, Elden Ring, Seamless Co-op) stay inside the key. Names the App's **Play** button by its English label (L3 coupling, as 7a's "Re-detect") | PARTIAL LOT:20 (`Contains("online", OrdinalIgnoreCase)`) | MW:1822 |
| 82 | Play modded (offline, no anti-cheat) | UI + PERSISTED +A | no | AC8 title. **Doubles as a launch-target label** (LaunchScan:49 -> games.json, restore points, LC fingerprint; `register_game` returns it). Must stay byte-identical on disk or every AC8 entry raises `LaunchStale` (LC:117). See ruling 2 | UNPINNED (AC8:18-26 asserts Exe/Args/Env, not Title) | MW:1821; status line via MVM:3020 -> 2744 |
| 83-85 | Starts ACE COMBAT 8 directly, offline, so UE4SS mods load. EasyAntiCheat doesn't run, so stay out of online modes while modded. Play vanilla sets the mod loader aside and starts the game through Steam with anti-cheat, for online play. | UI | no | three segments, one paragraph. Names the App's **Play vanilla** item (L3 coupling) | PARTIAL AC8:26 (`Contains("offline", OrdinalIgnoreCase)`) | MW:1822 |
| 88 | `@"Game\Binaries\Win64\AceCombat8.exe"` | INTERNAL | no | a relative path; the fence reads `\B`, `\W`, `\A` as escapes and sees words. Marker | PINNED AC8:20 (as data) | none |
| 90 | `@"Game\Binaries\Win64"` | INTERNAL | no | same | PINNED AC8:22 | none |

Keys: 4 (two titles, two details), with AC8's label split off (ruling 2). No plural, no holes.

## LaunchVerification.cs (8: UI 7, debug-UI 1)

Display: `LoaderOutcome.Detail` -> `Summarize` (line 121 joins the failed Details) -> LV:60 -> MVM:2767 -> `KnownGood.Explain` (MVM:2781, appends `Describe()`) -> `StatusText` (MVM:2799). `Detail` of a Ran or Unknown outcome is never shown (Summarize prints only DidNotRun details; a full Ran set prints the line 125 summary). `LoaderOutcome` is not persisted (`KnownGood.Save` stores mods and dates, not outcomes; `ShouldStamp` reads `Verdict` only). `Name` comes from the App (LV:132 `presence.Dep.Name`, LV:149 a loader identity label or a file name): product names, data. Not agent-visible. Pure statics, no table.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 73 | This loader | UI | no | fallback **noun phrase** for a blank `Name`, then spliced into lines 80-99 as `{name}` and stored in `LoaderOutcome.Name`. The App never passes a blank name (LV:132, 149), so it is unreachable in practice. 7a precedent: `RegistrationRepair_NotSet` passed as an arg (L6 note). See ruling 4 | UNPINNED | status line (unreachable) |
| 80 | {name} is loaded in the game ({hit}). | UI (never shown: Ran detail) | no | whole; `hit` is a file name | PARTIAL LVT:28 | not shown today |
| 86 | {name} wrote its log during this launch. | UI (never shown: Ran detail) | no | whole | PARTIAL LVT:45 | not shown today |
| 90 | {name} did not load - the last time it ran was {written.ToLocalTime():d MMMM}. | UI | no | whole, em-dash. **Date formatted in the hole with `CurrentCulture` and "d MMMM"**, where every sibling date (KnownGood:34, 132; GameStateStrip:360; BrokenModLogs:92) pre-formats invariant "MMM d" under ruling C. Convert by passing the pre-formatted string as `{1}` (ruling C), not a `{1:d MMMM}` format item in the resx | PARTIAL LVT:68-69 (`Contains("did not load")`, `Contains("August")`) | MVM:2799 |
| 96 | {name} did not load - it is not among the files the game has open. | UI | no | whole, em-dash | PARTIAL LVT:80 | MVM:2799 |
| 99 | Whether {name} loaded could not be determined. | UI (never shown: Unknown detail) | no | whole | PARTIAL LVT:91 | not shown today |
| 110 | {o.Name} did not load (forced by a debug test switch). | UI, DEBUG builds only | no | the App calls `Forced` only under `#if DEBUG` (LV:55-59); Release and Store never reach it, `check-store-seal.ps1` guards the variable name. Smoke-test text read by the person running a smoke. See ruling 5 | PARTIAL LVFT:22 (`Contains("forced")`) | MVM:2799 (debug) |
| 125 | {gameName} started, and {(ran == 1 ? "its loader" : $"all {ran} loaders")} loaded. | UI | no | **a ternary noun phrase spliced mid-sentence**. Whole-sentence branches: `..._OneLoaded` ("{0} started, and its loader loaded.") and a plural family `..._AllLoaded` ("{1} started, and all {0} loaders loaded.", count first) for `ran >= 2`. A plural family alone is wrong here: in a language whose "one" category covers 21, "its loader" would print for 21 loaders. See ruling 3. `gameName` is the App's `ctx.Game.GameName ?? "The game"` (LV:60, App literal fallback, L3) | PINNED LVT:130 (whole, `ran == 2`); `ran == 1` UNPINNED | MVM:2799 |

Line 121 `$"{gameName} started. "` is invisible to the fence (one word) and is a whole sentence: key it (`LaunchVerification_Started`, "{0} started.") and join the Details with `" "` in code, as now. Keys: 9 names, 10 resx entries (ThisLoader, Loaded, WroteLog, StaleLog, NotAmongOpen, Unknown, Started, OneLoaded, AllLoaded_one/_other), or 9 if ruling 5 marks line 110.

## HomePlay.cs (6: INTERNAL 6)

`HomePlayVerdict.Reason` is **read nowhere**: LVM:810-817 reads `Kind` and `Target` only, and `HomePlayTests` never asserts `Reason` (grep: no hit). It is a diagnostic string on a record nobody prints. LVM:836 adds its own App literal `"couldn't check the launch"` for the same unread field. Not persisted, not agent-visible.

| line | literal | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 31 | it needs its own launcher | INTERNAL | no | unread reason. Marker | UNPINNED | none |
| 36 | there's no way to start it without a mod launcher | INTERNAL | no | same | UNPINNED | none |
| 37 | no launch targets | INTERNAL | no | same | UNPINNED | none |
| 40 | Steam needs to start first | INTERNAL | no | same | UNPINNED | none |
| 45 | a save from another mode could be copied over | INTERNAL | no | same | UNPINNED | none |
| 47 | plain launch | INTERNAL | no | same | UNPINNED | none |

Marker text: `// not-prose: HomePlayVerdict.Reason is a diagnostic no surface reads`. Deleting `Reason` would be cleaner but changes a public record and an App call site (LVM:836), a refactor outside L2 (ruling 6).

## LaunchScan.cs (4: PERSISTED +A 3, INTERNAL 1)

All four are launch-target data written to `GameEntry.LaunchTargets` by `GameRegistration.Detect` (GameRegistration.cs:19), `Redetected`, the library check's `StoreMismatch` and `LaunchStale` proposals (LC:75-76, 112), and the agent's `register_game` / redetect. See *How text reaches a person*.

| line | literal | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 35 | Play with mods (Mod Engine 2) | PERSISTED +A | no | label; matched by `Contains("Mod Engine")` at MVM:2567. Marker | UNPINNED | status line (MVM:2744), menu fallback (MVM:2578), off-boarding sheet (OBH:146) |
| 62 | Play (Seamless Co-op) | PERSISTED +A | no | label; matched by `Contains("Seamless")` at MVM:2566; quoted verbatim by an App literal (MW:1784). Marker | UNPINNED (tests use it as fixture data: HPT:14, LTPT:13, OffBoardingHydratorTests:71 `Contains("Launch with: Play (Seamless Co-op)")` on a hand-built target) | same |
| 78 | Play vanilla (Steam) | PERSISTED +A | no | label. MVM:2539 calls it "legacy" and steps around it. Marker | UNPINNED | same |
| 78 | steam://rungameid/{steamAppId} | INTERNAL | no | URI; the fence sees `steam` and `rungameid`. Marker | UNPINNED | none |

## LaunchTargetPicker.cs (4: UI 3, INTERNAL 1)

`Pick` synthesizes a target when the game has no Steam target registered. These labels are **not persisted** (the picked target is launched, never saved), but they are the same field as the persisted ones, read by the same `LaunchStatus.Launched` splice (MVM:2744 via `EffectiveLaunchTarget`) and by `LaunchMechanismLabel`'s Contains tests. Not agent-visible.

| line | literal | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 47 | Play vanilla | UI (label) | no | target label for a `LaunchUrl`-only game. Marker with the persisted ones (ruling 1) | UNPINNED | status line (MVM:2744) |
| 52 | Play vanilla (Steam) | UI (label) | no | same text as LaunchScan:78 | UNPINNED | same |
| 52 | steam://rungameid/{game.SteamAppId} | INTERNAL | no | URI. Marker | UNPINNED | none |
| 58 | Play vanilla | UI (label) | no | target label for a `LaunchExe` game | UNPINNED | same |

## LaunchStatus.cs (1: UI 1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 10 | Launched {gameName} {(mode == Vanilla ? "without" : "with")} mods{how}. | UI | no | **two splices**: a ternary of bare words (`"without"` / `"with"`, invisible to the fence) and an optional tail `", through {targetLabel.Trim()}"` (line 9, invisible: one word after hole removal). Four whole-sentence keys: `LaunchStatus_LaunchedWithMods`, `..._LaunchedWithoutMods`, `..._LaunchedWithModsThrough`, `..._LaunchedWithoutModsThrough`. The `{1}` in the Through pair is the target **label**, English data (ruling 1), so a localized sentence carries an English label (L6 note, and see bug list: the label is the wrong thing to splice anyway) | PINNED LST:13, 18, 24-25 (three of four branches whole; without-mods with no label UNPINNED). Note LST passes mechanism names ("Seamless Co-op", "Steam") where the App passes the target label | MVM:2712, 2744 |

Keys: 4.

## LongOperationSlot.cs (2: UI 2)

Display: `RefusalMessage` -> MVM:357 `AnswerStatus`. `HolderName` is set from App literals (`"Getting details"` MVM:3517, `"Identify"` MVM:3752, `"Finding existing mods"` MVM:4031), so the sentence splices an App string (L3) in as `{0}`. Not persisted, not agent-visible.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 24 | `private const string Unnamed = "Another operation"` | UI | no | a **noun phrase** spliced as the subject of line 40, and a `const` (cannot read the table). Becomes its own whole sentence: `LongOperation_AnotherRunning` = "Another operation is already running - let it finish, or press Stop." The const goes. Unreachable from the App (all three callers pass a name) | UNPINNED | MVM:357 (unreachable) |
| 40 | {(HolderName.Length == 0 ? Unnamed : HolderName)} is already running - let it finish, or press Stop. | UI | no | whole, em-dash; names the App's **Stop** button (L3 coupling). Key `LongOperation_Running` with `{0}` = holder | PARTIAL LOST:42, 64 (`Contains("Getting details")`), LOST:43 negative, LOST:51 `Equal("")` when free | MVM:357 |

Keys: 2.

## Stores/MicrosoftStoreInstall.cs (2: PERSISTED +A 1, INTERNAL 1)

| line | literal | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 17 | `public const string LaunchLabel = "Play (Xbox app)"` | PERSISTED +A | no | launch-target label (LaunchScan:74), so it rides the library check's quiet `StoreMismatch` fix (LC:75) and its fingerprint. A `const`. Marker | PINNED GPAT:116, LCFT:99 (whole, as data) | status line, menu fallback |
| 28 | `$@"shell:AppsFolder\{PackageFamilyName}!{AppId}"` | INTERNAL | no | URI. Marker | UNPINNED as text (GamePass tests read `LaunchUri`) | none |

## ReforgedLaunch.cs (1: INTERNAL 1): recommend it joins 7b

| line | literal | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 25 | `@"^\s*(seamless_extension\|extension)\s*=\s*""([^""]*)"""` | INTERNAL | no | a TOML-key regex; the fence splits the verbatim `""` escapes and counts the first piece. Marker | ReforgedLaunchTests (behavior) | none |

It is a launch file (`LaunchTargetPicker.IsModLauncher` calls it, line 70) and costs one marker, so 7b takes the file to zero. `Stores/MicrosoftStoreArt.cs:68` (a Microsoft catalog URL) is the same shape one folder over: optional in 7b, otherwise the PR 8 sweep.

## Hand-convert list (invisible to the fence)

| file:line | literal | why the fence misses it | action |
|---|---|---|---|
| LaunchStatus.cs:10 | `"without"`, `"with"` | one word each, inside a ternary hole | into the four whole-sentence keys |
| LaunchStatus.cs:9 | `$", through {targetLabel.Trim()}"` | one word after hole removal | into the two `...Through` keys |
| LaunchVerification.cs:121 | `$"{gameName} started. "` | one word | key `LaunchVerification_Started`; trailing space goes (join with `" "` in code) |
| LaunchVerification.cs:125 | `"its loader"`, `$"all {ran} loaders"` | inside a ternary hole | into `..._OneLoaded` and the `..._AllLoaded` plural family |
| LaunchVerification.cs:109 | `"didnotrun"` | one word | env-var token compared in code: INTERNAL, never keyed |
| LaunchOptions.cs:56, 79, 67-69, 89, 91 | app ids, `start_protected_game.exe`, `eldenring.exe`, `Game`, `-SaveToUserDir`, `SteamAppId`, `SteamGameId` | tokens | identity, never keyed |
| LaunchScan.cs:31, 93, 97, 103, 108-110 | `"er"`, `config_*.toml`, `config_eldenring.toml`, Seamless exe names, `"seamless"`, `"launch"`, `".exe"` | tokens | matchers and file names: INTERNAL |
| LaunchScan.cs:35, 49, 62, 74, 78; LaunchTargetPicker.cs:47-58 | `"exe"`, `"steam"`, `"url"` | one word | `LaunchTarget.Kind` tokens, persisted and compared: INTERNAL |
| LaunchTargetPicker.cs:48, 35 | `"steam://"`, `"ersc_launcher"` | tokens | matchers |
| MicrosoftStoreInstall.cs:16, 19, 33, 50-57 | `"xbox"`, `MicrosoftGame.config`, `"Content"`, XML names | tokens | `StoreSource` is persisted (`GameEntry.StoreSource`) and compared: INTERNAL |
| LongOperationSlot.cs:30, 41, 59 | `""` | empty | the "nothing to refuse" answer, pinned LOST:51 |

App literals in the same flows, outside the Core fence (L3): LV:60 `"The game"` (fed into `Summarize`), LVM:836 `"couldn't check the launch"`, MVM:2547-2551 and 2575-2578 (Play button and menu wording built around the label), MVM:2703, 2709, 2733-2735 (no-target, Steam waits), MVM:3517/3752/4031 (long-op holder names), MW:1200-1235 (launch menu items, ids `LaunchMenuPlayVanilla`, `LaunchMenuPlayModded`, `LaunchMenuBringModsBack`, `LaunchMenuTarget.<key>`; the target ids are keyed off Kind and file name, never the label, so 7b cannot move them), MW:1269-1274, MW:1784, MW:1802-1842.

## Plan inputs

### 1. Recommended 7b scope and counts

Files: the eight in the spec plus `ReforgedLaunch.cs`: **41 segments**, matching the baseline (40 + 1). **20 conversion segments** and **21 markers** (one of them a comment reword):
- Conversions (segments): LaunchOptions 10 (4 keys), LaunchVerification 7 (lines 73, 80, 86, 90, 96, 99, 125; 9 key names, 10 resx entries with the hand-converted line 121), LaunchStatus 1 (4 keys), LongOperationSlot 2 (2 keys). Line 110 adds one segment and one key if ruling 5 keys it.
- Markers: LaunchOptions 3 (comment reword at 21, paths at 88 and 90), HomePlay 6, LaunchScan 4, LaunchTargetPicker 4, MicrosoftStoreInstall 2, LaunchVerification 1 (line 110, per ruling 5), ReforgedLaunch 1.
- About **19 new keys** (20 resx entries). Smaller than 7a's ~37 and with no exceptions at all. **One PR.** No split recommended; if one were wanted, the seam is display path (status line: LaunchStatus, LaunchVerification, LongOperationSlot; versus the Launch options dialog plus every marker), never through `LaunchOptions` and `LaunchScan`, since AC8's Title crosses them.

### 2. English pins needed before anything moves

Write one `Pr7bEnglishPinsTests` (whole strings, invariant culture), then a `LaunchReadsTheTableTests` under `PseudoTable`, branch by branch:
- **LaunchOptions:** all four texts whole: Elden Ring Title and Detail (FULL, which tests are), AC8 Title and Detail. Today only two case-insensitive one-word Contains.
- **Labels stay English (the load-bearing pin):** `LaunchScan.Detect` on a fixture folder (ME2 + Seamless + Steam id, and the AC8 exe) returns `Play with mods (Mod Engine 2)`, `Play (Seamless Co-op)`, `Play vanilla (Steam)`, `Play modded (offline, no anti-cheat)`, **under `PseudoTable` too**; `LaunchTargetPicker.Pick` labels `Play vanilla` / `Play vanilla (Steam)` likewise. Then: a game registered under the invariant culture, re-checked with `PseudoTable` on, raises **no** `LaunchStale` finding and keeps a skip's fingerprint (LC:117, 125). `Play (Xbox app)` is already PINNED (GPAT:116, LCFT:99).
- **LaunchVerification:** each Detail whole with a fixed stale date (pins the "d MMMM" output under invariant, so the ruling C move to a pre-formatted arg is a visible, decided change, not a silent one), the blank-name branch, `Summarize` with one failed loader whole (head plus Detail), `ran == 1` whole (`"... started, and its loader loaded."`), `ran == 2` (already PINNED LVT:130), and `ran == 21` English (`"all 21 loaders"`). `Forced` whole if keyed.
- **LaunchStatus:** the fourth branch (`without mods.` with no label). The other three are PINNED.
- **LongOperationSlot:** both refusals whole (named, unnamed).
- **Agent side:** `register_game` and redetect `launchTargets[].label` English with the table in place (the `SharedSurfacesStayEnglishForTheAgentTests` model). This holds by construction once labels are markers; the pin stops a later PR keying them.
- **No ledger lines for markers.** Every converted literal gets its `conversion-ledger.txt` line; the `..._OneLoaded` sentence has no `{0}`, so if the plan folds it into a plural family it cannot be ledgered and needs both forms pinned (core-text rule).

### 3. Riskiest conversions

1. **`LaunchTarget.Label` looks like copy and is data.** Persisted (games.json, restore-point manifests, the library-check skip fingerprint), compared (LC:129-133 `SameTargets`, MVM:2566-2567 `Contains`), written by the agent in English. Keying any label makes `LaunchStale` fire on every language change, expires skips, and splits App and agent. Every label literal is a marker, including the picker's non-persisted ones, so the field has one rule.
2. **`LaunchOption.Title` is a dialog heading and, for AC8, a persisted label** (LaunchScan:49, MVM:3020). Keying it without a split changes the AC8 label on disk. Split: an English, marked target label for `LaunchScan` (a `TargetLabel` init property or a const beside the catalog entry), and `Title` keyed for the dialog. Byte output on disk unchanged. `LaunchOption` is built only in this file.
3. **Ternaries that splice words and noun phrases:** LaunchStatus (`with`/`without` plus an optional `through` tail: four keys), Summarize line 125 (`its loader` / `all N loaders`: a branch key plus a plural family), LongOperationSlot `Unnamed` (a const noun phrase as a subject: its own sentence), LaunchVerification `This loader` (a fallback subject in five sentences). All invisible or half-visible to the fence; each needs the hand-convert list.
4. **The date in LaunchVerification:90** is the one `CurrentCulture` date left on a launch surface, in a different pattern ("d MMMM") from its siblings ("MMM d", invariant, ruling C). Converting it to a resx format item would bake the culture-dependence in; pass the pre-formatted string.
5. **Matched strings (tests only, apart from the labels).** LVT:28, 45, 68-69, 80, 91, 116-118; LVFT:22; LOT:20; AC8:26; LOST:42-43, 64; LST:13-25. All fragments except LST and LVT:130. Pins first.
6. **Store SKU.** The Elden Ring option is filtered out of the Store build (`#if !FULL`), but its keys are read inside `Catalog`, which compiles in both, so `CoreTextKeyTests` sees them used in every flavor. Run the 7b filter in Release locally as the rule asks.
7. **App button names inside Core sentences:** "Play" (LaunchOptions:61), "Play vanilla" (LaunchOptions:84), "Stop" (LongOperationSlot:40). Same L3 coupling as 7a's "Re-detect": keep the English words inside the keys and record the dependency for L3.
8. **No persisted sentence, no `StoredText`, no throw.** Nothing in 7b writes a composed sentence to disk, the error log or the agent audit. The only persisted strings are the labels, which stay marked.

### 4. Behavior bugs noticed (listed, not fixed)

- **The launch status line splices the target label, not the mechanism.** MVM:2744 passes `target.Label`, so a real launch reads "Launched ELDEN RING with mods, through Play (Seamless Co-op)." or "... without mods, through Play vanilla (Steam)." LST:13-19 pins "through Seamless Co-op" / "through Steam", which is what `LaunchMechanismLabel` (MVM:2558) would give, not what the App passes.
- **"Play this" in the Launch options dialog drops the AC8 environment.** `RunInternalOption` (MVM:3016-3025) builds the target from `Exe`, `Args` and `WorkingSubdir` only, without `Env` or `SkipsAntiCheat`. LaunchOptions.cs:77 says the game exits mid-init when started without `SteamAppId`. `LaunchScan:49-56` copies both; this path does not.
- **The Xbox target's mechanism name is a package id.** For a `url` target with label "Play (Xbox app)", `LaunchMechanismLabel` (MVM:2558-2569) matches neither Steam, offline, Seamless nor Mod Engine and returns `Path.GetFileName("shell:AppsFolder\<family>!<app>")`, so the button would read "Play modded (<family>!<app>)" and the menu "Launch via <family>!<app>". Read from the code, not walked live.
- **LaunchVerification:90 uses `CurrentCulture` and "d MMMM"** where KnownGood, GameStateStrip and BrokenModLogs use invariant "MMM d" (ruling C). Two date shapes in the same status line once `KnownGood.Explain` appends its own date.
- **MW:1784 promises a "Play (Seamless Co-op)" option**, but the menu shows "Launch via Seamless Co-op" (MVM:2578) and the button "Play modded (Seamless Co-op)" (MVM:2551). The label it quotes is never on screen.
- **`HomePlayVerdict.Reason` is read nowhere** (six Core strings and LVM:836's App string). Dead diagnostic.
- **`LongOperationSlot.Unnamed` and `LaunchVerification`'s "This loader" are unreachable** from the App (every caller passes a name). Defensive, harmless.
- **`LaunchVerification` Ran and Unknown Details (lines 80, 86, 99) are never shown**: `Summarize` prints only DidNotRun details. Three tested sentences with no reader.
- **The fence counts a quoted phrase inside a trailing `//` comment** (LaunchOptions.cs:21): the scanner skips only lines that start with a comment. A scanner quirk, not a copy bug; reword the comment rather than tweak the scanner (the rule says markers, never scanner tweaks).

### 5. Rulings the plan must make

1. **Launch-target labels.** Recommend: every label literal (LaunchScan 35, 62, 78; LaunchTargetPicker 47, 52, 58; `MicrosoftStoreInstall.LaunchLabel`) is a marker, `// not-prose: a launch-target label, persisted in games.json and compared by value (LibraryChecker.SameTargets)`. Not keyed in L2. The person-facing fix is to stop showing labels (L3, the status-line bug above), not to translate them.
2. **AC8's Title.** Recommend the split: an English `TargetLabel` (marked) on the AC8 `LaunchOption`, used by `LaunchScan:49` (and MVM:3020 when L3 touches it), and `Title` keyed for the dialog. Alternative: mark AC8's Title as a label too, leaving one English heading in a localized dialog.
3. **Summarize's loader count.** Recommend a whole branch key for `ran == 1` ("its loader") plus a plural family for `ran >= 2`, over a single plural family (whose "one" form would print "its loader" for 21 in some languages).
4. **"This loader".** Recommend following 7a's "not set": key it alone and pass it as the `{0}` subject, with an L6 note. Alternative: five whole-sentence blank-name keys for a branch the App never reaches.
5. **The debug `Forced` detail (line 110).** Recommend a marker, `// not-prose: DEBUG-build smoke switch, never in a shipped build (LaunchVerifier.cs:55-59)`. Alternative: key it so a debug smoke under `PseudoTable` reads bracketed text end to end.
6. **`HomePlayVerdict.Reason`.** Recommend six markers now and a dashboard task to delete the field. Deleting it in 7b touches a public record and an App call site for no L2 gain.
7. **The stale-log date.** Recommend ruling C: pre-format with invariant "MMM d" and pass as `{1}`, matching the siblings. This changes the English ("14 August" to "Aug 14"), so it needs an explicit yes; the byte-identical alternative is invariant "d MMMM" passed the same way.
8. **`ReforgedLaunch.cs` and `MicrosoftStoreArt.cs`.** Recommend Reforged joins 7b (launch family, one marker); `MicrosoftStoreArt.cs` optional, otherwise the PR 8 sweep.
9. **App button names inside Core sentences** ("Play", "Play vanilla", "Stop"). Recommend keeping the English words in the keys and recording the dependency for L3, as 7a did with "Re-detect".
