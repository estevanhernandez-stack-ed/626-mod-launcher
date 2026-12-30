# Roadmap

Drafted 2026-12-12 for #457. It replaces `docs/2026-08-05-backlog.md`, which is retired: 46 of its 50 items
shipped. **Status: ratified by Este 2026-12-12; refreshed 2026-12-29 after localization shipped in 0.32.0.** Every
Now item has a GitHub issue or a dashboard task. Edit this file in place as items ship or the order changes. Don't
write a second, dated roadmap beside it.

Sizes run from `XS` to `L`. "Task" means a 626 dashboard task on this project.

## Where these came from

- **Task meditation** on the open dashboard tasks and the old backlog's leftovers (A17, E1, E2 carried; C4
  finished; B3 stays dropped). Run again 2026-12-29: 42 open tasks, 10 closed, 7 refreshed.
- **Cross-pollination** across the portfolio's decisions. RoRoRo is the sibling to learn from: same stack, and it
  just built a release gate, a support kit, a known-issues feed and damaged-file salvage.
- **Radar** (`.vibe-iterate/`): the competitors' recent releases and the version gaps on our packages. Vortex ships
  monthly. Mod Organizer 2 and the Nexus Mods App have gone quiet.
- **Este**, directly: desktop icons for modded games.

## Shipped

