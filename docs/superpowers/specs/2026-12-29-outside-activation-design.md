# Outside activation: desktop icons and `nxm://`

> **2026-12-29 correction:** the scheme is `mod626`, not `626mod`. A URL scheme cannot start with a digit (`Uri.CheckSchemeName("626mod")` is false on .NET 10), so every `626mod` below reads `mod626`.

Date: 2026-12-29. Status: design approved by Este in chat, section by section; this file is awaiting his review.
Roadmap: Now 1 (desktop icons, task `task-1797097463613-07mg8o9vn`) and Now 2 (`nxm://`, task
`task-1798596258200-skpbklmte`).

Both features start 626 from outside with a request. A desktop icon asks 626 to put a game in a mode and start it. A
Nexus "Mod Manager Download" link asks 626 to fetch a file and install it. They share one activation layer, so they
share one spec.

## Goals

- **Desktop icons.** One click puts a game in its Modded or Vanilla state, whatever state it was left in, and starts
  it. 626 shows no window unless it needs the person: a ban-risk acknowledgment, Patch Day, a save-copy offer, or a
  failure.
- **`nxm://`.** The Nexus "Mod Manager Download" button sends the file to 626, which downloads it and runs it through
  the same review a dropped file gets. This is the main install path for free Nexus accounts, and the first thing a
  Vortex or MO2 switcher looks for.

## Rulings from Este, 2026-12-29

1. **An `nxm:` file goes through the drop review.** Nothing lands until the person confirms, exactly as for a file
   dragged onto the window. No silent install.
2. **Handling `nxm:` links is opt-in.** A Settings row, off by default. 626 never takes the links from Vortex, MO2
   or the Nexus app on its own.
3. **Approach A:** one `mod626:` scheme of our own for the icons, and `nxm:` on the same plumbing, registered the
   same way on both builds.
4. Sections 1 to 4 below were approved as presented.

## What exists today, and what it means

| Fact | Where | Consequence |
|---|---|---|
| A second 626 hands its activation to the running one only when close-to-tray is on. | `Program.RedirectedToRunningInstance` | Without a change, an icon or a link starts a second process over the same `games.json`. |
| Switching modes needs the App's loaded rows, the direct-inject and loose-root services and the ban-risk dialog. | `MainViewModel.BuildVanillaOps`, `StepAsideAndLaunchAsync`, `BringModsBackAsync`, `GateBanRiskEnableAsync` | An icon runs the App's own Play code, with the window hidden. A Core-only path would duplicate the lanes. |
| The home's Play already hands off to the game view for every check it cannot make, but never switches modes. | `HomePlay.Decide`, `LibraryViewModel` | Reuse it for "the requested mode is already the game's mode". |
| Play does not check whether the game is running. Plugins.txt writes, Safe Clear and profile restore do. | `IGameRunningProbe.AnyRunning` | Step-aside and bring-back can move files under a running game today. This spec adds the check to the shared path. |
| Nothing in 626 downloads a mod from Nexus. The plugin browses, endorses and tracks. | `external/626-mod-plugins`, `IModCatalogActions` | `nxm:` needs a new download call in the signed plugin. |
| `ModMeta` already holds `NexusModId`, `NexusFileId` and `SourceConfidence`. | `src/ModManager.Core/Mod.cs` | An `nxm:` install can record its exact source. |
| A Store build's HKCU protocol writes land in a virtual hive and never take effect. | RoRoRo, `docs/superpowers/specs/2026-08-30-packaged-activation-design.md` in that repo | The Store build declares protocols in its manifest; the Velopack build writes HKCU. |
| The Store build's executable path holds the package version and changes with every update. | MSIX | An icon cannot point at the exe. |

## Section 1: the activation layer

```mermaid
flowchart TD
  A[mod626:// or nxm:// URL] --> B[Program.Main]
  B --> C{626 already running?}
  C -- yes --> D[Hand the URL to it, exit]
  C -- no --> E[Start 626, window hidden]
  D --> F[ActivationRouter]
  E --> F
  F -- play --> G[Play request, section 2]
  F -- nxm --> H[Nexus download, section 3]
  F -- unknown --> I[Show the window, log the URL shape]
```

### Two protocols, both builds

