# Notes for certification: reviewer letter, v0.33.0.0 (desktop icons)

> **Verified against the real package, not against master.** Built 2026-12-30 from `chore/release-0.33.0` (master
> `d1d5e1ed` plus the version bump) with `-c Store -p:Platform=x64 -p:Version=0.33.0.0`. Identity, version, capability
> and the protocol were read out of the bundle's inner `AppxManifest.xml`. The seal ran with `-SkipBuild` against this
> build's output.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.33.0.0_Store_Test/
>             ModManager.App_0.33.0.0_x64_Store.msixbundle
> Size      : 120.2 MB (126,026,378 bytes)
> SHA-256   : 8F8AB2F6825D23522C7B8ACF25411B0575F8B56E120A256B0F480CAC8ABE49C4
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.33.0.0            (application x64)
> Languages : en-US, de-DE, ru-RU, zh-Hans declared, and each one's files are in the application package
> Capability: runFullTrust, the only one declared
> Extension : one uap10:Protocol, mod626 (Parameters "%1"), the manifest's first protocol
> Seal      : OK - plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 7764 passing, 2 skipped (Core, Release)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0
> Endpoints : none new
> ```
>
> Paste the block below into **Notes for certification**.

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
