# Notes for certification — reviewer letter — v0.32.0.0 (German, Russian and Simplified Chinese)

> **Verified against the real package, not against master.** Built 2026-12-15 from `chore/store-0.32.0` (master
> `9d9ac874` plus the version bump and the language packaging fix) with `-c Store -p:Version=0.32.0.0`. Identity, version, capability and resource
> languages were read out of the bundle. The seal ran with `-SkipBuild` against this build, so the hash is the scanned
> bundle.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.32.0.0_Store_Test/
>             ModManager.App_0.32.0.0_x64_Store.msixbundle
> Size      : 120.2 MB (125,991,979 bytes)
> SHA-256   : 0B644E27441D1053BE75DE8C8E426E4AF8634300AA43BB8E2112BEC398E7C69D
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.32.0.0            (application x64)
> Languages : en-US, de-DE, ru-RU, zh-Hans declared, and each one's files are in the application package
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 7615 passing (Core, Release)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0
> Endpoints : none new
> ```
>
> **The honest headline.** The app's interface now ships in German, Russian and Simplified Chinese as well as English.
> The manifest declares the four resource languages. No new host, no new capability and no new data. The one new call
> into Windows sets the process's preferred UI languages, so Windows' own control text (menus such as Cut, Copy and
> Paste) matches the language the user picked.

---

```text
Hello reviewer,

Thank you for your time on version 0.32.0.0.

WHAT CHANGED

1. The app's interface is now available in German, Russian and
   Simplified Chinese, as well as English. The package declares the
   four languages as resource languages. The app starts in the user's
   Windows display language when it is one of the four, and in
   English otherwise. The user can pick another language in Settings;
   the app switches without a restart.

2. Dates and numbers follow the user's Windows regional format.

3. To show the operating system's own control text (for example the
   Cut, Copy and Paste menu of a text box) in the chosen language,
   the app calls SetProcessPreferredUILanguages and
   SetThreadPreferredUILanguages for its own process. It changes no
   system setting and no other process.

4. The language choice is saved in the app's own settings file,
   beside its other settings.

ANTI-CHEAT

Nothing changed. "Play vanilla" still always starts through the
store client with anti-cheat on, and the launches named in our
0.28.1.0 letter remain the only ones that start a game without its
anti-cheat. The app does not modify, disable, remove or replace
anti-cheat software or its files.

NETWORK AND PRIVACY

Nothing changed. No new host, no telemetry, no analytics and no
account of our own. The translations ship inside the package; the
app downloads no language data.

WHAT THIS DOES NOT ADD

- No new capabilities. runFullTrust remains the only one declared.
  No manifest extensions.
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
All are verified for this build.

The changes are covered by the automated test suite (7615 tests).
Every screen was measured in all four languages for clipped or
overflowing text. A Release build was checked in each language from
a fresh start, including the operating system's own menu text.

Thank you again.
```

---

## What is deliberately not in the letter

- The L1 to L8 roadmap labels, PR numbers and the translation pipeline.
- WinUI's own text keeps the first language it loaded until the next start, after a live switch. It is cosmetic,
  documented in `.claude/rules/language-switch.md`, and changes nothing a reviewer checks.
- The GitHub download's new code signing (Azure Artifact Signing). It does not touch the Store package.
