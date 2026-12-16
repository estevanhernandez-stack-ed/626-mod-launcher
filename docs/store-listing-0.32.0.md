# Microsoft Store submission — 0.32.0.0 (German, Russian and Simplified Chinese)

> **A language release.** The Store is on 0.31.0.0. This submission carries 0.32.0: the app in German, Russian and
> Simplified Chinese beside English, with a live switch in Settings (L2 to L8a, #470 to #505, and #508), dates and
> numbers in the Windows region, and every screen measured in all four languages (#504).
> - No new endpoint, capability, manifest extension or data, and nothing new about anti-cheat.
> - New: the package declares four resource languages. A new Windows call sets 626's own preferred UI languages.
>
> **Package to upload:** built 2026-12-15 from `chore/store-0.32.0` (master `9d9ac874` plus the version bump and the
> packaging fix below), with `-c Store -p:Version=0.32.0.0`. Identity, version, capability and languages were read out
> of the bundle; the seal is OK.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.32.0.0_Store_Test/
>             ModManager.App_0.32.0.0_x64_Store.msixbundle
> Size      : 120.2 MB (125,991,979 bytes)
> SHA-256   : 0B644E27441D1053BE75DE8C8E426E4AF8634300AA43BB8E2112BEC398E7C69D
> Version   : 0.32.0.0            (application x64)
> Languages : en-US, de-DE, ru-RU, zh-Hans (scripts/check-store-languages.ps1 OK against the bundle)
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 7615 passing (Core, Release)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0
> ```
>
> **Size:** 120.2 MB, against 117.8 MB for 0.31.0.0. Re-read the identity and hash after any rebuild.

## The packaging trap this release found

The first 0.32.0.0 build declared **en-US only** and held no German, Russian or Chinese files. The bundling step split
each language but en-US out for a resource pack, made none, and dropped the files. The old
`check-store-languages.ps1` read the intermediate `ForBundle` manifest, which still listed all four, and passed.

- Fix: `AppxBundleAutoResourcePackageQualifiers` = `Scale|DXFeatureLevel` in the Store build, so languages stay in the
  application package.
- The check now reads the bundle: the inner manifest's languages, and for each language Core's table and WinUI's
  `.mui` files. It failed on the first build (7 gaps) and passes on this one.
- The App's own table was read out of the packaged `resources.pri` (`makepri dump`): each key has en-US, de-DE, ru-RU
  and zh-Hans candidates.

## Before upload

- **Privacy page:** unchanged. No new host.
- **Language check:** the Release build passed in each language from a fresh start (`scripts/check-release-languages.ps1`,
  PR #508). The packaged build was not installed and run; its contents were read out of the bundle.

## What's new in this version

Paste [`store/whats-new-0.32.0.txt`](store/whats-new-0.32.0.txt) (391 characters). The translated What's new for
de, ru and zh-hans is in `store/listing/`, approved by the translation gate (21 of 21, PR #509).

## Short description, description, product features

The English long description gained the language line (PR #509). The rest is unchanged. All four listings come from
`docs/store/listing/`.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.32.0.0.md`](store/reviewer-letter-0.32.0.0.md).

## Screenshots

The published screenshots carry forward unchanged.

## Store half of the release

As 0.31.0.0:
1. Copy the listing sheets into `store-listing-console/apps/mod-launcher/copy/` and set the config to `0.32.0.0`.
2. Plan, apply (the API creates the submission; the owner's upload fails without it), captions, verify.
3. The owner does Packages and Notes for certification, then verify again.
4. Commit from the console.

Publish the GitHub release `v0.32.0` (signed now, through Azure Artifact Signing) only once the public catalog serves
0.32.0.0, retitle it "v0.32.0 — Live on the Microsoft Store", then run `pwsh scripts/verify-published.ps1 0.32.0`.
