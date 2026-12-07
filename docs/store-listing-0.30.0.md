# Microsoft Store submission — 0.30.0.0 (the agent tool)

> **A feature release, one GitHub release.** The Store is on 0.29.0.0. This submission carries 0.30.0: the agent
> tool in the package (`mcp\ModManager.Mcp.exe`), Settings → Agent tool (Set up, the copyable command and JSON,
> Remove), the startup refresh that moves a set-up copy to a new version, and the refusal on account folders Claude
> can't start from.
> - No new capability, manifest extension, endpoint or data, and nothing new about anti-cheat.
> - **New:** a second executable in the package, and user-clicked writes to `%USERPROFILE%\.626modlauncher\`.
>
> **Package to upload:** not built yet. Drafted 2026-12-06 against master `212e3e1`.

## Before building

1. **Bump `Package.appxmanifest`'s `Identity Version` to `0.30.0.0`** (`-p:Version` doesn't set it), then build and
   seal per `docs/release-msstore.md`. The seal line must end "(app and agent tool)".
2. Fill the package block in `store/reviewer-letter-0.30.0.0.md` from the built bundle.
3. **Bundle size:** expect about 118 MB, against 87.9 MB for 0.29.0.0. A Store build from master on 2026-12-06 came to
   117.7 MB: the 82 MB self-contained agent tool compresses to roughly 30 MB. Expected, not a regression.

## Before upload: the packaged-build smoke

**Case 1 passed 2026-12-06** on a throwaway identity from master `5564db4` (see `docs/smoke-tests/pending.md`). Re-run
it on the release bundle only if the agent tool's code changed since. The original plan, for reference: Run `C:\Users\estev\LabShare\626-agent-tool-clean-account-test.md` on a clean Windows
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