- **`mod626:`** carries the icons: `mod626://play/<gameId>?mode=modded|vanilla`. It is always registered.
- **`nxm:`** carries Nexus downloads. It is registered only when the person turns it on (section 3).
- **Store build:** two `uap10:Protocol` entries in `Package.appxmanifest`, each with `Parameters="%1"`, so the URL
  arrives as the same argument the Velopack build gets. `nxm` is declared always; Windows owns whether 626 is the
  default for it.
- **Velopack build:** `HKCU\Software\Classes\mod626` (and `nxm` when on), command
  `"<exe>" "%1"`, where `<exe>` is Velopack's stable `current` path. The Velopack uninstall hook removes both keys.
  RoRoRo found that an uninstall leaves a registration behind otherwise.

### Core: `ActivationRequest`

`ActivationRequest.Parse(string? url)` is pure and returns one of:

- `PlayRequest(string GameId, LaunchMode Mode)`
- `NexusDownloadRequest(string Domain, long ModId, long FileId, string Key, long Expires, long? UserId)`
- `Unknown`

Rules:

- The scheme is matched ordinal, ignoring case. Anything but `mod626` and `nxm` is `Unknown`.
- `gameId` matches the registry's id shape (lower-case letters, digits, dashes) and a length cap. It is a lookup key,
  never a path.
- `mode` is exactly `modded` or `vanilla`. Missing or anything else is `Unknown`.
- The Nexus domain is lower-case letters, digits and dashes, with a length cap. Mod and file ids are positive
  integers. `key` and `expires` are required; `expires` is an integer.
- The whole URL has a length cap (2,048 characters). Nothing in it is ever used as a file path.

### Always hand an activation to the running 626

- A process started with a URL argument always calls `AppInstance.FindOrRegisterForKey(App.InstanceKey)`. If another
  process holds the key, it hands the activation over and exits, whether close-to-tray is on or off.
- A process started normally (Start menu, no URL) keeps today's rule, so two windows stay possible with close-to-tray
  off, as now.
- The running 626 receives the URL in its `Activated` handler (already wired in `App.OnLaunched`) and passes it to
  `ActivationRouter` on the UI thread.
- **Key ownership changes.** Today the key is claimed only by a window that puts up a tray. With this change, the
  first 626 to start claims it whether or not it has a tray, so a later activation can always find it. The L8a rule
  stands: the key is released only when 626 quits, and never unregistered and registered again in one process.

### Hidden start

- A cold start with a URL builds the App and the main window as usual but does not activate the window. The Play
  paths need the window's view-model, so the window exists; it is just not shown.
