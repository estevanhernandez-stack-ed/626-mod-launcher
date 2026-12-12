# Roadmap

Drafted 2026-12-12 for #457. It replaces `docs/2026-08-05-backlog.md`, which is retired: 46 of its 50 items
shipped. **Status: draft. The order below is a proposal until Este ratifies it.** Once ratified, every Now item
gets a GitHub issue or a dashboard task, and this file is edited in place as items ship. Don't write a second,
dated roadmap beside it.

Sizes run from `XS` to `L`. "Task" means a 626 dashboard task on this project.

## Where these came from

- **Task meditation** on the open dashboard tasks and the old backlog's leftovers (A17, E1, E2 carried; C4
  finished; B3 stays dropped).
- **Cross-pollination** across the portfolio's decisions. RoRoRo is the sibling to learn from: same stack, and it
  just built a release gate, a support kit, a known-issues feed and damaged-file salvage.
- **Radar** (`.vibe-iterate/`): the competitors' recent releases and the version gaps on our packages. Vortex ships
  monthly. Mod Organizer 2 and the Nexus Mods App have gone quiet.
- **Este**, directly: desktop icons for modded games.

## Now: before and with v0.31.0

Master is 21 commits past v0.30.0, and six merged PRs (#450 to #455) haven't reached anyone. The first three items
below fix bugs that can cost a user data or files, so they go in before the release.

1. **Stop saving over a damaged per-game file.** `S-M`
   `Scanner.LoadMetadata` and `LoadClassification` read a damaged file as empty, and the next save writes the empty
   version over it, so one torn `metadata.json` drops every mod's Nexus link and install date. The same
   read-as-empty shape is in `DirectInjectConfigOverrides.Load`, `InstalledPluginsStore` and `LibraryCheckLog`.
   Separately, `DirectInjectConfigOverrides.Save` deletes the old file before moving the new one in. Fix: set a
   damaged file aside as `<file>.corrupt-<UTC>` before the next save (RoRoRo's StoreAside), say so in one line,
   write through `AtomicJson`, and add a torn-file test per store. `games.json` is already safe:
   `RegistryStore.Update` refuses to write on a bad read.
2. **Game Pass Skyrim lists base files as mods.** `S` (task)
   MarketplaceTextures.bsa, ShaderCache and Video show as mod rows, so Disable all and Play vanilla would move real
   game files. Add them to the base-game set for the Game Pass layout.
3. **The missing-master chip disappears once the game turns the plugin off.** `S` (task)
   `FindMissingMastersAsync` reads only active plugins. After the game deactivates the plugin, the chip is gone and
   the plugin sits dark with no explanation. Apply and restore then write it back on, and the game turns it off
   again.
4. **Cut v0.31.0, and check it with `verify-published.ps1`.** `S` + `XS`
   Finish the library check's remaining smoke steps, release, then one command confirms the version is live on the
   Store (x64 and arm64), GitHub Latest, the Velopack feed, the Setup link and the privacy page. Port it from
   RoRoRo. It's plain HTTPS with no sign-in.

## Next: the next stretch

Ranked. The first three change what a user does every day. The rest close gaps a reviewer or a switcher notices.

5. **Desktop icons that start a game modded or vanilla.** `M` (task)
   Este's idea. A Modded icon, plus an optional Vanilla one. Each puts the game in its own state, whatever state
   it was left in, without the user opening 626. The icon always calls 626 with no window
   (`--play <gameId> --modded|--vanilla`). 626 checks whether the game is running before it touches a file,
   brings mods back or sets them aside through the existing Play paths, launches the game, and exits. It opens a
   window only when it needs the user: a ban-risk acknowledgment, Patch Day, or a broken state. The ban-risk gate
   is never skipped. The Store build needs a `626mod://` link or an execution alias, because its exe path isn't
   stable. Needs a spec.
6. **Known-issue notices in the signed game feed.** `M`
   Patch Day knows when a game updated but can't say "this update broke ModEngine2, wait for 2.x." A per-game
   advisory field in `626-game-manifest` says it without a binary release. It's a schema field, a
   `minBinaryVersion` bump, and a strip-chip or Patch Day line. Gotcha: our feed refreshes on a 24 h debounce
   (RoRoRo's runs every 4 h), so notice wording has to match the real clock.
7. **A support kit.** `S`, or `M` with in-app support info
   There are no issue templates, and nothing gathers `app-errors.log`. Add two issue forms (something broke, an
   idea), `docs/support/faq.md` and an incident playbook. Optionally add a "Copy support info" button that strips
   user paths first. Logs and the registry are full of `C:\Users\<name>`, so the zip goes by email and the public
   form takes scrubbed text. Capture the forms from RoRoRo once they're on its master.
8. **Refresh the state strip when Plugins.txt changes outside 626.** `S` (task)
   The game rewrites Plugins.txt at startup and exit, and the strip doesn't notice until the game is reopened in 626.
   Recompute when the window is focused, or watch the file.
9. **Find Game Pass installs in Add game.** `M` (task)
   #453 made a Game Pass folder register correctly. Add game still doesn't discover `XboxGames` installs; they have
   to be added by path.
10. **Package upgrade sweep.** `M`
    Three major versions behind: Velopack 0.0.1298 to 1.2.161 (installer and updates), ModelContextProtocol 1.3.0 to
    2.4.1 (the agent tool), SharpCompress 0.48.1 to 1.0.0 (every intake). Also the Windows App SDK, 2.1.3 to 2.7.2.
    Do one at a time, each behind a full release dry run, and after v0.31.0, not inside it.
11. **REFramework: install from a zip and report its version.** `M` (task, backlog A17)
    It's visible and the old-loader chip shipped, but there's no `KnownFramework` entry or `re-engine` preset. Code
    here, plus data in `626-game-manifest`, plus `NOTICE` (praydog). Remove it through its own install record, the
    way r2modman now uninstalls a loader from its state file.
12. **Install and update from the mod detail view.** `M`
    This is Vortex 2.12's headline feature: install, update or manage a mod from its details pane, with the
    button showing downloaded, installed or update due. Compare it against our Nexus catalog dialog before scoping.
13. **Release smoke lanes.** `M`
    A UI coverage ledger test that fails when a window ships without a row, plus a Velopack Setup lane in Windows
    Sandbox: install, two starts, quiet uninstall, and what it leaves behind. Several automation ids are still
    "not walked on a live tree", and both installed-only surprises so far (MSIX AppData redirection, the Store-build
    Plugins.txt gate) are what an installed lane catches.
14. **A network-disclosure test.** `S`
    Count every outbound call site in source and pin `PRIVACY.md` to the list. Covers added two hosts this week, and
    the privacy page has drifted once already.
15. **Say why a loader didn't load.** `M`
    `LaunchVerifier` reads only a log's write time. Reading the loader's own log (ModEngine2, BepInEx, SKSE, UE4SS)
    for a known failure line turns "the loader did not run" into "ModEngine2 refused: version mismatch." The cost is
    a known-answer fixture per loader.
16. **"New in the feed" badges.** `S`
    Games arrive through the signed feed without anyone noticing. Mark newly supported games, the way r2modman's
    "New" row does.

## Later: bigger bets, or ones that need a ruling first

- **An agent that sees the app.** `L` (task, backlog E2). Connect `ModManager.Mcp` to the UIA harness, so an agent
  can check the window, not just the registry. All four v0.18.x bugs were window-only.
- **Agent write tools: consent and a development posture.** Design call (task, backlog E1). Decide per-session
  consent for write tools in the shipped build, and an opt-in, never-in-Store posture for testing on your own
  library. Same audit log and Core paths in both. No dev bypass of the ban-risk gate.
- **`nxm://` "Mod Manager Download" handler.** `M-L`. The main path non-premium Nexus users install by, and the
  first thing Vortex and MO2 switchers look for. Check Nexus's app-registration terms first. Gotcha from RoRoRo: a
  Velopack uninstall leaves the protocol registration behind.
- **Shareable loadouts.** `M`. Export and import a game's mod set, for the friend-group co-op case Easy Game Mods
  was built around. The source is archived, so it needs re-ratifying.
- **Thunderstore for BepInEx games.** `M`. Lethal Company, Content Warning and R.E.P.O. live there, not on Nexus.
- **Localization.** The listing is `S` with no code change; the UI is `L`, with no WinUI adapter in Vibe Lingual
  yet. The listing stayed English-only "until someone can check them", and Translation Verification now can.
- **Screenshot-safe mode.** `S` at capture time, `M` as a user toggle. Mask user paths on screen; #456 (product-page
  screenshots) hits this today.
- **EA covers for games with no Steam listing.** `S`. Try the Microsoft catalog Poster by title.

## Housekeeping

- Reorder position boxes need row automation ids (`LoadOrderPosition.<name>`). `XS` (task)
- #456: recapture the product-page screenshots.
- #100 (launcher readiness sheet on add) and #102 (Safe Clear misses mod-location mods and FromSoft DLLs) are still
  open. Re-check both against the code before ranking them; neither was looked at in this pass.

## Blocked

- **A gallery in the mod detail view.** Nexus's v2 API has no per-mod gallery. Revisit when it does. (task)

## Rulings needed

1. Is this order right, especially desktop icons ranking first after the release?
2. Localization: translate the listing now, or keep it English-only?
3. Should `nxm://` and shareable loadouts move up? Both shape what the product is, not just what ships next.
4. E1: the consent and development-posture design call.
