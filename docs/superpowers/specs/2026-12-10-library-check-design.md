# Library check: 626 notices when a registered game no longer matches the disk

Status: draft for Este's review, 2026-12-10. Builds after PR #453 (`MicrosoftStoreInstall`) merges.

## Why

A registered game is a record of what 626 saw on the day it was added. The disk moves on: a Steam library moves to another
drive, a Game Pass copy got a Steam id from the curated picker (Neb's Skyrim, fixed by hand on 2026-12-10), a mod loader is
installed after the add, the game feed renames an entry. Each of these surfaced as a separate bug report. Re-scan already
fixes one of them, for one game, when someone thinks to press it. The library check runs the same kind of look across every
game and says what it found.

## What a person gets

- Once a day at startup, and on a **Check my library** button, 626 compares every registered game to the disk.
- **Facts it can read off the disk, it fixes quietly**, and says so in one line it can undo: "626 corrected 1 game: Skyrim
  Special Edition launches through the Xbox app." A store read from the game's own folder can't be a guess.
- **Anything that is a judgment, it offers.** One notice on the library home: "626 found 2 things to fix in your library."
  Opening it lists each finding with what 626 would change, and each is applied or skipped on its own.
- Nothing is ever applied to a game whose mods are mid-operation or whose game is running.
- A skipped finding stays skipped for that game until the disk changes again (it doesn't nag daily).

## The findings

Each finding is a Core record: game id, a stable kind key, one sentence saying what is wrong, one saying what 626 would do,
and its tier. Detection is pure; the App passes the store snapshot (`IStoreLibrary.InstalledGames()`) and a clock.

| Kind key | When | Fix | Tier |
|---|---|---|---|
| `store-mismatch` | The game folder is a Microsoft Store install (`MicrosoftStoreInstall.Read` non-null) and the entry carries a Steam id or a `steam://` launch | Clear the Steam id, `storeSource: "xbox"`, launch and targets from the folder (the rule PR #453 applies at add) | Quiet |
| `launch-stale` | Re-detection gives launch targets or mod locations that differ from the stored ones (a loader installed since the add; a removed loader is left alone, as Re-scan leaves it) | Apply the re-detection, exactly as Re-scan does | Offered |
| `moved` | The game folder is gone and a store lists the same game (Steam app id, EA content id) installed somewhere else | Point the entry at the new folder (see the data-folder rule below) | Offered |
| `missing` | The game folder is gone from a drive that is connected, and no store lists it (a game on an unplugged drive or offline share gets no finding) | No fix; say so, and offer Remove from 626 through the existing remove path | Offered |
| `manifest-relink` | The entry's `manifestId` names no entry in the effective manifest, and exactly one manifest entry claims the game's store id | Set `manifestId` to that entry | Quiet |

Two rules keep the quiet tier honest. A quiet fix is only ever a field derived from something on disk or in the signed feed,
with exactly one possible answer. And a quiet fix still writes the before-state, so the one-line notice carries an Undo.

### The data folder (`moved`)

A game with no explicit `dataDir` keeps its held-off mods, restore stashes and install records in a folder derived from its
game folder (`Scanner.DataDirForGame`: `<steam library>\_626mods\<id>` or `<parent>\_626mods\<id>`). Changing the game
folder changes that path, so a naive re-point would strand turned-off mods at the old one.

`moved` never writes `gameRoot` on its own. It builds the proposed entry and goes through the registration-repair path that
Game setup already uses: `RegistrationChange.Plan(stored, proposed)` (Core, tested) decides what the change means for the data
folder and what blocks it, and `RegistrationRepairService.SaveAsync` runs the data move before the registry write, reversing
the move if the write fails. The finding's sentence carries the plan's own consequence line ("Your 3 turned-off mods move
with it"), and a plan that can't save shows its blockers instead of an Apply button. Because it may move files, `moved` is
always Offered, never Quiet.

## Writing

- Registry-only fixes go through `RegistryStore.Update`, inside the lock, applied to the entry as it is at that moment (the
  `Redetect` pattern), never a whole-file write.
- `moved` writes through `RegistrationRepairService.SaveAsync` (above); every other fix through `RegistryStore.Update`.
- Before the first fix of a pass, one backup: `games.json.bak-library-check-<UTC stamp>` next to `games.json`. Keep the
  newest 5.
- Each applied fix appends one line to a check log (`library-check.json` in the data root, camelCase, atomic): game id, kind,
  before and after values of the fields it changed, UTC time. Undo reads that line and writes the before values back through
  `RegistryStore.Update`, refusing when the field has changed since (someone edited the game after the fix).
- Skips are recorded the same way, keyed by game id + kind + a fingerprint of the disk facts behind the finding, so a skip
  holds until those facts change.

## When it runs

- At startup, after the remote manifest is applied and the library has loaded, debounced 24h by a stamp in the data root
  (`NexusPollStamp.ShouldPoll`, the pattern every daily check uses).
- **Check my library**: a button in the library home's header row, beside the updates entry, no debounce. (The home has no
  overflow menu today; one button doesn't justify adding one.)
- Off the UI thread. The store snapshot is the one the library already builds; the check adds a file-exists and a config
  read per game, no folder walks except re-detection, which only runs for games whose folder exists.

## Surfaces and ids

- Library home: a notice row above the game list, `LibraryCheckNotice` (TextBlock) and `LibraryCheckReview` (button). The
  quiet-fix line: `LibraryCheckFixed` with `LibraryCheckUndo`.
- Review dialog, modelled on `DiscoveryReviewDialog`: one row per finding, bound `LibraryCheckFinding.<gameId>.<kind>` on the
  row's label, with `Apply <game>` / `Skip <game>` names on its buttons. `LibraryCheckApplyAll`, `LibraryCheckClose`.
- `LibraryCheckRun` for the header button.
- Copy follows the README voice: what 626 saw, what it will do, in that order. No "issues detected".

## Out of scope

- Game Pass discovery and EA covers (their own tasks).
- Anything inside a game's mod folders (that is each game's own state strip).
- The agent tool. An MCP `check_library` read can come later; v1 is the App and Core.

## Tests (Core, headless)

- Each kind: detected on a fixture that has it, not detected on one that doesn't, including the near-misses (a Steam folder
  that happens to contain a stray `MicrosoftGame.config` with no `Identity` is not `store-mismatch`).
- `moved` builds the proposed entry `RegistrationChange.Plan` expects (only `gameRoot` differs), and a plan with blockers
  yields a finding with no fix.
- Apply writes only the named fields, inside the lock, and leaves a concurrent change to another field intact.
- Undo restores the before values; refuses when the field changed since.
- Skip fingerprint: a skipped finding stays quiet on the same facts and returns when they change.
- Check log and skip records round-trip as camelCase with key assertions (`.claude/rules/camelcase-json-on-disk.md`).
- Debounce: a second startup inside 24h runs nothing; the button always runs.

## Risks

- **A quiet fix that is wrong is worse than a noisy one.** Mitigated by the two-rule quiet tier, the backup, and Undo. If a
  quiet kind ever produces a wrong fix in the field, it drops to Offered.
- **Re-detection cost** on a library of 20 games with mod loaders: bounded by skipping games whose folder is missing; measured
  on Neb's 19 before it ships.
- **A running game**: registry fields only, but `launch-stale` and `moved` wait while the game runs, the same probe Plugins.txt
  writes use.