**The first Now, 2026-12-12 and 2026-12-13.** Damaged per-game files set aside (#458, PR #462), Game Pass Skyrim
base files (#463), the missing-master chip (#464), v0.31.0 with `verify-published.ps1` (#459, #465), and the Store
listing in German, Russian and Simplified Chinese (#460).

**Localization, L1 to L8, 2026-12-13 to 2026-12-15; released as 0.32.0.** The app speaks en-US, de-DE, ru-RU and
zh-Hans, and the language switches live from Settings. Core reads every sentence from `CoreStrings.resx` (L2), the
App from `Resources.resw` (L3 to L5), and nine fences keep it that way. Translations went through `tools/L10n` with
an Opus verdict review per chunk (L6), the layout lane measures every language (L7), and the Release build proves
the four languages and WinUI's own text (L8). The Store listing and app went out as 0.32.0, then the signed GitHub
release v0.32.0. The specs and plans are under `docs/superpowers/`, dated 2026-12-13 to 2026-12-15. The rules are
`.claude/rules/core-text.md`, `app-text.md`, `globalization.md`, `layout-lane.md` and `language-switch.md`.

**Agent write tools in every build (backlog E1, old Next 9).** Already true in code: `ModManager.Mcp` registers
every tool, no build flavor removes the write tools, and no prompt asks for consent. The agent tool ships in both
installers. The ban-risk acknowledgment stays user-only. The 2026-10-16 spec's read-only Store cut was never built.

**On master, not yet released.** "Play this" in Launch options carries the option's environment, so ACE COMBAT 8
starts through `EOSBootstrapper` (PR #514), and YamlDotNet is 18.1.2 for GHSA-r5w3-c3gf-w53h.

## Fix before the next release

Four languages ship now, so two old carries became live bugs.

- **Theme names in Russian or Chinese overwrite each other.** `XS` (task) `EnginePresets.Slugify` drops
  non-Latin letters and falls back to `game`, so every such theme saves as `game.json`.
- **A saved language whose window fails to build stops 626 at every start.** `S` (task) `App.OnLaunched` has no
  catch around `new MainWindow()`. Fall back to Follow Windows, log, and build again.

## Now

1. **Desktop icons that start a game modded or vanilla.** `M` (task)
   Este's idea. A Modded icon, plus an optional Vanilla one. Each puts the game in its own state, whatever state
   it was left in, without the user opening 626. The icon always calls 626 with no window
   (`--play <gameId> --modded|--vanilla`). 626 checks whether the game is running before it touches a file,
   brings mods back or sets them aside through the existing Play paths, launches the game, and exits. It opens a
   window only when it needs the user: a ban-risk acknowledgment, Patch Day, or a broken state. The ban-risk gate
   is never skipped. The Store build needs a `626mod://` link or an execution alias, because its exe path isn't
   stable. Needs a spec.
2. **`nxm://` "Mod Manager Download" handler.** `M-L` (task)
   The main path non-premium Nexus users install by, and the first thing Vortex and MO2 switchers look for. It is a
   front door onto the intake we already have. Check Nexus's app-registration terms first. Register it on both the
   Store and Velopack builds; gotcha from RoRoRo: a Velopack uninstall leaves the registration behind. Items 1 and 2
   both start 626 from outside with arguments, so specify them together.
3. **Shareable loadouts.** `M` (task)
   Export and import a game's mod set, so the least technical friend in a co-op group can match everyone else
   without DM-ing for help (Easy Game Mods' north star, same builder, same friend group).

## Next: the next stretch

Ranked. These close gaps a reviewer or a switcher notices.

4. **Known-issue notices in the signed game feed.** `M`
   Patch Day knows when a game updated but can't say "this update broke ModEngine2, wait for 2.x." A per-game
   advisory field in `626-game-manifest` says it without a binary release. It's a schema field, a
   `minBinaryVersion` bump, and a strip-chip or Patch Day line. Gotcha: our feed refreshes on a 24 h debounce
   (RoRoRo's runs every 4 h), so notice wording has to match the real clock.
5. **A support kit.** `S`, or `M` with in-app support info
   There are no issue templates, and nothing gathers `app-errors.log`. Add two issue forms (something broke, an
   idea), `docs/support/faq.md` and an incident playbook. Optionally add a "Copy support info" button that strips
   user paths first. Logs and the registry are full of `C:\Users\<name>`, so the zip goes by email and the public
   form takes scrubbed text. Capture the forms from RoRoRo once they're on its master. Store Health shows 2 crashes
   on 0.32.0 with no stack (2026-12-29), and this is the kit that would have caught them.
6. **Refresh the state strip when Plugins.txt changes outside 626.** `S` (task)
   The game rewrites Plugins.txt at startup and exit, and the strip doesn't notice until the game is reopened in 626.
   Recompute when the window is focused, or watch the file.
7. **Find Game Pass installs in Add game.** `M` (task)
   #453 made a Game Pass folder register correctly. Add game still doesn't discover `XboxGames` installs; they have
   to be added by path.
8. **Package upgrade sweep.** `M`
   Three major versions behind: Velopack 0.0.1298 to 1.2.161 (installer and updates), ModelContextProtocol 1.3.0 to
   2.4.1 (the agent tool), SharpCompress 0.48.1 to 1.0.0 (every intake). Also the Windows App SDK, 2.1.3 to 2.7.2.
   Do one at a time, each behind a full release dry run. Unblocked now that 0.32.0 is out. Recheck the versions
   first: these numbers are from 2026-12-12.
9. **REFramework: install from a zip and report its version.** `M` (task, backlog A17)
   It's visible and the old-loader chip shipped, but there's no `KnownFramework` entry or `re-engine` preset. Code
   here, plus data in `626-game-manifest`, plus `NOTICE` (praydog). Remove it through its own install record, the
   way r2modman now uninstalls a loader from its state file.
10. **Install and update from the mod detail view.** `M`
    This is Vortex 2.12's headline feature: install, update or manage a mod from its details pane, with the
    button showing downloaded, installed or update due. Compare it against our Nexus catalog dialog before scoping.
11. **Release smoke lanes.** `M`
    A UI coverage ledger test that fails when a window ships without a row, plus a Velopack Setup lane in Windows
    Sandbox: install, two starts, quiet uninstall, and what it leaves behind. Several automation ids are still
    "not walked on a live tree", and both installed-only surprises so far (MSIX AppData redirection, the Store-build
    Plugins.txt gate) are what an installed lane catches.
12. **A network-disclosure test.** `S`
    Count every outbound call site in source and pin `PRIVACY.md` to the list. Covers added two hosts in one week,
    and the privacy page has drifted once already.
13. **Say why a loader didn't load.** `M`
    `LaunchVerifier` reads only a log's write time. Reading the loader's own log (ModEngine2, BepInEx, SKSE, UE4SS)
    for a known failure line turns "the loader did not run" into "ModEngine2 refused: version mismatch." The cost is
    a known-answer fixture per loader.
14. **"New in the feed" badges.** `S`
    Games arrive through the signed feed without anyone noticing. Mark newly supported games, the way r2modman's
    "New" row does.

## Later: bigger bets, or ones that need a ruling first

- **An agent that sees the app.** `L` (task, backlog E2). Connect `ModManager.Mcp` to the UIA harness, so an agent
  can check the window, not just the registry. All four v0.18.x bugs were window-only.
- **Thunderstore for BepInEx games.** `M`. Lethal Company, Content Warning and R.E.P.O. live there, not on Nexus.
- **Screenshot-safe mode.** `S` at capture time, `M` as a user toggle. Mask user paths on screen; #456 (product-page
  screenshots) hits this today.
- **EA covers for games with no Steam listing.** `S`. Try the Microsoft catalog Poster by title.

## Housekeeping

- **The copy batch.** `S` (16 tasks) Small English and error-text fixes found by the L2 inventories and the L6
  reviews: strings that name controls that don't exist, a doubled "try again", game ids where names belong, a
  singular that reads "1 mod", raw .NET text on a failed data move. Take them as one or two PRs. Each English edit
  carries its de-DE, ru-RU and zh-Hans translation in the same PR (fence 8).
- **Localization carries.** The 22 status lines a live switch drops instead of translating (task), the L7 layout
  lane hardening list (task), and the flaky `HintsSeenFileTests` (task).
- **Small pins and cleanups.** Drift checks for `GameRequestUrl` against `game-request.yml`, and for
  `DirectInject.LoaderName` against the catalog's "DLL mod loader". Require a `TargetLabel` on internal launch
  options, and delete the unread `HomePlayVerdict.Reason` (tasks).
- Reorder position boxes need row automation ids (`LoadOrderPosition.<name>`). `XS` (task)
- #456: recapture the product-page screenshots.
- #102 (Safe Clear misses mod-location mods and FromSoft DLLs) is probably fixed by Safe Clear rounds 5 to 11
  ("outside the game, turn off only what 626 proves it installed"). Check the FromSoft `Game/` DLL case, then close
  it. #100 (launcher readiness sheet on add) is still open and unranked.

## Blocked

- **A gallery in the mod detail view.** Nexus's v2 API has no per-mod gallery. Revisit when it does. (task)

## Rulings, 2026-12-12

1. The order stands.
2. Translate the Store listing now, through the publication tools.
3. `nxm://` and shareable loadouts move up into Next.
4. E1 is decided: the agent writes without asking, in every build. The ban-risk acknowledgment stays user-only.

## Rulings, 2026-12-13

A. **Restart to apply for now, live before the Store ship.** The sweep builds on restart; live switching (L8a) is a
   gate on the localized Store release, not a later nicety.
B. **Wave 1 is German, Russian and Simplified Chinese**, matching the listing, so every listing line saying the app
   is English can come down.
C. **Dates and numbers follow the UI language**, not the region.
D. **The agent tool stays English.** Its ~125 strings are read by agents, and they parse them.
E. **Interleave.** The `S` items from Next (refresh on Plugins.txt change, the network-disclosure test) go between
   the `L` localization PRs.

## Refresh, 2026-12-29

Este asked for the refresh after 0.32.0. Localization moved to Shipped. The old Next 6 to 8 (desktop icons,
`nxm://`, shareable loadouts) became Now, as proposed after the release. Old Next 9 (agent write tools) was
already true and moved to Shipped. Two localization carries became "Fix before the next release", because the
languages they affect now ship. The rest of Next keeps its order, renumbered 4 to 14.
