# Store listing — English (en-us), the source for every translation

> The English source the per-language sheets are translated from, and what
> `scripts/export-listing-translations.py` reads. Poured 2026-12-13 from the published listing (store-listing-console
> `apps/mod-launcher/copy/listing-copy.md`, verified against submission 1152921505702692293), with ONE addition: the line
> saying the app's interface is in English, in the long description. A translated listing for an English-only app has to
> say so, and the translation gate requires that line in every language, so the English carries it too.
> Product nouns that stay in English in every language: 626 Mod Launcher, 626Labs, Nexus Mods, Nexus, Steam, EA app,
> Bethesda, INI. File extensions (.zip, .7z, .rar) stay as written.

## Short description (≤270 chars)

```
A native mod manager for the PC games you already own. Drop in a mod and it works out where it goes; turn mods on and off without deleting anything; browse Nexus without leaving the app; back your whole setup up and move it to another PC.
```

## Long description (≤10000 chars)

```
626 Mod Launcher is a native Windows mod manager for the games on your own machine. It is built on one rule: your files are yours. Nothing it does is one-way.

You drop a mod onto the window - a .zip, .7z, .rar, or a loose folder - and it works out what the mod actually is and where it belongs for that game's loader, instead of dumping files and hoping. Turning a mod off moves it aside to a holding area; it never deletes it. Replacing a file snapshots the original first. Every change is written safely and can be undone. And if you remove a game from the launcher, the folder still holding its files does not go quiet - Settings lists it, so you can look inside it, save a copy of it, or clear it out yourself.

Sign in with your Nexus Mods account and you can browse a game's mods inside the launcher - sorted, filterable, and marked with what you already have - see which of your installed mods have a newer version and go straight to the page to get it, and endorse the ones you are using. Downloading still happens on the Nexus website, in your browser, under your own account.

When you move to a new PC - or reinstall Windows on this one - you can put your whole setup in one file: every game's mods, saves and settings. Open that file on the new machine and it tells you what is inside and how much of it that machine can already use, before anything is restored. You choose what goes back, game by game. Games you have not reinstalled yet wait their turn, and their mods land wherever you install the game. Nothing is deleted putting a backup back, and sign-in tokens are left out of it.

What it does

- Reads your installed games (Steam libraries and the EA app detected automatically) and manages each one's mods in one place.
- Offers every game it knows how to set up when you add one, with the ones already on your machine first - and a game does not have to be on Steam to be one of them.
- Installs mods by reading the archive first, then placing files where the game's loader expects them - engine-aware, not one-size-fits-all.
- Turns mods on and off reversibly - disabling moves files to a holding folder, never deletes, never overwrites a copy it is already holding, and never turns off the game's own files.
- Plays a game without mods when you want: every mod steps aside, the game starts through its store with its anti-cheat on, and your mods come back exactly as they were when you say so.
- Warns you on the day a game updates past your mod loader, before you press Play, and takes a restore point of that game before you choose anything.
- Manages load order for the loaders that care about it, and undoes its own renaming. A Bethesda game's plugins are never renamed.
- Browse Nexus Mods inside the launcher, and jump to the mod page when you want to download.
- Tells you which of your installed mods have a newer version, across every game at once, and opens that mod's page when you want it.
- Shows what needs your attention about a game in one row, worst first - ban risk, missing prerequisites, outdated loaders, setup problems, game updates.
- Installs a mod's missing prerequisite from an archive you already have, instead of leaving you on a downloads page.
- Finds mods you installed by hand and adopts them, so an existing setup does not have to be rebuilt.
- Leaves folders another mod manager is already looking after alone, and tells you that it has.
- Lists the mod folders a removed game left behind, and lets you show one, save a copy of it, or remove it - removing asks first and names what it deletes.
- Snapshots your save files before you experiment, and restores them when you want to go back.
- Edits mod config and INI files with a built-in editor that keeps a previous version you can restore.
- Saves your current set of mods as a profile, so you can switch between setups.
- Keeps restore points of your whole setup, so a bad afternoon is one click away from undone.
- Backs up every game's mods, saves and settings into one file, and puts back the parts you choose.
- Warns you before enabling mods or changing a save on games that carry a ban risk, so an experiment doesn't cost you an account - and says plainly when it does not manage a game's mods at all.
- Themes the whole app to taste.

Who it's for

People who mod the games they paid for and want a tool that treats those files with respect - no silent deletes, no half-finished installs, no mystery about what changed. If you have been burned by a manager that left a game folder in pieces, this one is built to never do that.

What it is not

It does not host, bundle, or distribute anyone else's work. Browsing Nexus Mods shows you their catalogue and sends you to their site to download, using your own account; no mod files or game content are ever shipped with this app, and no code is downloaded to run inside it. You bring the mods you already have, or fetch them yourself, and it manages them on your machine.

The app itself is in English: its menus, settings and messages have not been translated yet.

626 Mod Launcher is made by 626Labs.
```