- No tray icon is created during a hidden start.
- The window activates only when a request needs the person (a gate, an error, every Nexus download).
- A hidden start that finishes its request without needing the person exits on its own (section 2, "After the
  launch").

## Section 2: the Play request (desktop icons)

### Making the icons

- A new Launch menu item, "Make desktop icons", opens a small dialog.
  - The Modded icon is always made.
  - A Vanilla checkbox is offered only when `LaunchTargetPicker.Pick(game, LaunchMode.Vanilla, …)` finds a target.
  - The dialog names the files it will write.
- Files: `<Game> (modded).url` and `<Game> (vanilla).url` in `Environment.SpecialFolder.DesktopDirectory`. The game
  name is cleaned of characters a file name cannot hold. An existing file of the same name is replaced only after the
  dialog says so.
- File text (built in Core, format pinned by a test):

  ```ini
  [InternetShortcut]
  URL=mod626://play/<gameId>?mode=modded
  IconFile=<the game's executable>
  IconIndex=0
  ```

  `IconFile` falls back to 626's own executable when the game's cannot be found.
- A game with no mod lane (`ModListing.HasNoModLane`) gets no menu item.
- 626 never deletes a desktop file. A person removes an icon by deleting it.

### The order a Play request runs in

A pure Core decider, `IconPlay.Decide`, holds the order. The App supplies the probes. It stops at the first row that
applies.

| # | Condition | Result |
|---|---|---|
| 1 | The game id is not in `games.json`. | Show the window: "This icon points at a game 626 no longer manages." Nothing moves. |
| 2 | The game is running (`IGameRunningProbe.AnyRunning`). | Show the window: "<Game> is running. Nothing changed." No file moves. |
| 3 | Patch Day needs an answer (`PatchDayDetector.ShouldOpenToAskAsync`). | Open the game view to ask, as the home's Play does. |
| 4 | The requested mode is already the game's mode (`VanillaLaunch.CurrentMode`). | Run `HomePlay.Decide`. `Launch` launches with no window; `OpenGameView` shows the game view and runs its Play. |
| 5 | Vanilla requested; the game is modded. | Run `StepAsideAndLaunchAsync`. Its save offer, if it asks, shows the window. |
| 6 | Modded requested; the game is in vanilla. | Run `BringModsBackAsync`, which passes `GateBanRiskEnableAsync`, then launch. An unacknowledged ban-risk game shows the window. Once acknowledged, the gate stays quiet, as it does in the window. |

- The ban-risk gate is never skipped and never answered by an icon. An icon can reach the gate; only the person
  answers it.
- Every failure (a refused toggle, a stash error, a launch error) shows the window with today's message for it.
  Nothing fails silently.
- A warm start (626 already open) switches the window to that game and runs the same order. The window comes forward
  only when a row needs the person.

### After the launch

- A hidden 626 stays alive, with no window and no tray, until the launch check (`LaunchVerifier` and the known-good
  stamp) finishes its existing watch. Then it exits. Without this wait, "the loader did not run" and the last-good
  offer would never be recorded for a launch from an icon.
- If the check finds a problem, it is recorded the same way as for a launch from the window, and the next time the
  person opens 626 they see it.

### The running-game check moves into the shared path

`StepAsideAndLaunchAsync` and `BringModsBackAsync` gain the same running-game check as row 2, so the window's own
buttons refuse to move files under a running game too. The refusal uses the same sentence.

## Section 3: the Nexus download (`nxm://`)

### Which game

- The link's domain is matched against every registered game through `NexusDomains.Effective(game)`.
- No match: show the window. "<domain> isn't a game 626 manages." It names the Add game button. Nothing downloads.
- Two or more matches (for example Skyrim SE on Steam and on Game Pass): show the window and ask which one.
- One match: that game opens in the game view.

### The download

The download goes through the signed Nexus plugin, the only place 626 talks to Nexus.

- **Abstractions** gains a capability interface, for example
  `IModDownloadSource.GetDownloadLinkAsync(domain, modId, fileId, key, expires, ct)` returning the CDN URI and, when
  Nexus gives them, the file name, size and MD5.
- **The plugin** implements it with the person's sign-in (API key or OAuth) against Nexus's `download_link`
  endpoint, with the application headers the acceptable-use policy asks for.
- **Signed out:** the window asks the person to sign in, keeps the request, and continues after a successful
  sign-in. A cancelled sign-in drops the request with a line saying so.
- **The file** downloads to `<dataDir>/downloads/<file name>.partial` and is renamed when complete. The file name is
  reduced to its last segment and cleaned, so a hostile name cannot escape the folder.
- **Progress** shows in the status line with Cancel. A cancel or a failure deletes the `.partial` file.
- **Integrity:** when Nexus gives an MD5, 626 checks it. A mismatch deletes the file and says so.
- **The archive stays** in `downloads/` after the install, as a dropped file stays where it was. A cleanup action is
  out of scope.
- An expired link (`expires` in the past, or Nexus refusing the key) says "This download link has expired. Click
  Mod Manager Download on Nexus again." Nothing retries on its own.

### The install

- The downloaded file goes through `DropRouter.Plan` and the drop review, exactly as if it had been dragged onto the
  window (Este's ruling 1): collisions, frameworks, the forbidden-paths gate and the ban-risk gate all apply.
  Nothing lands until the person confirms.
- One addition: the installed row's `ModMeta` records `NexusModId`, `NexusFileId`, and `SourceConfidence` at its
  highest value, the way Identify records an exact match. An `nxm:` install never needs a fingerprint guess, and
  update checks work from the first day.

### Taking the `nxm:` links (opt-in)

- Settings gets a row: "Open Nexus Mod Manager Download links in 626." Off by default. It shows which program handles
  `nxm:` now, read from the registry's current handler.
- **Velopack build:** on writes `HKCU\Software\Classes\nxm`; off removes it. 626 never restores the previous owner,
  because it cannot know whether that program is still installed. The row says to choose it again in that program.
- **Store build:** the manifest declares `nxm`, and Windows owns the default. The row opens Windows' Default apps page
  for `nxm` (`ms-settings:defaultapps`), and reads the current handler to show its state.

### Release order across two repos

1. Abstractions version with the download interface, published to NuGet. Confirm the `.nupkg` downloads with HTTP 200
   before anything depends on it (flatcontainer listing a version does not mean CI can restore it).
2. Plugin release using it, with `minBinaryVersion` set to the launcher release that understands it.
3. The launcher release.

### Before the build: an external check

Ask Nexus support to confirm, in writing, that 626's registered application may call `download_link` for free
accounts with the key from an `nxm:` link, and what the acceptable-use policy requires of a public manager's
downloads. No current Nexus documentation answers this; this spec does not assume an answer. Record the reply here.
If Nexus says no, slices 3 and 4 stop and the icons ship alone.

## Section 4: testing, release and slicing

### Slices, one PR each

1. **Activation layer.** `ActivationRequest`, the always-on handoff for activations, the hidden start, `mod626:` on
   both builds with uninstall cleanup, and the running-game check in the shared Play path.
2. **Desktop icons.** The dialog, the `.url` writer and `IconPlay.Decide` with its App wiring. Usable on its own.
3. **Nexus download, plugin repo.** The Abstractions interface and the plugin's `download_link` and download, with
   known-answer tests against a recorded response. Waits for Nexus's answer.
4. **`nxm:` in the launcher.** The game match, the download into `downloads/`, the drop-review hand-off with the
   Nexus ids, and the Settings row.

### Tests

- **Core, unit:**
  - `ActivationRequest.Parse` with hostile input: another scheme, traversal in the domain or game id, non-numeric
    ids, a missing key, an expiry that isn't a number, a 10,000-character URL, percent-encoded separators.
  - `IconPlay.Decide`: one test per row, plus the precedence between rows (a running game in Patch Day stops at row 2).
  - The `.url` text, pinned, including a game name with characters a file name cannot hold.
  - The domain match: no match, one, two.
  - The download file-name cleaning: a name with `..`, a rooted path, a reserved device name.
  - Any new on-disk shape (a pending-download record, if one is needed) is camelCase with a round-trip test.
- **App, live smoke (`docs/smoke-tests/pending.md`):**
  - A cold icon start: modded to vanilla, vanilla to modded, and the running-game refusal.
  - A warm handoff with close-to-tray on, and again with it off.
  - A ban-risk game: first time (the window shows the gate), then after acknowledgment (no window).
  - An `nxm:` click from a browser on the Velopack build and on the Store build.
  - A Velopack uninstall that leaves no `mod626` or `nxm` key behind.
- **Rules that apply:** every new control ships with its `AutomationId` (`automation-ids.md`). Every new sentence goes
  through `Resources.resw` or `CoreStrings.resx`, with de-DE, ru-RU and zh-Hans in the same PR (fence 8). The
  download writes through temp and rename (`validate-then-extract.md` still governs the install).

### Store and privacy

- The manifest gains two `uap10:Protocol` entries. A Store reviewer reads a manifest change closely, so the
  certification note in `docs/store-listing-<version>.md` explains both protocols, what they carry and what they do
  not, before the reviewer's tool finds them. RoRoRo's 1.24 note is the model.
- `PRIVACY.md` gains the Nexus download host (the CDN that `download_link` returns), and the network-disclosure test
  (roadmap Next 12) should pin it.

## Out of scope

- A Downloads list or tab, and cleanup of old downloads.
- Nexus Collections.
- Silent installs from `nxm:`.
- Icons for games 626 does not manage, and a Start-menu tile.
- Restoring a previous `nxm:` owner when 626 lets go of it.

## Risks

- **The key owner changes (section 1).** The single-instance key moves from "the window with a tray" to "the first
  626". The L8a smoke (`scripts/smoke-language-switch.ps1`) and the close-to-tray paths must pass unchanged in slice 1.
- **A hidden 626 that never exits.** Every path out of a hidden start must end in either a shown window or an exit.
  Slice 1 adds a watchdog: a hidden start with no window shown exits after the launch check's own limit, and logs why.
- **Nexus says no.** Then `nxm:` stops at the external check, and the roadmap moves "Install and update from the mod
  detail view" (Next 10) up, since it has the same dependency.
