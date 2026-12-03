# Notes for certification — reviewer letter — v0.28.3.0 (mod list display fixes)

> **Verified against the real package, not against master.** Identity, version and capability below were read
> out of the built bundle (the inner `AppxManifest.xml`) on 2026-12-03. The seal script ran with `-SkipBuild`
> against the versioned build, so the hash is the bundle that was scanned. It reports the plugin loader and the
> EAC-disable mechanism absent and Nexus compiled in. A byte search of the sealed `ModManager.Core.dll` finds
> the new code (`FromSoftRowNeeds`, `ForStrip`, `GameFileTitle`) and no `AntiCheatState`.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.28.3.0_Store_Test/
>             ModManager.App_0.28.3.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,891,200 bytes)
> SHA-256   : EDB8301CD791F2BF3435BFB1670A161EE8EE4CC5F21D7EE600E4174B489E55BF
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.28.3.0            (application x64)
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4269 passing (Core, master b2dd0a1 + the package version bump)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> Endpoints : none added since 0.28.2.0 (no new URL in the source diff, v0.28.2..v0.28.3)
> ```
>
> **The honest headline.** A two-fix release, both about what the mod list displays. Nothing about launching,
> anti-cheat, files, capabilities, endpoints or data changed. The anti-cheat section of the 0.28.1.0 letter
> stays true word for word.

---

```text
Hello reviewer,

Thank you for your time on version 0.28.3.0. This is a small fix
release. Both changes affect only what the mod list displays.

WHAT CHANGED

1. A game file the app recognises as part of the game (for example
   Elden Ring's own regulation.bin) is now listed by its file name,
   instead of a generated title that read like an installed mod. It
   was, and remains, shown as part of the game and cannot be turned
   off.

2. The warning strip no longer reports a mod loader as missing when
   none of the user's mods load through it. The status line already
   said the loader was not needed; the two now agree.

ANTI-CHEAT

Nothing changed. The three launches named in our 0.28.1.0 letter
(Elden Ring through Seamless Co-op or Mod Engine 2 when the user has
installed them, and ACE COMBAT 8's offline launch) are the only ones
that start a game without its anti-cheat, and "Play vanilla" still
always starts through the store client with anti-cheat on. The app
never modifies, disables, removes or replaces anti-cheat software or
its files.

WHAT THIS DOES NOT ADD

- No new capabilities. runFullTrust remains the only one declared.
  No manifest extensions.
- No new network endpoints.
- No new data collection. Still no telemetry and no account of its own.
- No runtime code loading. The Nexus integration remains compiled in.
- No change to how files are moved, placed or restored.

WHY runFullTrust IS STILL REQUIRED

Unchanged from previous submissions. The app manages mod files inside
game installation folders chosen by the user, outside any sandboxed
location, launches games through the user's store clients or the
game's own executable, and reads store install records from the local
machine.

VERIFICATION

The submitted package was checked with a build-time seal script that
reads the compiled binaries and asserts both that no runtime
code-loading mechanism is present and that the Nexus integration is
compiled in rather than downloaded. Both are verified for this build.

Both changes are covered by the automated test suite (4269 tests) and
were checked on a real Elden Ring installation.

Thank you again.
```

---

## What is deliberately not in the letter

- PR numbers, and the UE4SS side of fix 2 (the strip now waits for a mod that needs UE4SS too). It is the same
  display rule and changes nothing a reviewer tests.
- The packaged-build smoke detail. It lives in `docs/store-listing-0.28.3.md`; the letter only claims what the
  debug run showed.
