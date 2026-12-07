# Microsoft Store submission — 0.30.0.0 (the agent tool)

> **A feature release, one GitHub release.** The Store is on 0.29.0.0. This submission carries 0.30.0: the agent
> tool in the package (`mcp\ModManager.Mcp.exe`), Settings → Agent tool (Set up, the copyable command and JSON,
> Remove), the startup refresh that moves a set-up copy to a new version, and the refusal on account folders Claude
> can't start from.
> - No new capability, manifest extension, endpoint or data, and nothing new about anti-cheat.
> - **New:** a second executable in the package, and user-clicked writes to `%USERPROFILE%\.626modlauncher\`.
>
> **Package to upload:** built 2026-12-06 from `chore/store-0.30.0` (master `4b00c7a` plus the version bump), with
> `-p:Version=0.30.0.0`. Identity, version and capability were read out of the bundle; the seal is OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.30.0.0_Store_Test/
>             ModManager.App_0.30.0.0_x64_Store.msixbundle
> Size      : 117.7 MB (123,395,264 bytes)
> SHA-256   : 391E2BE223AAF827470D04867089106AAA79EFC6D21EC29921724BAA618515DD
> Version   : 0.30.0.0            (application x64)
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 4364 passing (Core)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> ```
>
> **Size:** 117.7 MB, against 87.9 MB for 0.29.0.0. The agent tool (78.1 MB uncompressed, file version 0.30.0.0)
> compresses to about 30 MB. Expected, not a regression. Re-read the identity and hash after any rebuild.

## Before upload: the packaged-build smoke

**Case 1 passed 2026-12-06** on a throwaway identity from master `5564db4` (see `docs/smoke-tests/pending.md`). Between
`5564db4` and the release commit `4b00c7a` only docs changed, so it stands for this bundle. The original plan, for
reference: Run `C:\Users\estev\LabShare\626-agent-tool-clean-account-test.md` on a clean Windows
account: install, add Elden Ring, Set up, then probe. Check:
- the launcher's `--data-root` is the package LocalCache folder;
- `get_server_info` reports it;
- `list_games` returns the test game;
- `set_mod_enabled` on unacknowledged Elden Ring is refused and moves nothing.

Then repeat the 0.29.0.0 throwaway-identity launch check on the real bundle: it launches from the package, and no chip
misfires on a healthy Elden Ring.

Already run, on the Store build run unpackaged (2026-12-06): Set up and Remove; case 2, an update while a held copy
stays whole and is pruned on the next start; case 3, the GitHub flavor; and case 4's write path on ACE COMBAT 8.

**Not covered by any of it:** a PC without .NET 10. The Store package is framework-dependent, as every Store version
before it has been, and certification has launched each one. Logged; waiting for a report rather than a test.

## What's new in this version

Paste [`store/whats-new-0.30.0.txt`](store/whats-new-0.30.0.txt), opening with the `Version 0.30.0` header (893
characters, limit 1,500).

## Short description, description, product features

Unchanged. Reuse the 0.27.0 files in `docs/store/`; keywords stay as the console holds them.

The product feature list is at the Store's 20-item limit. An agent tool line would mean cutting one, so it's left
out this release; what's new carries it.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.30.0.0.md`](store/reviewer-letter-0.30.0.0.md). If case 1
hasn't passed, edit its VERIFICATION paragraph first (see that file's footnotes).

## Privacy

`PRIVACY.md` already covers the agent tool: where it's copied, that it makes no network connections, and how to
remove it. Nothing to change in Partner Center.

## Screenshots

The seven published screenshots carry forward unchanged.

## Store half of the release

As 0.29.0.0:
1. Copy into `store-listing-console/apps/mod-launcher/copy/` and set the config to `0.30.0.0`.
2. Plan, apply (the API creates the submission; the owner's upload fails without it), captions, verify.
3. The owner does Packages and Notes for certification, then verify again.
4. Commit from the console.

Publish the GitHub release `v0.30.0` (a draft, with notes) only once the public catalog serves 0.30.0.0, and retitle
it "v0.30.0 — Live on the Microsoft Store".
