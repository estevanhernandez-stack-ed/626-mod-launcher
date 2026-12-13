# Microsoft Store submission — 0.31.0.0 (library check, Bethesda load order, covers)

> **A feature release, one GitHub release.** The Store is on 0.30.0.0. This submission carries 0.31.0: Check my
> library (#454), Bethesda load order through Plugins.txt (#451), Game Pass and EA covers (#452, #455), onboarding hints
> and the in-repo guide, the Game Pass add-game launch fix (#453), and the reliability fixes (#462, #463, #464).
> - **New endpoint family:** `displaycatalog.mp.microsoft.com` and `store-images.s-microsoft.com` (Game Pass covers).
> - **New write outside 626's folders:** a Bethesda game's `Plugins.txt` under `%LOCALAPPDATA%`, on the user's action.
> - No new capability, manifest extension or data, and nothing new about anti-cheat.
>
> **Package to upload:** built 2026-12-12 from `chore/store-0.31.0` (master `f03ce221` plus the version bump), with
> `-p:Version=0.31.0.0`. Identity, version and capability were read out of the bundle; the seal is OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.31.0.0_Store_Test/
>             ModManager.App_0.31.0.0_x64_Store.msixbundle
> Size      : 117.8 MB (123,496,817 bytes)
> SHA-256   : E3A7DFA5213D1969837C68DB1DECD1F07D932F9B2887C7C2180895CC66718966
> Version   : 0.31.0.0            (application x64)
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 4666 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0
> ```
>
> **Size:** 117.8 MB, against 117.7 MB for 0.30.0.0. Re-read the identity and hash after any rebuild.

## Before upload

- **Privacy page: live (checked 2026-12-12).** `626labs.dev/privacy.html` lists four network paths, including cover art
  from Steam and the Microsoft Store catalog and image servers, and names Valve and Microsoft as third parties (site
  issue #366). `PRIVACY.md` in this repo carries the same fix.
- **Smoke:** the library check passed all 8 steps on 2026-12-12; the Bethesda Plugins.txt Store gate passed on
  2026-12-10 (both in `docs/smoke-tests/pending.md`). Only docs changed between the bundle's build commit and this pack.

## What's new in this version

Paste [`store/whats-new-0.31.0.txt`](store/whats-new-0.31.0.txt), opening with the `Version 0.31.0` header (under the
1,500-character limit).

## Short description, description, product features

Unchanged. Reuse the 0.27.0 files in `docs/store/`; keywords stay as the console holds them. The feature list is at
its 20-item limit, so load order and the library check ride in what's new.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.31.0.0.md`](store/reviewer-letter-0.31.0.0.md).

## Privacy

Partner Center's privacy URL is unchanged; the page itself changed (site #366). Nothing to edit in Partner Center.

## Screenshots

The seven published screenshots carry forward unchanged.

## Store half of the release

As 0.30.0.0:
1. Copy into `store-listing-console/apps/mod-launcher/copy/` and set the config to `0.31.0.0`.
2. Plan, apply (the API creates the submission; the owner's upload fails without it), captions, verify.
3. The owner does Packages and Notes for certification, then verify again.
4. Commit from the console.

Publish the GitHub release `v0.31.0` (a draft, with notes) only once the public catalog serves 0.31.0.0, retitle it
"v0.31.0 — Live on the Microsoft Store", then run `pwsh scripts/verify-published.ps1 0.31.0`.
