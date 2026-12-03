# Microsoft Store submission — 0.28.3.0 (mod list display fixes)

> **A fix release, one GitHub release.** The Store is on 0.28.2.0. This submission carries 0.28.3: the game's
> own `regulation.bin` listed by its file name, and the warning strip naming a missing framework only when a
> listed mod loads through it (Elden Ring's two loaders and UE4SS). No new capability, no manifest extension,
> no new endpoint, no new data, nothing new about anti-cheat or file operations.
>
> **Package to upload:** built 2026-12-03 from `chore/store-0.28.3` (master `b2dd0a1` plus the version bump).
> Identity, version and capability read out of the bundle; seal OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.28.3.0_Store_Test/
>             ModManager.App_0.28.3.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,891,200 bytes)
> SHA-256   : EDB8301CD791F2BF3435BFB1670A161EE8EE4CC5F21D7EE600E4174B489E55BF
> Version   : 0.28.3.0            (application x64)
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4269 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> ```
>
> The seal ran with `-SkipBuild` against this versioned build, so this hash is the scanned bundle. A seal run
> without `-SkipBuild` rebuilds it unversioned; re-read identity and hash after any rebuild.

## Before upload: the packaged-build smoke

Installed side-by-side under a throwaway identity (`626LabsLLC.626ModLauncher.Smoke0283`), the Store install
untouched:

1. **Elden Ring, the game's regulation.bin.** The row reads `regulation.bin`, chip "Game file: regulation.bin",
   switch disabled.
2. **Elden Ring loose-file setup, the strip.** No "Missing: Mod Engine 2"; the status line still reads
   "no Mod Engine 2 needed".

**Run 2026-12-03 on the 0.28.3.0 bundle, both passing, read through UI Automation.** Loose registration under
`626LabsLLC.626ModLauncher.Smoke0283` (manifest Name and DisplayName edited), process path inside the smoke
install, `ModManager.App.dll` hash matched the sealed build's. Package removed afterwards; the Store install
untouched.

| Check | Result |
|---|---|
| 1. regulation.bin | `ModRow.Modded regulation.bin` reads **`regulation.bin`** (was "Modded Regulation.Bin"). |
| 2. The strip | Only `StateChip.ban-risk` and `StateChip.stale-loader`; no missing-framework chip. Status: "Detected 11 mods — toggle to enable/disable. Loose-file install, no Mod Engine 2 needed." |

## What's new in this version

Paste [`store/whats-new-0.28.3.txt`](store/whats-new-0.28.3.txt), opening with the `Version 0.28.3` header
(410 characters, limit 1,500).

## Short description, description, product features

Unchanged. Reuse the 0.27.0 files in `docs/store/`. Keywords stay as the console holds them.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.28.3.0.md`](store/reviewer-letter-0.28.3.0.md).

## Screenshots

The seven published screenshots carry forward unchanged.

## Store half of the release

As 0.28.2.0: copy into `store-listing-console/apps/mod-launcher/copy/`, config to `0.28.3.0`, then plan,
apply (the API creates the submission; the owner's upload fails without it), captions, verify; the owner does
Packages and Notes for certification; verify; commit from the console. GitHub release `v0.28.3` (a draft, with
notes) is published only once the public catalog serves 0.28.3.0, retitled "v0.28.3 — Live on the Microsoft
Store".
