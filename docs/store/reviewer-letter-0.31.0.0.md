# Notes for certification — reviewer letter — v0.31.0.0 (library check, Bethesda load order, covers)

> **Verified against the real package, not against master.** Built 2026-12-12 from `chore/store-0.31.0` (master
> `f03ce221` plus the version bump; only docs changed on master after it) with `-p:Version=0.31.0.0`. Identity, version
> and capability were read out of the inner `AppxManifest.xml`. The seal ran with `-SkipBuild` against this build, so
> the hash is the scanned bundle. The packaged `mcp\ModManager.Mcp.exe` is 78.2 MB.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.31.0.0_Store_Test/
>             ModManager.App_0.31.0.0_x64_Store.msixbundle
> Size      : 117.8 MB (123,496,817 bytes)
> SHA-256   : E3A7DFA5213D1969837C68DB1DECD1F07D932F9B2887C7C2180895CC66718966
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.31.0.0            (application x64)
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 4666 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0
> Endpoints : NEW — displaycatalog.mp.microsoft.com and store-images.s-microsoft.com (Game Pass covers, #452).
>             Steam cover lookups predate this release but were missing from the privacy statement; both
>             are now listed (PRIVACY.md and 626labs.dev/privacy.html, site issue #366).
> ```
>
> **The honest headline.** Two things a reviewer would want named: the app now edits a file another program owns (a
> Bethesda game's `Plugins.txt`, under `%LOCALAPPDATA%`, only when the user changes load order or turns a plugin on or
> off), and it contacts one new host family for cover art. The Plugins.txt write was checked in a packaged build
> (2026-12-10): it lands in the real file, not in the package's redirected LocalCache, with no `unvirtualizedResources`
> declared. Anti-cheat, capabilities and data collection are unchanged.

---

```text
Hello reviewer,

Thank you for your time on version 0.31.0.0.

WHAT CHANGED

1. Check my library. The app compares the games the user added
   against the disk and offers fixes: a Game Pass copy recorded as a
   Steam game is corrected (with Undo), a game moved to another Steam
   library is pointed at its new folder, and a game whose folder is
   gone can be removed from the app's list. Removing only takes the
   game off the list; it deletes no files. Nothing changes until the
   user applies a fix, except the Game Pass correction, which only
   edits the app's own game list and can be undone.

2. Load order for Skyrim Special Edition, Fallout 4 and Starfield.
   These games read the order of their plugins from a Plugins.txt
   file in the user's local application data folder. When the user
   reorders plugins or turns one on or off in the app, the app edits
   that file. It snapshots the file first, writes it atomically, and
   a restore point can put it back exactly. We checked in a packaged
   build that the write reaches the real file rather than a
   virtualized copy; no extra manifest declaration was needed.

3. Cover art for Game Pass and EA app games. To show a cover, the
   app looks up the game's Store ID in the Microsoft Store's public
   product catalog (displaycatalog.mp.microsoft.com) and downloads
   the poster from store-images.s-microsoft.com. The request carries
   the game's Store ID and nothing about the user. EA app games reuse
   the same game's Steam cover, which the app already fetched for
   Steam games.

4. In-app tips and a guide in the Help menu. The guide pages open in
   the user's browser.

5. Reliability fixes: a damaged settings file is set aside under a
   new name instead of being saved over, and on Game Pass Skyrim the
   game's own files can no longer be switched off as if they were
   mods.

ANTI-CHEAT

Nothing changed. "Play vanilla" still always starts through the
store client with anti-cheat on, and the launches named in our
0.28.1.0 letter remain the only ones that start a game without its
anti-cheat. The app does not modify, disable, remove or replace
anti-cheat software or its files.

NETWORK AND PRIVACY

One new host family: the Microsoft Store's public catalog and image
server, for cover art (item 3). It needs no account and sends no
user data. Our privacy statement has been updated to list it, and to
list Steam's public store service and image servers, which the app
has used for cover art since earlier versions. Still no telemetry,
no analytics and no account of our own.

WHAT THIS DOES NOT ADD

- No new capabilities. runFullTrust remains the only one declared.
  No manifest extensions.
- No new data collection.
- No runtime code loading.

WHY runFullTrust IS STILL REQUIRED

Unchanged from previous submissions. The app manages mod files inside
game installation folders chosen by the user, outside any sandboxed
location, edits the load-order file those games read, launches games
through the user's store clients or the game's own executable, and
reads store install records from the local machine.

VERIFICATION

The submitted package was checked with a build-time seal script that
reads the compiled binaries, including the agent tool, and asserts
that no runtime code-loading mechanism and no anti-cheat disabling
mechanism is present, and that the Nexus integration is compiled in.
All are verified for this build.

The changes are covered by the automated test suite (4666 tests).
The library check was exercised end to end on a real PC, including a
real game moved between Steam libraries and two games whose folders
had been deleted. The load-order write was verified from outside the
package against the game's real file.

Thank you again.
```

---

## What is deliberately not in the letter

- PR numbers beyond #452, and the review and fix-pass history.
- The damaged-file mechanics (per-flow hold, set-aside naming). It's internal reliability, and it never deletes.
- The `verify-published.ps1` script and the roadmap. Maintainer tooling, nothing in the package.
- That the privacy page lagged on Steam since before 0.30.0. The letter says the statement now lists it; the
  history is ours to know.
