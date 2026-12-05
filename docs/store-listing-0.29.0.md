# Microsoft Store submission — 0.29.0.0 (what broke, and putting the game's own file back)

> **A feature release, one GitHub release.** The Store is on 0.28.3.0. This submission carries 0.29.0: the LAST
> GOOD chip (go back to the last setup where every loader ran), the EDITED chip (put the game's original back over
> a regulation.bin edited in place), the MISSING chip (put back a game file an old turn-off left missing), the
> refusal to put back an older build's original after a game update, and the status-line fixes. No new capability,
> no manifest extension, no new endpoint, no new data, nothing new about anti-cheat. New user-clicked file
> operations, all through the existing move-not-delete path.
>
> **Package to upload:** built 2026-12-05 from `chore/store-0.29.0` (master `8d43be4` plus the version bump).
> Identity, version and capability read out of the bundle; seal OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.29.0.0_Store_Test/
>             ModManager.App_0.29.0.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,905,806 bytes)
> SHA-256   : 3586AC0B847405EB8D95FCC04C7923D290AA3BFFE2F35958681910AA1A5A274B
> Version   : 0.29.0.0            (application x64)
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4326 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> ```
>
> The seal ran with `-SkipBuild` against this versioned build, so this hash is the scanned bundle. A seal run
> without `-SkipBuild` rebuilds it unversioned; re-read identity and hash after any rebuild. The build's one warning
> is the toolchain's missing `mspdbcmf.exe` (no symbols package), not the app.

## Before upload: the packaged-build smoke

Installed side-by-side under a throwaway identity (`626LabsLLC.626ModLauncher.Smoke0290`), the Store install
(0.28.3.0) untouched.

**Run 2026-12-05 on the 0.29.0.0 bundle, passing, read through UI Automation.** Loose registration of the bundle's
own x64 package with the manifest Name and DisplayName edited; process path inside the smoke install;
`ModManager.App.dll` hash matched the sealed build's. Package removed afterwards; the Store install still 0.28.3.0.

| Check | Result |
|---|---|
| Launches from the package | Library home, then Elden Ring opened from `RecentCard.elden-ring`. |
| No new chip misfires on a healthy setup | Strip: only `StateChip.ban-risk` and `StateChip.stale-loader`. No MISSING, EDITED or LAST GOOD. |
| Game file still a game file | `regulation.bin` row with GAME FILE, switch disabled. Status: "Detected 11 mods — toggle to enable/disable. Loose-file install, no Mod Engine 2 needed." |

What ran live on debug builds before this: EDITED (2026-12-03, all five steps) and MISSING (2026-12-05, all four,
including the older-build sentence). **Not run live:** LAST GOOD, which needs a modded launch where a loader did not
run (the `MODMANAGER_TEST_LOADER_VERDICT` debug switch exists for exactly this), and the turn-off refusal after a
game update. Both are covered by unit tests; the reviewer letter claims live checks only for EDITED and MISSING.

## What's new in this version

Paste [`store/whats-new-0.29.0.txt`](store/whats-new-0.29.0.txt), opening with the `Version 0.29.0` header
(964 characters, limit 1,500).

## Short description, description, product features

Unchanged. Reuse the 0.27.0 files in `docs/store/`. Keywords stay as the console holds them.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.29.0.0.md`](store/reviewer-letter-0.29.0.0.md).

## Screenshots

The seven published screenshots carry forward unchanged.

## Store half of the release

As 0.28.3.0: copy into `store-listing-console/apps/mod-launcher/copy/`, config to `0.29.0.0`, then plan, apply (the
API creates the submission; the owner's upload fails without it), captions, verify; the owner does Packages and
Notes for certification; verify; commit from the console. GitHub release `v0.29.0` (a draft, with notes) is
published only once the public catalog serves 0.29.0.0, retitled "v0.29.0 — Live on the Microsoft Store".
