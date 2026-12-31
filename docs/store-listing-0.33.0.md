# Microsoft Store submission: 0.33.0.0 (desktop icons)

> **Este commits and submits the Store release himself.**
>
> **A desktop-icons release.** The Store is on 0.32.0.0. This submission carries 0.33.0: desktop icons that start a
> game modded or vanilla, with no 626 window unless 626 needs the person (PR #519). It also carries three fixes: "Play
> this" starts ACE COMBAT 8 correctly (PR #514), a theme named in Russian or Chinese no longer overwrites another, and
> a saved language that cannot open no longer stops 626 at start (PR #516). YamlDotNet is 18.1.2 for
> GHSA-r5w3-c3gf-w53h.
>
> - **One new manifest extension:** `uap10:Protocol Name="mod626"`. It is the manifest's first protocol.
> - No new capability, no new endpoint and no new data. Nothing new about anti-cheat.
>
> **Package to upload:** built 2026-12-30 from `chore/release-0.33.0` (master `d1d5e1ed` plus the version bump), with
> `-c Store -p:Platform=x64 -p:Version=0.33.0.0`. Identity, version, capability and the protocol were read out of the
> bundle's inner `AppxManifest.xml`.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.33.0.0_Store_Test/
>             ModManager.App_0.33.0.0_x64_Store.msixbundle
> Size      : 120.2 MB (126,026,378 bytes)
> SHA-256   : 8F8AB2F6825D23522C7B8ACF25411B0575F8B56E120A256B0F480CAC8ABE49C4
> Identity  : 626LabsLLC.626ModLauncher, Version 0.33.0.0, x64
> Manifest  : one uap10:Protocol, mod626 (Parameters "%1"); rescap runFullTrust only
> Languages : en-US, de-DE, ru-RU, zh-Hans (scripts/check-store-languages.ps1 OK against the bundle)
> Seal      : OK - plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 7764 passing, 2 skipped (Core, Release)
> ```
>
> **Size:** 120.2 MB, the same as 0.32.0.0. Re-read the identity and hash after any rebuild.

## What to check in the manifest

- **Extension:** one `uap10:Extension Category="windows.protocol"` with `Protocol Name="mod626" Parameters="%1"`.
- **Namespace:** `uap10` is in `IgnorableNamespaces`. `MinVersion` stays `10.0.17763.0`.
- **Older Windows:** on a build older than the one `uap10` needs, the protocol does not register. Desktop icons then
  do nothing. The rest of 626 works.
- **Capability:** `runFullTrust` only, as in every version since the first.

## Before upload

- **Privacy page:** unchanged. No new host, no new data.
- **Icons are user-created:** the smoke run must make an icon from the Play menu on the Store build, click it, and
  see the game start with no 626 window. Not yet run on a packaged build.

## What's new in this version

Paste [`store/whats-new-0.33.0.txt`](store/whats-new-0.33.0.txt) (594 characters). The translated What's new for de,
ru and zh-hans is in `store/listing/`. Run the translation gate on the three new `whatsNew` pairs before the listing
apply: `listing-translations.json` is regenerated for 0.33.0.0, and the other 18 pairs are unchanged and already
approved.

## Short description, description, product features

Unchanged from 0.32.0.

## Certification notes

Paste the letter block of [`store/reviewer-letter-0.33.0.0.md`](store/reviewer-letter-0.33.0.0.md). The same letter
is below.

```text
Hello reviewer,

Thank you for your time on version 0.33.0.0. Certification last saw
version 0.32.0.0. The headline change of this update is in the
manifest, so this letter starts there.

1. THE MANIFEST GAINS ONE EXTENSION: A URI SCHEME HANDLER.

   The package declares uap10:Protocol for the scheme "mod626". It is
   the first protocol the manifest declares. It backs one feature:
   desktop icons that the user makes.

   The link has one shape:

     mod626://play/<game id>?mode=modded
     mod626://play/<game id>?mode=vanilla

   It carries a game id and a mode, and nothing else. It carries no
   file path, no command, no argument for a program and no address
   to fetch. The app downloads nothing because of a link. The app
   rejects any link longer than 2048 characters, any other host or
   path, any other query value, and any link it cannot read. A link
   for a game the app no longer manages shows a notice. A link the
   app cannot read shows a notice and changes nothing.

2. THE LINK IS USER-CREATED ONLY.

   The app registers no link on the desktop by itself. The user
   makes an icon from the Play button menu of a game, with
   "Make desktop icons...". The icon is an ordinary shortcut file
   that opens the link. The user removes it by deleting the file;
   there is nothing else to undo. No web page, message or other
   program has a link to offer: a link from outside is handled
   exactly like one from an icon, and it can only name a game the
   user has already added and one of two states.

3. WHAT A CLICK DOES.

   The app puts the named game in the named state, the same way its
   Play button does, then starts the game. It runs with its window
   hidden. It shows its window only when it needs the user: a
   ban-risk acknowledgment, a Patch Day question, a game that is
   already running, a busy app, or a game it does not know. The
   ban-risk acknowledgment is never skipped, and "Play vanilla"
   still always starts through the store client with anti-cheat on.

4. THE OS FLOOR DOES NOT MOVE.

   The uap10 namespace is declared ignorable. MinVersion stays at
   10.0.17763.0. On a Windows build older than the one uap10 needs,
   the scheme does not register and desktop icons do nothing. The
   rest of the app works as before.

5. OTHER CHANGES IN THIS UPDATE.

   Three bug fixes and one library update. None of them changes
   what the app can reach or do.
   - A launch option the user picks from the Launch options list
     now carries the same environment settings as the default
     launch, so one game that needed them starts correctly.
   - A theme named in Russian or Chinese no longer overwrites
     another saved theme.
   - If the language the user chose cannot open its window, the
     app falls back to the Windows language instead of failing
     to start.
   - The YAML parsing library is updated to 18.1.2 for a published
     security advisory (GHSA-r5w3-c3gf-w53h).

ANTI-CHEAT

Nothing changed. The launches named in our 0.28.1.0 letter remain
the only ones that start a game without its anti-cheat. The app does
not modify, disable, remove or replace anti-cheat software or its
files.

NETWORK AND PRIVACY

Nothing changed. No new host, no telemetry, no analytics and no
account of our own. The link handler makes no request.

WHAT THIS DOES NOT ADD

- No new capabilities. runFullTrust remains the only one declared.
- One new manifest extension, the mod626 protocol, described above.
- No new data collection.
- No runtime code loading.

WHY runFullTrust IS STILL REQUIRED

Unchanged from previous submissions. The app manages mod files inside
game installation folders chosen by the user, outside any sandboxed
location, edits the load-order file those games read, launches games
through the user's store clients or the game's own executable, and
reads store install records from the local machine.

VERIFICATION

The submitted package was checked with a build-time seal script that
reads the compiled binaries, including the agent tool, and asserts
that no runtime code-loading mechanism and no anti-cheat disabling
mechanism is present, and that the Nexus integration is compiled in.
The manifest was read out of the bundle: one protocol, mod626.

The link parser and the click path are covered by the automated test
suite.

Thank you again.
```

## Screenshots

The published screenshots carry forward unchanged. Optional: one of the **Make desktop icons** dialog.

## Store half of the release

As 0.32.0.0:
1. Copy the listing sheets into `store-listing-console/apps/mod-launcher/copy/` and set the config to `0.33.0.0`.
2. Plan, apply, captions, verify.
3. The owner does Packages and Notes for certification, then verify again.
4. Commit from the console.

Publish the GitHub release `v0.33.0` only once the public catalog serves 0.33.0.0, then run
`pwsh scripts/verify-published.ps1 0.33.0`.
