# How to ship a release

> Internal doc — the audience is whoever's pushing the next tag. Not for the public README.

## TL;DR — the happy path

```bash
# from a clean master, tests green
git tag v0.2.0
git push origin v0.2.0
```

CI builds, packs Velopack, uploads a **DRAFT** GitHub Release with every artifact attached. Open the draft, review, write release notes in the body, click **Publish**. Auto-update rolls out to existing installs within 24 hours (debounced).

That's it.

## What CI does

The workflow (`.github/workflows/release.yml`) fires on any `v*.*.*` or `v*.*.*.*` tag push:

1. **Restore + test** the Core suite (`dotnet test tests/ModManager.Tests/ModManager.Tests.csproj`). A red test fails the release.
2. **Fetch prior release** so `vpk` can compute a delta against the previous `*-full.nupkg`. First-ever release tolerates the 404.
3. **Build Velopack release** via `scripts/build-velopack-release.ps1`. Self-contained .NET 10 publish → `vpk pack` → installer + nupkgs + manifest under `dist/release/`.
4. **Upload artifacts** as a 30-day GitHub Actions artifact (audit trail).
5. **Push to GitHub Releases** as a DRAFT. You review the draft, write notes, click Publish.

To auto-publish without the draft step, use **Actions → Release → Run workflow** with `publish: true`. Always works from a tag.

## Versioning

- 3-part SemVer (`0.2.0`) or 4-part (`0.2.0.0`) — both accepted.
- The 4th segment becomes the `AssemblyVersion`. Velopack uses 3-part (`packVersion`) — the script strips the 4th automatically.
- Pre-releases: tag normally, then in the **Run workflow** UI tick `pre: true`. Marks the GitHub Release as Pre-release.

## Auto-update mechanics

- Every shipping build is installed via `626ModLauncher-win-Setup.exe`. Velopack scaffolds a per-user install under `%LOCALAPPDATA%\626ModLauncher\`.
- On launch, `UpdateChecker` (see `src/ModManager.App/Services/UpdateChecker.cs`) pings `releases.win.json` on the GitHub Releases page. Debounced to once per 24 hours via a stamp file at `%LOCALAPPDATA%\ModManagerBuilder\last-update-check.txt`.
- v1 cut: detected updates are recorded on `UpdateChecker.AvailableVersion` but not auto-downloaded. Wire the toolbar "Update available" indicator + download + apply-on-restart through this same service when the UI lands.
- Dev runs (`bin/Debug`) and portable zips don't auto-update — `UpdateManager.IsInstalled` is `false` and the check exits cleanly.

## Code signing and SmartScreen

Since 2026-12-15, CI signs the Velopack download through Azure Artifact Signing as 626Labs LLC. `vpk pack --azureTrustedSignFile` signs Setup.exe, `ModManager.App.exe` and the updater. The release job then checks all three and fails if any is unsigned or signed by another name, because vpk can skip signing without an error.

The job runs in the GitHub environment `release`. Only `master` and `v*` tags can use it. It signs in to Azure with GitHub OIDC, so no secret is stored. These environment variables must be set: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `SIGNING_ENDPOINT`, `SIGNING_ACCOUNT`, `SIGNING_PROFILE`, `SIGNING_RESOURCE_GROUP` and `CERT_SUBJECT`. The Azure app registration needs a federated credential for this repo's `environment:release` subject and the Artifact Signing Certificate Profile Signer role.

To prove signing without releasing, run the workflow from `master` with `upload=false`. The run builds, signs and checks. It keeps the files only as an Actions artifact, and it skips the GitHub upload and the NuGet publish.

A local `scripts/build-velopack-release.ps1` run without `-SignFile` gives unsigned output. Use it for local tests only, never for a release.

A signed file can still trigger SmartScreen ("Windows protected your PC") until the publisher builds download reputation. The fix is **More info → Run anyway**.

For the Microsoft Store path (which signs through Microsoft + bypasses SmartScreen), see the agent-access design sketch's adjacency notes — that's a separate flow, not blocking on it.

## Smoke locally before tagging

Before the first tag of a new version, run the script by hand to make sure the Velopack pack succeeds with the current build:

```pwsh
# from repo root
dotnet tool install -g vpk  # one-time
pwsh scripts/build-velopack-release.ps1 -Version 0.2.0
```

Check `dist/release/` — you should see:

- `626ModLauncher-win-Setup.exe` — the installer
- `626ModLauncher-0.2.0-win-full.nupkg` — full payload
- `releases.win.json` — auto-update manifest

(Delta nupkgs only appear from release #2 onward — first release has no prior to diff against.)

Run the Setup.exe on a clean Windows install (or a VM, or another user account). It should land in **Start → 626 Mod Launcher**, write nothing outside `%LOCALAPPDATA%\626ModLauncher\`, and uninstall cleanly via the standard Add/Remove Programs.

## Confirm it is live everywhere

After the Store update is live and the GitHub Release is published (Store-first), one command checks every channel:

```powershell
pwsh scripts/verify-published.ps1 0.31.0
```

It reads the Store's public catalog (the version it serves, and the architectures: x64 by default, since the bundle is
x64 only), GitHub's Latest release and its "Live on the Microsoft Store" title, the Velopack feed installed Setup
builds update from, the Setup link (HEAD only) and the privacy page. Plain HTTPS, no sign-in. Exit 0 means every check
passed; 1 names the ones that didn't. Partner Center's "accepted" can come before the catalog serves the update, so
run this before calling a version live.

## Things that can go wrong

- **`vpk pack failed`** — usually a publish output issue. Check `dist/publish/` exists and has `ModManager.App.exe`. The publish step bundles VC++ runtime + trims WinUI MUI + strips the AI runtime via csproj targets; those should run automatically.
- **File-copy MSB3027 errors** during local build — the running app holds the DLL. Kill it (`Stop-Process -Name ModManager.App -Force`) and re-run.
- **CI test step fails** — run `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj` locally with the same arguments. Don't merge without green Core.
- **Velopack reports "not installed" in dev** — expected. The auto-updater only runs against installed builds.

## Game-definition feed (separate concern)

The signed game-definition feed (`games-manifest.json`) is **not** built by this pipeline. It's built and signed by CI in the separate **626-game-manifest** repo — on a weekly schedule and whenever `overrides/` changes — then published for the launcher to fetch at startup. A launcher release and a feed publish are independent: a new game on a known engine ships as a data PR to the feed repo, no app tag required.

For the feed build, signing, go-live steps, and the `MANIFEST_SIGNING_KEY` secret, see `docs/manifest-feed-runbook.md`.

## Channel split (future)

Today: one channel (`win-x64`), tag-driven, auto-update from public GitHub Releases. When the Store path lights up, the MSIX flow runs in parallel and the in-app updater knows to skip when running as MSIX (the Store handles updates).
