# What a loader is

**Short answer:** a loader is the small program that makes a game load mods at all. It shows in the list with a
**LOADER** tag. Turning it off turns every mod for that game off at once.

## Why a game needs one

Many games were never built to take mods. A loader sits between the game and its mods and tells the game to read
them. Different games use different loaders: Elden Mod Loader, UE4SS, BepInEx and others.

## The LOADER tag

- The loader's row is marked **LOADER**, and 626 lists it in its own section.
- Its switch is the one that controls everything: off, and no mod for that game loads, even the ones still
  switched on. Turning it back on brings them all back as they were.
- You only need one loader per game. Most mod pages say which one they use.

## The NEEDS tag

A mod that can't work without a loader or another framework you don't have shows a red **NEEDS** tag naming it,
for example **NEEDS UE4SS**. Get that loader from its own page (often on the same mod site), add it to 626 the same
way as any mod, and the tag goes away. An amber **MAY NEED** tag means it might need it; the mod's page will say.

## If it doesn't look like this

| What you see | What's going on |
|---|---|
| Mods are on but nothing changes in the game | Check the loader is on, and that the mods are for the version of the game you have. A game update often breaks a loader until it's updated too. |
| Two loaders listed | Some games use more than one: one for mods that change how the game behaves, one for mods that change files like
textures. Read each mod's page. |

More: [Your first mod](your-first-mod.md) · [Back to the guide](../../GETTING-STARTED.md)