## Product features (20 entries, ≤200 chars each)

```
Reads your installed games (Steam libraries and the EA app detected automatically) and manages each one's mods in one place - a game does not have to be on Steam.
Installs mods by reading the archive first, then placing files where the game's loader expects them - engine-aware, not one-size-fits-all.
Turns mods on and off reversibly - disabling moves files to a holding folder, never deletes, never overwrites a copy it is holding, and never turns off the game's own files.
Manages load order for the loaders that care about it, and undoes its own renaming. A Bethesda game's plugins are never renamed.
Plays a game without mods in one click - every mod steps aside, the game starts with its anti-cheat on, and your mods come back when you say.
Snapshots your save files before you experiment, and restores them when you want to go back.
Edits mod config and INI files with a built-in editor that keeps a previous version you can restore.
Saves your current set of mods as a profile, so you can switch between setups.
Keeps restore points of your whole setup, so a bad afternoon is one click away from undone.
Warns you before enabling mods or changing a save on games that carry a ban risk, so an experiment doesn't cost you an account.
Browse Nexus Mods inside the launcher - sorted, filterable, and marked with what you already have. Get opens the mod page to download.
Tells you which of your installed mods have a newer version on Nexus, across every game at once, and opens that mod's page when you want it.
Endorse the mods you are using without leaving the app.
Shows what needs your attention about a game in one row, worst first - ban risk, missing prerequisites, outdated loaders, setup problems, game updates.
Installs a mod's missing prerequisite from an archive you already have, instead of leaving you on a downloads page.
Finds mods you installed by hand and adopts them, so an existing setup does not have to be rebuilt.
Leaves folders another mod manager is already looking after alone, and tells you that it has.
Lists the mod folders a removed game left behind - show one, save a copy of it, or remove it. Removing asks first and names what it deletes.
Backs up every game's mods, saves and settings into one file, so a new PC or a Windows reinstall does not mean rebuilding by hand.
Reads a backup and says how much of it this machine can use, then puts back what you choose, per game and per part. Saves are snapshotted first.
```

## What's new in this version (v0.31.0.0, ≤1500 chars)

```
Version 0.31.0

• New: Check my library. 626 compares every game you added against what's on disk. A Game Pass copy saved as a Steam game gets fixed quietly, with Undo. A game you moved to another Steam library gets offered a fix that points 626 at the new folder and brings its data along. A game whose folder is gone can be removed from 626, and your mod files stay put.

• New: load order on Skyrim Special Edition, Fallout 4 and Starfield. Reorder writes the game's own Plugins.txt, and turning a plugin off and back on puts it back where it was. If a plugin needs a master that isn't on, 626 says so, even after the game has switched the plugin off.

• Game Pass and EA app games get proper cover art.

• Tips that appear where you need them, plus a guide in the Help menu. Dismiss one and it stays gone; Settings brings them back.

• If one of 626's own settings files is damaged, 626 sets it aside instead of saving over it, so the old copy is kept.

• On Game Pass Skyrim, the game's own files no longer list as mods.
```

## Copyright (single line)

```
© 626Labs LLC
```

## Screenshot captions (one per image, in file-number order)

`01-library-home`, `02-game-mods-view`, `03-browse-nexus`, `04-updates-view`, `05-add-game`, `06-settings`, `07-saves-snapshots`.

```
Library home
Game mods view
Browse Nexus
Update view
Add game
Settings
Saves Snapshots
```

## Keywords (max 7, ≤30 chars each, one per line)

```
mod manager
mods
load order
game mods
save backup
modding
mod installer
```
