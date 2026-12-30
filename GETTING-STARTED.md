# Getting started with 626 Mod Launcher

626 manages mods for the PC games you already own. It turns mods on and off without deleting anything:
turning one off sets it aside (usually by moving its files to a holding folder), and turning it back on puts it back.

## Install

Get it from the **[Microsoft Store](https://apps.microsoft.com/detail/9N53V6RRJK95)**. It's signed, it installs with
no warnings, and it updates itself.

The GitHub build does everything the Store build does, plus two extras: an anti-cheat on/off switch for games that
allow offline play, and add-ons downloaded from 626's own feed. See [Other ways to install](#other-ways-to-install).

## Your first ten minutes

1. **Add a game.** The Library already lists the games 626 found on your PC. Press **Start managing** on one, or
   **+ Game** for one it didn't find. [Adding a game](docs/guide/adding-a-game.md)
2. **Get a mod.** Download one from Nexus Mods or CurseForge. On Nexus you need a free account; press **Manual
   download** and save the file anywhere, such as your Downloads folder. You'll get a `.zip`, `.7z` or `.rar` file.
   [Your first mod](docs/guide/your-first-mod.md)
3. **Drop it on the window.** 626 works out where it goes and turns it on (on the riskiest games for online play, it
   asks you first).
4. **Play.** Press the launch button at the top of the game; its label starts with **Play**. To try the game without
   mods, press the arrow on its right half and choose **Play vanilla (no mods)**.
   [Turning a mod off](docs/guide/turning-mods-off.md)

Two things are worth knowing before you play online:

- A red **BAN RISK** chip means modding the game for online play can get your account banned. 626 never turns
  mods on for you, and on the riskiest games it asks first.
  [What the BAN RISK chip means](docs/guide/ban-risk.md)
- A row tagged **LOADER** is what makes the game load mods at all. Turning it off turns every mod off.
  [What a loader is](docs/guide/loaders.md)

626 shows a one-time tip at each of these moments. **Got it** hides a tip for good. The gear icon (Settings) at the top right, then **Show
tips again**, brings them all back. **Help and guide** in the game's **⋯** menu (Game options, at the top) opens this
page.

## Play from your desktop

Want a game to start in one click, modded or vanilla? Open the arrow on the game's Play button and choose **Make desktop icons...**. Pick Modded, Vanilla or both, and 626 puts them on your desktop.

Click one and 626 puts the game in that state and starts it, with its window hidden. If it needs you (a ban-risk acknowledgment, a Patch Day question, the game already running), the window opens and asks. To remove an icon, delete the file from your desktop. Nothing else to undo.

## When something goes wrong

Turn off the mod you added last. If that doesn't do it, **Play vanilla (no mods)**, restore points and a reset that
keeps your mods are all a step away. [Getting your files back](docs/guide/getting-your-files-back.md)

## Where your stuff lives

- **626's own records** (your games, settings, restore points): `%APPDATA%\ModManagerBuilder\` for the GitHub build.
  The Store build keeps the same folder inside its app package, under
  `%LOCALAPPDATA%\Packages\626LabsLLC.626ModLauncher_…\LocalCache\Roaming\ModManagerBuilder\`.
- **Each game's mod state** (mods you turned off, profiles, snapshots): a `_626mods` folder next to the game's
  library, for example `C:\Program Files (x86)\Steam\_626mods\<game>`, unless you picked a different data folder for
  that game.
- Turning mods on and off never deletes anything and never goes online.

## If something looks off

| What you see | What's going on |
|---|---|
| No mods listed | The game's mod folder may be wrong. In the game's **⋯** menu, **Check setup…** shows what 626 expected and what it found. |
| A mod "disappeared" after you turned it off | It moved, it wasn't deleted. Turn it back on to put it back. |
| A mod's switch is greyed out | Another mod manager, such as Vortex, manages that folder, so 626 leaves it alone. |
| The launch button does nothing | In the game's **⋯** menu, open **Check setup…**, then **Edit setup…**, and check the Steam App ID and the game folder. |

## Other ways to install

- **GitHub installer:** download `626ModLauncher-win-Setup.exe` from the [latest release](https://github.com/estevanhernandez-stack-ed/626-mod-launcher/releases/latest)
  and run it. It updates itself from GitHub.
- **Portable:** download `626ModLauncher-win-Portable.zip` from the same page, unzip the whole folder anywhere, and run
  `ModManager.App.exe` from inside it. Nothing to install, and no .NET needed.

Both GitHub builds are signed by 626Labs LLC since v0.32.0. Until the signature builds a reputation, the first launch can
still show "Windows protected your PC". That's SmartScreen being careful with a new publisher, not a virus: check that
it names 626Labs LLC, then click **More info** and **Run anyway**.

Found a bug, or a game that doesn't fit? [Open an issue on GitHub](https://github.com/estevanhernandez-stack-ed/626-mod-launcher/issues).
That's how this gets better.
