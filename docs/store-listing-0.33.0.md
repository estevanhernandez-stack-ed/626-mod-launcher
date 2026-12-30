# Microsoft Store submission: 0.33.0.0 (desktop icons). DRAFT

> **Draft.** Este commits and submits the Store release himself. Nothing here is verified against a built package yet.
> Fill the package block after `-c Store -p:Version=0.33.0.0`, and read identity, version, capability and the manifest
> extension out of the bundle.
>
> **A one-feature release.** The Store is on 0.32.0.0. This submission carries 0.33.0: desktop icons that start a game
> modded or vanilla, with no 626 window unless 626 needs the person.
> - **One new manifest extension:** `uap10:Protocol Name="mod626"`. It is the manifest's first protocol.
> - No new capability, no new endpoint and no new data. Nothing new about anti-cheat.
>
> **Package to upload:** to be built from `feat/outside-activation` once merged.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.33.0.0_Store_Test/
>             ModManager.App_0.33.0.0_x64_Store.msixbundle
> Size      : TBD
> SHA-256   : TBD
> Version   : 0.33.0.0            (application x64)
> Languages : en-US, de-DE, ru-RU, zh-Hans (scripts/check-store-languages.ps1, against the bundle)
> Seal      : TBD (plugin loader + EAC-disable absent; Nexus compiled in)
> Tests     : TBD
> ```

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

Draft (add `store/whats-new-0.33.0.txt` and the translations when the text is approved):

```text
Version 0.33.0

• Desktop icons. Open the arrow on a game's Play button and choose Make desktop icons. Click an icon and 626 puts the game in Modded or Vanilla and starts it, with no window. 626 opens only when it needs you, such as a ban-risk question or a game that is already running.
```

## Short description, description, product features

Unchanged from 0.32.0.

## Certification notes

Paste the block between the fences. Save it as `store/reviewer-letter-0.33.0.0.md` with the package block above when
the build is verified.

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
