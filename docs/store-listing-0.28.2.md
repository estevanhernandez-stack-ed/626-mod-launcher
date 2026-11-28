# Microsoft Store submission — 0.28.2.0 (reversibility and launch-check fixes)

> **A fix release, one GitHub release.** The Store is on 0.28.1.0. This submission carries 0.28.2: a game
> file comes back when its mod is turned off, files Steam restores stay the game's, intake brings companion
> files, Patch Day names mods a game update broke, the "since it last loaded cleanly" line, the System32
> loader false positive, and the forced-close Steam wait. No new capability, no manifest extension, no new
> endpoint, no new data, nothing new about anti-cheat.
>
> **Package to upload:** built 2026-11-28 from `chore/store-0.28.2` (master `7c6ab44` plus the version bump).
> Identity, version and capability read out of the bundle; seal OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.28.2.0_Store_Test/
>             ModManager.App_0.28.2.0_x64_Store.msixbundle
> Size      : 87.9 MB (87,890,502 bytes)
> SHA-256   : E0A72BA3344E1BDB76C16D23FCE50AFAEC0B2D50798A4B48EE404BD1E5235E30
> Version   : 0.28.2.0            (application x64)
> Seal      : OK — plugin loader + EAC-disable absent; Nexus compiled in
> Tests     : 4258 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> ```
>
> `check-store-seal.ps1` rebuilds the bundle, so the hash above is the one the seal run left, not the first
> build's (`0F699197...`). Re-read identity and hash after any rebuild.

## Before upload: the packaged-build smoke

Installed side-by-side under a throwaway identity, as for 0.28.1.0, so the Store install stays untouched:

1. **Elden Ring, regulation.bin turn-off.** With a mod that replaced `regulation.bin`, turn it off: the game's
   copy is back in `Game\` and the mod is in holding. Turn it on: the mod is back.
2. **Elden Ring Play vanilla.** No `dinput8.dll`, frame-gen, Seamless or ReShade files and no `mods\*.dll`
   while the game runs; EAC starts. Then **Bring my mods back**: everything returns.
3. **ACE COMBAT 8 from a force-closed Steam.** `taskkill /F` Steam, then Play modded: the game starts after
   the fresh sign-in, no "you don't own this game".
4. **BROKE ON UPDATE** reads on Elden Ring with the held TechieW mods' logs (read-only, do not click).

Rebuild only if the bundle changes, and re-read its identity and hash.

## What's new in this version

Paste [`store/whats-new-0.28.2.txt`](store/whats-new-0.28.2.txt), opening with the `Version 0.28.2` header.
Count it before pasting (limit 1,500).

## Short description, description, product features

Unchanged. Reuse the 0.27.0 files in `docs/store/`. Keywords stay as the console holds them.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.28.2.0.md`](store/reviewer-letter-0.28.2.0.md). Its
anti-cheat section points back to 0.28.1.0's, which is still true word for word.

## Screenshots

The seven published screenshots carry forward unchanged.

## Store half of the release

As 0.28.1.0: copy into `store-listing-console/apps/mod-launcher/copy/`, config to `0.28.2.0`, then plan,
apply, captions, verify; the owner does Packages, Notes for certification and Properties; verify; commit
from the console. GitHub release `v0.28.2` (a draft, with notes) is published only once the public catalog
serves 0.28.2.0, retitled "v0.28.2 — Live on the Microsoft Store".
