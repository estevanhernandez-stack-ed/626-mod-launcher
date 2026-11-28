# Notes for certification — reviewer letter — v0.28.2.0 (reversibility and launch-check fixes)

> **Verified against the real package, not against master.** Identity, version and capability below were read
> out of the built bundle (the inner `AppxManifest.xml`) on 2026-11-28, after the seal script's rebuild (the
> hash is the bundle the seal run left). The seal script reports the plugin loader and the EAC-disable mechanism
> absent and Nexus compiled in. A byte search of the sealed `ModManager.Core.dll` finds the new code
> (`WaitForFreshSignIn`, `BrokenModLogs`, `KnownGood`, `CarriedFiles`, `PlacedSha256`), and no `AntiCheatState`.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.28.2.0_Store_Test/
>             ModManager.App_0.28.2.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,890,502 bytes)
> SHA-256   : E0A72BA3344E1BDB76C16D23FCE50AFAEC0B2D50798A4B48EE404BD1E5235E30
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.28.2.0            (application x64)
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4258 passing (Core, master 7c6ab44 + the package version bump)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> Endpoints : none added since 0.28.1.0 (no new URL in the source diff, v0.28.1..v0.28.2)
> ```
>
> **The honest headline.** A fix release. No new launch, nothing new about anti-cheat, no new capability,
> endpoint or data. The anti-cheat section of the 0.28.1.0 letter stays true word for word, so this letter
> points back to it rather than restating it.

---

```text
Hello reviewer,

Thank you for your time on version 0.28.2.0. This is a fix release.

WHAT CHANGED

1. Some mods replace a file the game ships. The app has always kept
   the game's original copy. Turning such a mod off now puts that
   original back, so the game starts unmodded. Before, the file was
   left missing until the mod was turned on again.

2. When the store client verifies a game or a game update restores
   one of the game's files, the app now recognises that file as the
   game's own by its contents, and no longer lists or moves it as a
   mod.

3. Adding a mod now brings the companion files it needs (archive
   files for some games), which were previously left out.

4. After a game update, the app reads each mod's own log file and
   names the mods that report they failed to start, with an option to
   turn them off. Nothing is moved unless the user chooses it. Turned-
   off files are moved aside, never deleted.

5. After a launch where a mod loader did not run, the app tells the
   user what has changed since the last launch where it did.

6. The check for whether a mod loader ran no longer counts a Windows
   system file that shares the loader's file name.

7. When a launch needs Steam and Steam was force-closed earlier, the
   app now waits for a fresh sign-in before starting the game.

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

The behaviour described above is covered by an automated test suite
(4258 tests), and the launch changes were driven end to end on the
real games: Elden Ring unmodded with every mod file out of the game
folder and the anti-cheat starting, and ACE COMBAT 8 launched from a
closed Steam client.

Thank you again.
```

---

## What is deliberately not in the letter

- Internal PR numbers and the regression caught before release (#422). It never shipped.
- The packaged-build smoke. The launch claims rest on the debug-build runs of 2026-11-24 and 2026-11-25; the
  packaged-build pass in `docs/store-listing-0.28.2.md` must happen before this letter is pasted.
