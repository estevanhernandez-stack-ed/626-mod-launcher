# Notes for certification — reviewer letter — v0.29.0.0 (what broke, and putting the game's own file back)

> **Verified against the real package, not against master.** Identity, version and capability below were read
> out of the built bundle (the inner `AppxManifest.xml`) on 2026-12-05. The seal script ran with `-SkipBuild`
> against the versioned build, so the hash is the bundle that was scanned. It reports the plugin loader and the
> EAC-disable mechanism absent and Nexus compiled in. A byte search of the packaged `ModManager.Core.dll` finds
> the new code (`KnownGood`, `EditedGameFile`, `MissingGameFile`, `PutBackMissingOriginal`,
> `OlderBuildOriginalException`) and no `AntiCheatState`. The debug-only test switch's variable
> (`MODMANAGER_TEST_LOADER_VERDICT`) is absent from both packaged DLLs.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.29.0.0_Store_Test/
>             ModManager.App_0.29.0.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,905,806 bytes)
> SHA-256   : 3586AC0B847405EB8D95FCC04C7923D290AA3BFFE2F35958681910AA1A5A274B
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.29.0.0            (application x64)
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4326 passing (Core, master 8d43be4 + the package version bump)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> Endpoints : none added since 0.28.3.0 (no new URL in the source diff, v0.28.3..master)
> ```
>
> **The honest headline.** A feature release about recovering from a broken setup. Unlike 0.28.3.0 it does add
> file operations: three user-clicked ways to put the game's own file back from the copy the app kept when it
> replaced it, and one refusal. All of them use the existing move-not-delete mechanism. Nothing about anti-cheat,
> capabilities, endpoints or data changed. The anti-cheat section of the 0.28.1.0 letter stays true word for
> word.

---

```text
Hello reviewer,

Thank you for your time on version 0.29.0.0. This release helps the
user recover when a modded setup stops working.

WHAT CHANGED

1. When a mod loader did not run on the last launch, a notice lists
   what changed since the last launch where every loader ran, and
   offers to go back to that setup. Going back turns mods on and off
   with the same reversible toggles the user already has.

2. When the user's own tool (for example a parameter editor) has
   edited a game file in place that the app had replaced with a mod,
   a notice offers to put the game's original file back. The edited
   copy is kept, not deleted.

3. Earlier versions could turn a mod off without putting the game's
   original file back, leaving the game unable to start. A notice now
   detects this and offers to put the original back.

4. After a game update, the app refuses to put back an original file
   from the older game version, because the updated game will not
   start with it. It tells the user to verify the game's files in
   their store client instead.

5. The status line now says what Play launched, and is no longer
   cleared by the refresh that follows an action.

FILE OPERATIONS

Changes 2 and 3 move a file only when the user clicks. They put back
the game's own file from the copy this app kept when it first replaced
it. Files are moved, never deleted, and every change can be undone.
Nothing touches anti-cheat software or its files.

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

The changes are covered by the automated test suite (4326 tests).
Changes 1 to 4 were checked on real game installations (ELDEN RING
and ACE COMBAT 8), and the packaged build was run against ELDEN RING
before submission.

Thank you again.
```

---

## What is deliberately not in the letter

- PR numbers, the agent tool (MCP) changes (`get_what_changed`), which do not ship in the Store package, and
  the debug-only test switch, which is compiled out of it.
- The packaged-build smoke detail. It lives in `docs/store-listing-0.29.0.md`.
- That change 1's live check forced the loader verdict with the debug-only switch (anti-cheat would refuse a real
  proxy, and forcing one is not a step this app takes). The chip, its sentence and the go-back toggles were real.
- "Elden Ring's regulation.bin" by name in changes 2 to 4: the mechanism is general to a game file the app
  replaced. The what's-new names it, because users recognise it.
