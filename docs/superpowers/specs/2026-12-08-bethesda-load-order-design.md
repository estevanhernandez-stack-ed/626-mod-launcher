# Bethesda load order: write Plugins.txt

Dashboard task: `task-1791000131925-9pgg5f7ak`. Status: design approved in brainstorm, spec under review.

## The problem, measured

On a Bethesda (Creation Engine) game, a plugin (`.esp` / `.esm` / `.esl`) loads only when `Plugins.txt` lists it with a
leading `*`. 626 never writes `Plugins.txt`. It moves plugin files into `Data\` and back, and Reorder refuses with
`LoadOrderSupport.BethesdaReason`. So **every plugin 626 turns on today is never loaded by the game**. The row says on,
the game says no.

This spec makes turn on, turn off and Reorder write `Plugins.txt`, adds a missing-master chip, and keeps every operating
law: reversible, atomic, snapshot-first, pure core.

## What the probe proved

Measured 2026-12-08 on Game Pass Skyrim Special Edition 1.7.104 on Neb, using hand-built plugins (see *Test fixtures*).
The install was restored afterwards and verified by hash.

| Question | Answer |
|---|---|
| Does the game rewrite `Plugins.txt` on launch? | Yes, every launch. |
| A plugin in `Data\` that the file doesn't list? | Appended as an **inactive** line (no `*`). |
| An active plugin whose master is missing? | **Silently deactivated.** No crash, no message. The game strips the `*`. |
| A valid plugin added by hand with `*`? | **Kept active.** The Xbox build honors hand edits. |
| A line for a file no longer in `Data\`? | Removed. |
| Format kept? | Header comment, LF line endings, no BOM. |

The silent deactivation is the reason for the missing-master chip. Without it, a user turns a plugin on, launches, and the
game quietly turns it off again.

### Where the files live

| Store | `Plugins.txt` folder under `%LOCALAPPDATA%` |
|---|---|
| Steam | `Skyrim Special Edition` |
| Microsoft Store / Game Pass | `Skyrim Special Edition MS` |
| GOG | `Skyrim Special Edition GOG` |
| Epic | `Skyrim Special Edition EPIC` |

The same suffix applies to the INI and save folder under `Documents\My Games\`. Resolve Documents through the known-folder
API, never `%USERPROFILE%\Documents`, because a OneDrive-redirected Documents exists on real machines (Neb has both).

Game Pass install: `C:\XboxGames\The Elder Scrolls V- Skyrim Special Edition (PC)\Content\`. `Data\` is writable by
Authenticated Users. The Store ID is `9P03JGQ4S1GC`. It is not in the game manifest yet, so this work adds it.

## Decisions (from the brainstorm)

- **Q1: Turn on, turn off and Reorder all write `Plugins.txt`.** Toggle alone would fix loading but leave Reorder refusing.
  Both are one feature to a user.
- **Q2: `Plugins.txt` is the source of truth.** No `loadorder.json` for these games. The game rewrites the file on every
  launch, so a second copy would drift and need reconciling. 626 reads the order from the file every time.
- **Q3: A re-enabled plugin goes back where it was.** Turning off records an *anchor*, the plugin that sat directly above
  it. Turning on places the line directly below the anchor. If the anchor's line is gone, it goes to the end.
- **Q4: The missing-master chip ships now**, not later. The probe showed why: without it the failure is silent.
- **Q5: Reorder shows two groups, masters then plugins.** The engine loads master-flagged files first whatever the file
  says, so a list that lets you drag a plugin above a master is lying. A move that breaks a rule is refused with a
  sentence, never silently corrected.

## Scope

**In:** Skyrim Special Edition, Fallout 4 and Starfield. These use the `*` format. Steam, Microsoft Store, GOG and Epic
folder variants.

**Out:**

- Oblivion, Fallout 3 and New Vegas. Their `Plugins.txt` has no `*` (every listed line loads), and the files sit
  elsewhere. They keep today's refusal, now with an honest reason ("626 edits Plugins.txt on Skyrim SE, Fallout 4 and
  Starfield").
- Sorting (LOOT-style rules). 626 keeps the order you set and enforces only the engine's master-first rule.
- `.ccc` and Creation Club content. The game treats it as implicit, and 626 never lists or reorders it.
  `BaseGameFiles.IsBethesdaBaseFile` already tells it apart.
- Games owned by Vortex or MO2. 626 refuses to write their `Plugins.txt` (see *Refusals*).

## Section 1: components

### Core (pure, no WinUI)

| Unit | Job |
|---|---|
| `PluginsTxt` | Parse, edit and serialize the `*` format. Keeps every untouched line byte for byte, including other tools' comments and lines. Operations: `Activate(name, below: anchor?)`, `Deactivate(name)`, `Reorder(orderedActive)`, `ActiveInOrder`, `AnchorFor(name)`. |
| `PluginHeader` | Reads a plugin's TES4 record: master flag (`0x1`), light flag (`0x200`; Starfield uses `0x100`, and its `0x200` is the update flag) and the `MAST` list. A truncated or malformed file reads as **unknown**, never throws. |
| `BethesdaPluginsPath` | Maps game × store to the `Plugins.txt` folder in the table above. Takes the LocalAppData root as a parameter so tests never touch the real one. |
| `PluginOrderRules` | Splits plugins into the masters group (`.esm`, `.esl` or the master flag) and the plugins group. A light `.esp` without the master flag loads as a regular plugin, as in esplugin. Validates a move (refuses a plugin above its own master, and anything crossing groups). Finds missing masters: an active plugin whose `MAST` entry is neither a base file nor an active plugin. |

`LoadOrderSupport.For` gains a `PluginsTxt` mechanism for the three in-scope games, so `Scanner.ApplyLoadOrder` routes
there instead of to the prefix rename.

### Wiring

- **Turn on:** move the file into `Data\` first (the existing path), then activate the line below the anchor. If the
  `Plugins.txt` write fails, move the file back and surface the error. The mod is never left half on.
- **Turn off:** record the anchor in the holding record, deactivate the line, then move the file to holding. If the
  move fails, restore the line.
- **Reorder:** in `PluginsTxt` mode it rewrites only the active lines' order, within each group. Inactive lines and
  other tools' lines stay where they are.
- **One mod, several plugins:** the operations apply to each plugin in the row in its listed order, as one unit with one
  rollback.

### App (thin)

- An adapter in `src/ModManager.App/Services/` supplies the real LocalAppData root and the store detected for the game.
- After every write in a packaged build, it checks that the write landed in the real `%LOCALAPPDATA%` and not in the
  package's LocalCache (see *Store build*).
- The missing-master chip sits in the game-state strip like every other chip. Reorder renders the two group headers.

## Section 2: data and safety

### Editing the file

- **Untouched lines stay byte-exact.** Line ending style (LF or CRLF) and the BOM, if any, are kept as found.
- **Read right before writing.** The game rewrites the file on launch, so 626 never edits a stale copy. Every write
  re-reads, applies the one change, and writes.
- **Edit the existing line, never append a duplicate.** The probe hit this exact trap: the game had already added an
  inactive line, and a blind append made two.
- **Matching ignores case**, as Windows does.
- **Non-ASCII names are refused** with a sentence. The file's encoding for them is not settled, and a wrong guess would
  corrupt the line.
- **No file yet:** refused with "Launch the game once first, so it creates its plugin list." 626 never invents the
  file.

### Writes are atomic and snapshotted

- Temp file plus rename, the `AtomicJson` pattern.
- Before each write, a copy goes to `<dataDir>/plugins-txt/<gameId>/<utc>.txt`. The last 10 are kept. Pruning deletes
  only 626's own snapshots, never the live file.

### Refusals (before anything is written)

- **The game is running.** It rewrites the file on exit and would undo the edit. Refused, naming the game.
- **Vortex or MO2 owns the game.** They manage `Plugins.txt` themselves. Refused using the existing ownership check
  (`VortexManifest`, `ToolOwnership`).
- **A move breaks the group rules.** Refused with the reason.

### Holding record

`Scanner.DisabledMeta` (`meta.json` in the holding folder) gains an optional `anchor`: the plugin line directly above
when it was turned off. camelCase, omitted when null, so older records load unchanged and turn on at the end.

### Restore points

`Plugins.txt` sits in AppData, which `RestorePointEngine` treats as a system folder and only notes. This feature adds it
explicitly:

- The restore-point manifest gains `pluginsTxt: { path, sha256 }`, and the file's bytes are captured with the point.
- On restore, it is written back (atomic, snapshotted) **after** the mod overlay, so the file matches the plugins that
  are actually in `Data\`.

### Play vanilla, Safe Clear and bring mods back

These already move plugins out of `Data\`. They now deactivate through the same path, so each line keeps its anchor.
"Bring mods back" reactivates through it, putting every plugin back where it was.

### Unreadable headers

A plugin whose header reads as unknown is treated as a regular plugin for grouping, and it gets no missing-master check.
**A turn on is never blocked because a header couldn't be read.**

### The missing-master chip

`StateChip.missing-master`, from the pure `GameStateChip` id like every other chip. Draft copy, open to edits in review:

- Chip: "A plugin is missing its master."
- Detail: "<plugin> needs <master>, which isn't turned on. The game will switch <plugin> off when it starts."
- Action, when the master is installed but off: "Turn on <master>". Otherwise, no action: the master isn't in 626.

## Section 3: testing

### Core unit tests (xUnit, test written first)

- **`PluginsTxt`**
  - Fixtures: the real bytes from Neb's install (header only, LF, no BOM), plus a CRLF file, a BOM file, and a file with
    other tools' lines in the middle.
  - Round trip: read then write with no edits gives back identical bytes.
  - Activate below an anchor whose line is gone falls back to the end.
  - Deactivate leaves other tools' lines in place.
  - Activate on a name that already has an inactive line flips that line, with no duplicate.
  - A non-ASCII name is refused.
- **`PluginHeader`**: hand-built plugins with the master flag, the light flag, no masters and two masters. Truncated and
  garbage files read as unknown, never a throw.
- **`PluginOrderRules`**: masters always come first. A plugin can't move above its own master, and the refusal carries
  its sentence. Missing masters are found, including a master that is installed but off.
- **`BethesdaPluginsPath`**: each game × store pair maps to its folder.

### Integration tests (temp folders, real file ops)

- Turn on writes the `*` line, and turn off removes it. Off then on returns to the same place.
- Rollback: a forced `Plugins.txt` write failure undoes the file move, and both files are byte-identical to before.
- Vortex- or MO2-owned game and running game: refused, nothing written.
- Restore point round trip: capture, change, restore, and `Plugins.txt` matches byte for byte.
- camelCase round-trip tests with key-string assertions for `pluginsTxt` and `anchor`. Both are added to
  `.claude/rules/camelcase-json-on-disk.md`.
- Store build check: LocalCache detection driven with a fake package root.

### App surface

New automation ids: `StateChip.missing-master`, `LoadOrderGroup.masters`, `LoadOrderGroup.plugins`. Each ships with its
control, is recorded in `.claude/rules/automation-ids.md`, and is verified with a UIA walk.

### Live runs on Game Pass Skyrim

Added to `docs/smoke-tests/pending.md`, each step walked:

1. Install a small real plugin mod through 626, turn it on, launch. The game keeps its `*` line, so it loaded. Today's
   build fails exactly this.
2. Turn it off and on again. It returns to the same place.
3. Reorder two plugins and launch. The order survives the game's own rewrite.
4. Install a plugin whose master is missing. The chip shows before launch, and after launch the game has switched the
   plugin off, as predicted.
5. Restore point round trip and Play vanilla round trip.

### Store build (release gate)

The Store build declares only `runFullTrust`, and `DataRootProbe` already documents that a packaged app's AppData writes
can be redirected to `Packages\<family>\LocalCache\Local\...`. A redirected write would leave the game reading a file 626
never touched, and the row would claim success.

**Gate, blocks release:** install the packaged Store build on Neb, turn a plugin on, then check from outside the package
that the real `%LOCALAPPDATA%\Skyrim Special Edition MS\Plugins.txt` changed and the package's LocalCache holds no copy.
If the write is redirected, the feature stays off in the Store build until that's solved. Declaring
`unvirtualizedResources` is the known fix, and it was set aside for now because it adds Store review friction.

## Test fixtures

Plugins are built in the test, never checked in as binaries. The layout, as used by the probe:

- Record header: `TES4`, uint32 data size, uint32 flags, uint32 form id 0, uint32 0, uint16 44, uint16 0.
- `HEDR` (12 bytes): float 1.71, int32 0, uint32 `0x800`.
- `CNAM`: `"626 probe\0"`.
- Per master: `MAST "<name>\0"` then `DATA` (uint64 0).

The flags field carries `0x1` for a master and `0x200` for light (Starfield: `0x100` for light, with `0x200` its update flag).

## Review focus

The cases most likely to bite that the tests above don't pin:

1. The game rewriting the file between 626's read and write. Covered in design by re-read-then-edit; worth a reviewer's
   eye on the window.
2. The same plugin under two capitalizations (`MyMod.esp`, `mymod.esp`).
3. `.esl` files grouped as masters, and light-flagged `.esp` files not (they load as regular plugins unless they carry the master flag).
4. A row with several plugins where the second write fails: the first must roll back too.
5. An older `meta.json` without `anchor` turning on at the end, not throwing.
