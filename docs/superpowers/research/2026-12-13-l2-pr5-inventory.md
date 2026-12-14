# L2 PR 5 inventory: saves and the save editor, plus the failed-restore bug

Source: scanner replica (a line-for-line Python port of `CoreProseScanner`: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the 10 PR 5 files. 87 counted segments, and every file matches `core-prose-baseline.txt` exactly (SaveManager 20, EldenRingSave 26, Bnd4Reader 12, PalworldWorldName 9, GameSaveTypes 8, SaveFolderSummary 2, SaveLocations 3, SaveWritePolicy 2, SaveCharacter 1, CyberpunkCharacters 4). `SaveEditor/FromSoft/CharacterEdit`, `CharacterSlot`, `SlotChecksum`, `SlotData` have 0. `Transport/SaveBundle.cs` (7) is listed separately at the end.
Class: UI = a person reads it in the App; AGENT = the MCP tool returns it; LOG = thrown but never reaches a person (shadowed by `ErrorRemedy` or swallowed by a catch); INTERNAL = matcher, format, identity or fence false positive; PERSISTED = written to disk. `+A` = the agent also reads it.
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing.

Abbreviations. SD `src/ModManager.App/SavesDialog.xaml.cs`, SES `src/ModManager.App/Services/SaveEditorService.cs`, MVM `src/ModManager.App/ViewModels/MainViewModel.cs`. Tests under `tests/ModManager.Tests/`: SMT SaveManagerTests, WOT WorldOperationsTests, SWT SaveWorldsTests, SCT SaveCloneTests, PWT PalworldWorldNameTests, B4T SaveEditor/FromSoft/Bnd4ReaderTests, B4R SaveEditor/FromSoft/Bnd4WalkResilienceTests, ERT SaveEditor/FromSoft/EldenRingSaveTests, EAT EaSavesReadOnlyTests, SLT SaveListingEmptyStateTests, SFT SaveFolderSummaryTests, CYT CyberpunkCharactersTests, GST GameSaveTypesTests.

## How a thrown message reaches a person (read this first, it decides every class below)

Every Saves handler ends `catch (Exception ex) { StatusText.Text = ErrorRemedy.Describe(ex); }` (SD:224, 343, 575, 592, 655, 704, 733, 844, 875, 955, 1102, 1214, 1297, 1326, 1389 and more). `ErrorRemedy.Body` (`src/ModManager.Core/ErrorRemedy.cs`) switches on TYPE:

- `FileNotFoundException` / `DirectoryNotFoundException`: the message is DROPPED and `ErrorRemedy_Missing` is shown ("a file the launcher expected is missing ... Hit Refresh"). So every "not found" text in this surface is dead text for the person. LOG.
- `IOException` (in-use or disk-full by Win32 code or message) / `UnauthorizedAccessException`: replaced by a generic.
- Everything else (`InvalidOperationException`, `InvalidDataException`, other `IOException`): `Sentence(e.Message) + " " + ErrorRemedy_TryAgainSuffix` ("If it keeps happening, try again after a Refresh."). These messages are shown, English from the throw, plus the suffix. UI.

Two App paths bypass `ErrorRemedy` and print the Core message raw: SD:407-408 (`firstReadError = $"Couldn't read {fileName} — {ex.Message}"`, shown at SD:432 in `CharactersEmpty` and at SD:450 in the status line) for every character-read failure, and `SaveEditorService` (SES:36-39, 45-48) which wraps both snapshot and write failures as `InvalidOperationException($"Couldn't snapshot the save before editing ({e.Message}). Edit was NOT applied.")` and `"Edit failed ({e.Message}). Your save is still intact, ..."`. Those App wrappers embed `e.Message` where the rule wants `CoreTextArg.MessageOf(e)`; SES is App code (outside the fence) but it must change in the same PR or a keyed Core message gets spliced as raw English.

No MCP tool calls into any of these except `SaveWritePolicy` (AGENT, below). `grep` of `src/ModManager.Mcp` for SaveManager, EldenRingSave, PalworldWorldName, GameSaveTypes, SaveFolderSummary, Cyberpunk, Bnd4 finds only `SaveWritePolicy.Refusal/NeedsAcknowledgment` and `GameSaveTypesCatalog.Resolve(...).SaveTypes.Select(t => t.Extension)` (extensions only, no labels).

## SaveManager.cs (20: UI 13, LOG 7)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 76 | World not found: {worldId} | LOG | `DirectoryNotFoundException` (BackupWorld) | shadowed by `ErrorRemedy_Missing` at SD:1322 | UNPINNED | none |
| 102 | World not found: {worldId} | LOG | `DirectoryNotFoundException` (DuplicateWorld) | shadowed at SD:1297 | UNPINNED | none |
| 107 | A world folder called {id} already exists. | UI (unreachable: `{id}` is a fresh GUID) | `InvalidOperationException` | whole sentence | UNPINNED | SD:1297 Describe default branch |
| 148 | Snapshot not found: {snapshotZip} | LOG | `FileNotFoundException` (RestoreWorld) | shadowed at SD:1388 | UNPINNED | none |
| 153+154 | That snapshot belongs to a different world ({owner}). Restoring it here would replace {worldId} with somebody else's world. | UI | `InvalidOperationException` | one sentence in two `+`-joined literals; two data holes | PARTIAL WOT:76 ("different world") + type WOT:74 exact `Throws<InvalidOperationException>` | SD:1388 -> Describe (message + try-again suffix) |
| 211 | Someone else's world - your character only | UI | no | `RoleLabel` switch arm; " - " hyphen | PARTIAL SWT:158 | SD:269 world row title line |
| 212 | You started this - {PlayerCount} characters have played here | UI | no | plural family with 213 as a hand-made pair (switch arm for `PlayerCount > 1`, another for 1), and "1 character has" changes the verb | PARTIAL SWT:171-172 ("You started this", "3 characters") | SD:269 |
| 213 | You started this - 1 character has played here | UI | no | singular arm | PARTIAL SWT:190-191, 206 | SD:269 |
| 222 | Palworld does not list this one - you reach it by joining the host. | UI | no | `RoleCaveat`; appended on a new line by SD:271 | PARTIAL SWT:160 | SD:271 |
| 305 | Save not found: {sourceFileName} | LOG | `FileNotFoundException` (CloneToType) | shadowed at SD:343 | UNPINNED | none |
| 311 | A {targetExt} save already exists ({destName}). Snapshot it first if you want to replace it. | UI | `IOException` | two data holes (`.co2`, file name); caller offers Replace separately | TYPE-only SCT:46 exact `Throws<IOException>`; SaveOfferCopyTests:110 `ThrowsAny<Exception>` | SD:343 -> Describe default branch |
| 343 | Save folder not found: {saveDir} | LOG | `DirectoryNotFoundException` (Backup) | shadowed everywhere reachable; MVM:2965 guards with `Directory.Exists`; SES:36 would embed it only on a race | UNPINNED | none (SES:36 on a race) |
| 404+405 | That snapshot was taken from {source}, not {intoDir}. Restoring it here would empty this folder and fill it with another folder's contents. Nothing was changed. | UI | `InvalidOperationException` (RequireSameSource) | one sentence over two literals; two path holes | PARTIAL SMT:128 ("taken from") + exact-type SMT:125, 126 | SD:733 / 655 / 1389 -> Describe |
| 434-436 | That snapshot looks like it was taken from a folder above {intoDir}: it holds {a/b/c} inside it. Restoring it here would empty this folder and unpack it one level too deep. Nothing was changed. | UI | `InvalidOperationException` (RequireNotOfAnAncestor) | one sentence over three literals; a joined-path hole | PARTIAL SMT:168 ("folder above") + exact-type SMT:166; SaveModTests:428 exact `Throws<InvalidOperationException>` | as above |
| 474 | Snapshot not found: {snapshotZip} | LOG | `FileNotFoundException` (Restore) | shadowed at SD:733 | UNPINNED | none |
| 538 | Snapshot not found: {snapshotZip} | LOG | `FileNotFoundException` (RestoreType) | shadowed at SD:655 | UNPINNED | none |

No inline "s" plurals in the counted rows. Invisible to the fence: `RoleLabel`'s two hand-made plural arms (counted, 212/213) and the App's `{w.FileCount} file{(... ? "" : "s")}` at SD:270 (App, not Core).

## SaveEditor/FromSoft/EldenRingSave.cs (26: UI 21, LOG 1, INTERNAL 4)

Reach: `ReadCharacters` -> SES:17 -> SD:399; a failure is `firstReadError` raw (SD:407-408) -> UI. `WriteEdit` -> SES:43; wrapped as an `InvalidOperationException` that embeds `e.Message` (SES:45-48), then `ErrorRemedy.Describe` at SD:544 (default branch).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 133-135 | BND4 entry for the save-header section not found. Tried '{a}' (current ER) and '{b}' (pre-DLC / fixture). Found entries: {names} | UI | `InvalidDataException` | one sentence over three literals; developer text ("fixture") | PARTIAL B4T:179-182, B4R:162-163 (entry names only); type B4R:161 exact | SD:407 raw |
| 149 | Save file not found. | LOG | `FileNotFoundException` (ReadCharacters) | SD:400 `catch (FileNotFoundException) { continue; }` swallows it by type | TYPE-only ERT:157 | none |
| 155 | Save file is too small ({n} bytes) to be a valid Elden Ring .sl2 - expected at least {min}. | UI | `InvalidDataException` | whole sentence; ".sl2" extension in prose even for .co2/.err | TYPE-only ERT:168 | SD:407 raw |
| 172 | USER_DATA{i:D3} | INTERNAL | no | BND4 entry name compared by value; fence false positive (hole becomes a space) | n/a | none |
| 201 | Slot index must be 0..{n}; got {i}. | INTERNAL | `ArgumentOutOfRangeException` (guard) | counted only because the throw's message wraps to the next line; programmer error, mark not-prose | TYPE-only ERT:129, 133 | none |
| 203 | Save file not found. | UI via wrapper (a race) | `FileNotFoundException` (WriteEdit) | SES:45 wraps it into "Edit failed (Save file not found.) ..." | TYPE-only ERT:157 | SD:544 |
| 209 | Save file is too small ({n} bytes) ... (duplicate of 155) | UI | `InvalidDataException` | same sentence as 155 | UNPINNED | SD:544 via SES wrapper |
| 218 | USER_DATA{slotIndex:D3} | INTERNAL | no | entry name | n/a | none |
| 233 | Slot {i} is inactive - cannot edit an empty slot. Create a character in-game first. | UI | `InvalidOperationException` | two sentences, one data hole | TYPE-only ERT:180 exact `Throws<InvalidOperationException>` | SD:544 via SES wrapper |
| 330-331 | Discovered magic offset 0x{..} is outside the slot body (slot size 0x{..}). The GA-items walk likely hit an unknown handle type. Bisect against a real save. | UI | `InvalidDataException` | two literals; developer text ("Bisect against a real save") shown to a person | UNPINNED | SD:544 |
| 347 | Post-write verify: file is too small ({n} bytes) - expected at least {min}. | UI | `InvalidDataException` | whole | UNPINNED | SD:544 |
| 355 | USER_DATA{slotIndex:D3} | INTERNAL | no | entry name | n/a | none |
| 364 | Post-write verify: slot {i} failed to re-read (MD5 mismatch or all-zero stats). The edit did not land cleanly. | UI | `InvalidDataException` | whole | UNPINNED | SD:544 |
| 368-384 (x9: lines 368, 370, 372, 374, 376, 378, 380, 382, 384) | Post-write verify: {Runes/Vig/Mnd/End/Str/Dex/Int/Fai/Arc} mismatch - wrote {a}, read back {b}. | UI | `InvalidDataException` | nine copies of ONE sentence differing in a stat abbreviation: one key, field name as `{0}` (the abbreviation is game data) | UNPINNED | SD:544 |
| 408 | Post-write verify: unexpected byte drift in slot {i} body at offset 0x{..} (pre=0x.., post=0x..). The write touched bytes outside the edit's mask - the file may be corrupt. | UI | `InvalidDataException` | developer text with hex holes | UNPINNED | SD:544 |

Source file has em-dash characters (shown as `-` here). `catch (InvalidDataException)` at line 444 is `TryReadSlot`'s swallow of `DiscoverMagicOffset`: it matches by TYPE, so any keyed `InvalidDataException` must stay that type.

## SaveEditor/FromSoft/Bnd4Reader.cs (12: UI 12)

Every throw is `InvalidDataException`; all reach SD:407 raw (read path) or SD:544 (write path through SES). Test pins are exact-type `Assert.Throws<InvalidDataException>` (B4T:49, 60, 70, 80, 93, 106, 121, 133, 145; B4R:161), so a keyed version needs a stand-in that IS-A `InvalidDataException` (no `CoreInvalidDataException` exists; the three stand-ins in the rule are for `InvalidOperationException`, `IOException`, `FileNotFoundException`), or those tests move to `ThrowsAny`.

| line | literal excerpt | pin | shape issues |
|---|---|---|---|
| 82 | BND4 buffer is too small to contain a header (got {n} bytes, need at least {min}). | UNPINNED (type only B4T:60) | whole |
| 91 | Not a BND4 container - expected magic 'BND4', got '{actual}'. | PARTIAL B4T:50 ("BND4") | whole |
| 99 | BND4 file_count is negative: {n}. | TYPE-only | whole, field name in prose |
| 120 | BND4 file_header_offset 0x{..} is outside the buffer (length {n}). | TYPE-only | whole |
| 127-128 | BND4 file_count {n} at stride 0x{..} requires entry table through 0x{..}, but buffer is only {n} bytes. | TYPE-only | one sentence, two literals |
| 159-160 | BND4 entry {i} data range (offset 0x{..}, size 0x{..}) is outside the buffer (length {n}, stride 0x{..}). | PARTIAL B4T:107-108 ("entry 0", "data" case-insensitive) | one sentence, two literals |
| 191 | BND4 entry '{name}' not found. Found entries: {names} | PARTIAL B4T:179-182 (names inside the message) | list in prose |
| 205 (+ unseen second literal) | BND4 entry {i} name_offset 0x{..} is outside the buffer {and, on 206: (length {n}).} | PARTIAL B4T:122, 134 ("entry 0") | one sentence over two literals; only the first half is counted, the second half has no two-word run |
| 220-221 | BND4 entry {i} name at 0x{..} is not null-terminated within the buffer (length {n}). | PARTIAL B4T:146 ("entry 0") | one sentence, two literals |

Distinct sentences: 9 (rows 127-128, 159-160, 205, 220-221 are two-literal). These are file-format diagnostics for a person with a corrupt save; the pins are substring-only on identifiers ("BND4", "entry 0", entry names), so keying them is cheap to prove byte-identical.

## PalworldWorldName.cs (9: UI 8, INTERNAL 1)

Reach: `PalworldWorldName.Write` from SD:1206 and from `SaveManager.DuplicateWorld` (SaveManager:121). Catch at SD:1222 and SD:1297, both `ErrorRemedy.Describe`; all five throws are `InvalidOperationException`, so the message + try-again suffix is shown. Exact-type pins PWT:145, 173, 184, 229 (`Throws<InvalidOperationException>`).

| line | literal excerpt | class | shape issues | pin |
|---|---|---|---|---|
| 105-106 | This world has no LevelMeta.sav, so Palworld has no name to show for it. That is normal for a world somebody else hosts. | UI | one message, two literals, two sentences | PARTIAL PWT:230 ("somebody else hosts") |
| 111-112 | Could not find the world name in this save. Palworld may have changed its format - nothing was written. | UI | two literals | UNPINNED |
| 116 | A world name cannot be blank. | UI | whole | TYPE-only PWT:173 |
| 118 | A world name cannot contain control characters. | UI | whole | UNPINNED |
| 123-124 | That name is {n} bytes and this world has room for {m}. Palworld stores the name in a fixed space inside the save, so a new one has to fit it. | UI | two literals, two counts, no plural form ("1 bytes") | PARTIAL PWT:147 ("room for 5") |
| 134 | before-{rename}-{stamp}.{MetaFileName} (`before-rename-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.{MetaFileName}`) | INTERNAL, PERSISTED (a backup file name, `LevelMeta.sav` copy in the world's snapshot folder) | fence false positive: the hole strips to a space between two words. Not a sentence. `// not-prose` | n/a |

`PalworldMetaFixture` tests write the file and compare bytes; none read that file name.

## GameSaveTypes.cs (8: UI 8)

| line | literal excerpt | class | shape issues | pin | display path |
|---|---|---|---|---|---|
| 74 | Road to Glory career | UI | a label in a per-game catalog (`SaveFileKind`); EA mode name | PINNED EAT:94, 136 | SD:233, 239 `TypeLabel` in the save-file list |
| 81 | Franchise career | UI | same, Madden | PINNED EAT:107, 132; ManifestIdentityTests:122 | SD:239 |
| 145 | Seamless Co-op | UI | `SaveType.Label` in the fromsoft fallback. A mod's proper name; the same string is the direct-inject catalog's mod identity (a different thing, do not conflate). | PINNED GST:17, SaveTypesManifestTests:20 | SD:312 (`Clone to {t.TypeLabel}`), SD:419 (character headline) |
| 173 | No save folder set for this game yet. Set one above and snapshots can start covering it. | UI | `SaveListingEmptyState` branch 1 | PARTIAL SLT:51 ("No save folder set") | SD:244 |
| 178-179 | This game's save format isn't itemized yet, so there's nothing to list here. Snapshots still back up the whole folder, subfolders and all. | UI | branch 2, one sentence pair over two literals | PARTIAL SLT:21 ("isn't itemized yet") | SD:244 |
| 182-183 | No save files of this game's known types in this folder. Check the folder above - snapshots still cover everything in it. | UI | branch 3, two literals, an em dash join | PARTIAL EAT:197 (StartsWith "No save files of this game's known types") | SD:244 |

Invisible to the fence (a person reads them): the one-word labels "Roster" and "Profile" (GameSaveTypes:75-76, 82-83), "Vanilla" (144) and "Reforged" (146). The remote manifest also supplies `SaveType` labels (`ManifestValidator.SafeSaveTypes`), always English data, so the catalog labels sit beside data the feed never localizes. Open question: are the six catalog labels data (leave, mark not-prose, as the feed's are) or table entries?

## SaveFolderSummary.cs (2: UI 2)

| line | literal excerpt | class | shape issues | pin | display path |
|---|---|---|---|---|---|
| 28 | {files} save file{S(files)}, {Human(bytes)} | UI | inline "s" plural via private `S(n)`; units from `Human` | PINNED SFT:24, 30, 34 | SD:800 `DescribeSaveFolder()` -> SD:717 confirm body ("Everything in the save folder is replaced - {summary}.") |
| 32 | an empty save folder | UI | a lowercase noun phrase spliced into an App sentence (the App owns the sentence, SD:717); the same phrase is also a hint that the folder may be wrong | PINNED SFT:41 | SD:800 |

Invisible: line 27 `{worlds} world{S(worlds)}, {Human(bytes)}` (one word after hole stripping; PINNED SFT:19), and `Human`'s unit strings "0 B", " B", " KB", " MB", " GB" with `0.#` formatting (lines 41-45, invariant culture: a decimal comma is an L3 matter, not L2). Two plural families needed (`world`, `save file`), count first.

## SaveLocations.cs (3: INTERNAL 3)

Lines 31, 32, 46: `Path.Combine(roots.Documents, "My Games", name, ...)`. Folder-name segments the OS holds; fence false positive on `"My Games"` (two words). Mark `// not-prose` (identity, never a person's sentence). Pinned by path in SaveLocationsTests.

## SaveWritePolicy.cs (2: UI+AGENT 2)

| line | literal | class | shape | pin | reach |
|---|---|---|---|---|---|
| 36 | Backups only. This game's saves sync to EA's cloud, so the launcher doesn't write into them yet. | UI +A | `public const string EaNotice` | UNPINNED by text (every test compares to the constant itself: EAT:41, DropRouterTests:118, AppStateToolsTests:399, 428, SaveModWriteToolsTests:160, SaveModFlowTests:233) | SD:179 `ReadOnlyNotice.Text`; `Notice()` |
| 39 | " Nothing was changed." (`EaRefusal = EaNotice + " Nothing was changed."`) | UI +A | a const concatenation with a leading space; the whole refusal = notice + suffix | UNPINNED by text | SD:293 `WritesRefused()` -> StatusText; MVM:2938 StatusText; `DropRouter.cs:106` `Problem`; AGENT: `SaveModTools.cs:35, 238` (`installBlocked`, `detail`), `IntakeTools.cs:170` (`writeRefusal`) |

Both are public consts, so they become properties/methods as in PR 3 (`Orchestrator` consts). The agent must stay English: `McpCulture.Pin` covers the tool, and the pins must be real text pins first (today a const that reads the table would still pass every test above). Order: pin the English as a literal, then convert.

## Characters/SaveCharacter.cs (1: INTERNAL 1) and CyberpunkCharacters.cs (4)

| file:line | literal | class | shape | pin |
|---|---|---|---|---|
| SaveCharacter.cs:41 | yyyy-MM-dd HH:mm | INTERNAL | date format shown to a person (local time, ISO-ish): a format, not prose. `// not-prose` | PINNED CYT:178 (`Level 47  .  2025-07-21 18:08`) |
| CyberpunkCharacters.cs:52 | HH:mm:ss, d.MM.yyyy | INTERNAL | the game's own parse format, `TimestampFormat` | n/a |
| CyberpunkCharacters.cs:99 | `  .  Street Cred {cred}` | UI | fragment glued after the invisible `$"Level {level}"` on the same line; one whole key `Level {0}  .  Street Cred {1}` (and `Level {0}` alone when `cred` is null) | PINNED CYT:52 |
| CyberpunkCharacters.cs:104 | Incomplete save | UI | whole; the sibling `"  .  incomplete"` (invisible) is appended to existing progress | PARTIAL CYT:94 ("incomplete") |
| CyberpunkCharacters.cs:167 | `{count} save{(count == 1 ? "" : "s")}` | UI | inline "s" ternary; the tail ` ({broken} incomplete)` (line 168) is invisible; joined to `progress` with a code-side "  .  " separator | PARTIAL CYT:214, 264, 276 ("3 saves", "2 saves (1 incomplete)", "1 save (1 incomplete)") |

Coupling that blocks a naive key: `IncompleteMark = "incomplete"` (line 48) is both the displayed word and a matcher. Lines 160 and 163-165 do `s.Progress.Contains(IncompleteMark, Ordinal)` and `Replace("  .  " + IncompleteMark, "")` on DISPLAY text, so translating the word breaks the grouping. Also an existing latent bug: the bare-progress branch writes "Incomplete save" with a capital I, which does not contain the lowercase mark, so a level-less orphaned save is never counted as broken. Fix by carrying an `Incomplete` bool on `SaveCharacter` (not parsed back from text) in the same PR. Also `SaveCharacter.Detail` (SaveCharacter.cs:36-45) joins `Progress` and the date with a code-side "  .  ", and `Headline` joins name and kind the same way; "V" (line 174) is the game's own proper name.

## Persisted text from this surface

None composed. What is written to disk:
- Snapshot zip names `<utc>__<label>.zip`; the label is `SanitizeLabel`ed to `[A-Za-z0-9 _-]` (SaveManager:556-560), so punctuation and prose are stripped. Constants in use: `before-restore` (SaveManager:480, 537), `before-launch` (MVM:2965), `before-clone` (`SaveOfferCopy.SnapshotLabel`), the reserved `auto-` prefix (SaveManager:336, compared by `IsAutoLabel`: INTERNAL, never translate), and App-composed labels (SES:28 `before-edit: {name} - {date}`, MVM:5009 `before-{tool}-{date}`). Not Core text; the labels are shown back in the snapshot list verbatim.
- Palworld `before-rename-<stamp>.LevelMeta.sav` in the world's snapshot folder (PalworldWorldName:134). A name, not a sentence.
- `SaveBundle` manifest `excluded[].reason` / notices carry `CredentialScan.Reason`, `SaveSeam.Reason`, `PersonalDataScan.Reason` (SaveBundle.cs:167, 175, 184): composed English persisted into a shareable file. That is a Transport persisted-text question (see below).

## One-word labels and strings the fence cannot see but a person reads

- GameSaveTypes:75-76, 82-83 "Roster", "Profile"; 144 "Vanilla"; 146 "Reforged" (save-type labels).
- CyberpunkCharacters:99 `Level {level}` (the part before the counted tail), 104 `"  .  incomplete"`, 168 ` ({broken} incomplete)`.
- SaveFolderSummary:27 `{worlds} world{S(worlds)}, {size}`; 41-45 the size units "0 B", "B", "KB", "MB", "GB".
- SaveManager:209-215 `RoleLabel` composed from the three counted arms; SaveManager:222 `RoleCaveat` returns "" for a listed world (an empty string the App tests with `.Length > 0`).
- EldenRingSave: the `{Runes}`/`{Vig}`... stat abbreviations inside rows 368-384 are game data.
- No multi-line verbatim (`@"`) or raw (`"""`) strings in any of the 11 files (checked).
- App-side, outside the fence but in the same dialog and worth a note for the App half of the PR: SD:270 (`Last played ... {n} file(s)` with an inline "s"), SD:395-451 (character-row details `Lv {n} . {runes} runes`, the three empty states, `Scanned {n} save file(s)`), SES:36-48 (the two wrappers), and the many one-line StatusText literals ("Set a save folder first." at 8+ sites). These are App literals; L2 is Core only, so list them for L5/L6, not this PR.

## Exception types caught by type, and strings compared by value

By type: `catch (FileNotFoundException) { continue; }` (SD:400) swallows `EldenRingSave.ReadCharacters`' 149; `catch (InvalidDataException)` (EldenRingSave:444) around `DiscoverMagicOffset`; `ErrorRemedy.Body`'s type switch (above) decides whether a message is shown at all, so converting a `DirectoryNotFoundException` / `FileNotFoundException` message to a key is pointless and the type must stay. New stand-ins needed if these are keyed: `InvalidDataException` (Bnd4Reader x9 distinct sentences, EldenRingSave x13, plus the exact-type pins above) and none for the LOG ones (mark them not-prose instead). Existing stand-ins `CoreInvalidOperationException` and `CoreIOException` cover SaveManager 107/153/404/434, 311 and PalworldWorldName; every exact-type test (SMT:125, 126, 166; WOT:74; SCT:46; SaveModTests:428; PWT:145, 173, 184, 229; ERT:180) moves to `ThrowsAny<>`.
By value: snapshot labels (`before-restore`, `auto-`), BND4 entry names (`USER_DATA{n:D3}`), `IncompleteMark`, `RoleLabel` is not compared. Nothing in the App matches these sentences.

## Task groupings for PR 5 (87 counted; about 45 whole sentences once multi-literal rows merge)

| # | task | rows | hardest shape problem |
|---|---|---|---|
| 1 | Pin first, move nothing | Whole-text pins for `SaveWritePolicy.EaNotice/EaRefusal` (AGENT + UI), `RoleLabel` x3, `RoleCaveat`, the three `SaveListingEmptyState` branches, the SaveManager refusals (153+154, 404+405, 434-436), Palworld 105-124, ER 233 and the verify family | `SaveWritePolicy` tests compare the const to itself: they prove nothing today |
| 2 | Mark the non-prose and the LOG shadows | INTERNAL 10 (ER 172, 201, 218, 355; Pal 134; SaveLocations x3; SaveCharacter 41; Cyberpunk 52) and LOG 8 (SaveManager x7, ER 149) with `// not-prose` and a reason ("shadowed by ErrorRemedy_Missing") | none; decide that `ErrorRemedy` keeps owning not-found text |
| 3 | SaveManager UI | 107, 153+154, 211-213, 222, 311, 404+405, 434-436 = 13 segments, about 9 keys | `RoleLabel` 212/213 is a plural pair with a verb change: `CoreText.Plural` family on `PlayerCount`; path holes inside a sentence |
| 4 | Palworld | 105+106, 111+112, 116, 118, 123+124 = 8 segments, 5 keys | "{n} bytes" has no plural form (byte count of 1 is not reachable, but the rule asks for a family) |
| 5 | Bnd4Reader + EldenRingSave diagnostics | Bnd4 12 segments (9 sentences), ER 133-135, 155+209 (one key, two sites), 203, 233, 330-331, 347, 364, 368-384 (one key, `{0}` field), 408 | New `InvalidDataException` stand-in; developer-grade text ("Bisect against a real save") that a person sees; decide whether to soften it (not byte-identical) or key as is |
| 6 | Empty states, summary, catalog labels | GameSaveTypes 173, 178-179, 182-183 (3 keys), SaveFolderSummary 28, 32 (+ invisible 27, plural families world / save file, units), Cyberpunk 99, 104, 167 | The `IncompleteMark` coupling (carry a bool, not display text); decide labels 74/81/145 (data or table) |
| 7 | SaveWritePolicy | 36, 39 (2 segments, one key plus a tail) | public consts become properties; AGENT stays English under `McpCulture.Pin`; the leading-space tail `" Nothing was changed."` must be joined as `" "` in code or a second whole key |
| 8 | App wrappers | SES:36-48 use `CoreTextArg.MessageOf(e)`-style embedding; SD:407-408 stops printing raw `ex.Message` for keyed errors | App code, but a keyed `InvalidDataException` printed raw is fine only if the App goes through `Message` (localized); the log gets `CoreTextLog.English` |
| 9 | Part B fix (below) | `RestorePointOrchestrator.RestoreAsync`, six keys, MainWindow:451 | see Part B |
| 10 | Fence baseline, ledger, `PseudoTable` proof | baseline to 0 for the 10 files (SaveBundle stays at 7); ledger lines for each converted literal; a `SavesReadTheTableTests` modelled on `StateStripReadsTheTableTests` | the ledger cannot hold the nine-way verify family or the plural families that lack `{0}` in the singular: pin both forms' English |

Segment check: INTERNAL 10 + LOG 8 + UI 67 + UI+A 2 = 87.

## Does Transport/SaveBundle.cs belong here?

Recommend PR 7 (transport). It lives in `Transport/`, the baseline groups it with the other Transport files (PendingRestore 4, PersonalDataScan 3, ProfileReport 16, ProfileRestore 13, SafeExtractPath 1, SaveBundle 7), and its real open question is persisted text: `BundleExclusion.Reason` / `BundleNotice.Reason` carry composed English from `CredentialScan` / `SaveSeam` / `PersonalDataScan` into a bundle manifest a stranger may read. Its 7 segments are small: 151 (`NotSupportedException`, a programmer guard the test calls "not a message anybody reads": LOG, SaveBundleTests:271 type + "seam"), 154 (`DirectoryNotFoundException`, shadowed: LOG), 270, 274-275, 280-281 (three `InvalidOperationException` refusals shown through `ErrorRemedy.Describe` at SD:955; pins `Contains("different game")` at SaveBundleTests:430 and TYPE-only at :426). If PR 5 wants to finish every SavesDialog catch path in one pass, 270/274-275/280-281 are three whole sentences that can come along at small cost; the persisted-reason decision cannot.

# Part B: the failed restore that shows nothing

## Correction to the premise

The six `// not-prose: escapes RestoreAsync to app-errors.log` throws are NOT on the `beforeRestore` path. They sit in `RestorePointEngine.ReplayGame` and `CopyTreeVerifiedOverwrite`, and `ReplayGame` has exactly one caller: `RestorePointOrchestrator.RestoreAsync`, non-kind branch, line 570. That branch is the restore of a SAFE CLEAR point (a reset, `Manifest.Kind == null`): "undo the reset". A `beforeRestore` snapshot has `Kind = "beforeRestore"`, so `RestoreAsync` hands it to `RestoreKindPoint` (Orchestrator:546-547, 604-666), which wraps both halves: `PlanOverlay` in a `catch (Exception e) when (e is not OperationCanceledException)` (line 634, `RestorePoint_Kind_CantRestoreSafely`) and `ApplyOverlay` in the same shape (651-658, `RestorePoint_Kind_FinishFailed`, which names the undo snapshot). So a failed restore of the undo snapshot is already caught and shown. The uncaught path is the older Safe Clear restore, and it is wider than the six throws: nothing in the non-kind branch is in a `try`.

## Call chain

Two App entry points start a non-kind restore:

1. Settings > restore points > Restore. `SettingsDialog.OnRestorePoint` (SettingsDialog.xaml.cs:1330-1336) sets `RestoreRequestedTimestamp` and `Hide()`s. `MainWindow.ShowSettingsAsync` (MainWindow.xaml.cs:1509, called from `async void OnSettings` at 1501-1507) shows a confirm dialog ("Restore this setup?", 1561-1573), then `await rp.RestoreAsync(rts)` at **MainWindow.xaml.cs:1574**. `RestorePointService.RestoreAsync` (Services/RestorePointService.cs:47-48) is a straight pass-through to `RestorePointOrchestrator.RestoreAsync` (Orchestrator:543).
2. Startup recovery of an interrupted reset. `OnFirstActivated` (MainWindow.xaml.cs:282, `async void`) -> `HandleInterruptedClearAsync` (382-459) -> sealed branch -> `ShowRestoreNotesAsync(await rp.RestoreAsync(ic.Timestamp))` at **MainWindow.xaml.cs:451**.

Inside `RestoreAsync` (Orchestrator:543-595): gate wait; read manifest; validate; `RestoreReconcile.Check`; `RestoreTopLevelFrom(rpDir)` (games.json, themes, profile, app-settings copied back, line 559); `_provider.Reload()` (561); then `foreach` game: `RestorePointEngine.ReplayGame` (570). In `ReplayGame` (Engine:763-831): step 1 data-dir copy (`CopyTreeVerifiedOverwrite`, 779), step 2 moved files with the PathGate refusal and sha check (787, 799, 805), step 3 framework files (823, 831), then remainder, loader state, turn-ons, Plugins.txt, sheet removal.

## What can escape

The six throws (all marked LOG, all in code that runs before any result is built):

| Engine line | type | text | pinned |
|---|---|---|---|
| 787 | `InvalidOperationException` | Restore refused: "{rel}" escapes the game folder. | PINNED RestoreEnglishPinsTests:1267 (whole string) + exact type :1266 |
| 799 | `IOException` | Restore verify failed copying "{rel}". | PARTIAL: listed in `ReplayReasonsReadTheTableTests:495` (a not-prose list) |
| 805 | `InvalidOperationException` | Restore checksum mismatch on "{rel}". | PINNED RestoreEnglishPinsTests:1273 + exact type :1272 |
| 823 | `InvalidOperationException` | Restore refused: framework file "{rel}" escapes the install root. | PINNED RestoreEnglishPinsTests:1280 + exact type :1278 |
| 831 | `IOException` | Restore verify failed copying framework file "{rel}". | UNPINNED |
| 1010 | `IOException` (in `CopyTreeVerifiedOverwrite`, 779/809) | Restore verify failed copying "{f}". | UNPINNED |

Other tests for the same throws, type only: SafeClearReviewRegressionTests:249 and :266 (exact `Throws<InvalidOperationException>`, which breaks the moment these become `CoreInvalidOperationException`), RestorePointEngineReplayTests:61 (`ThrowsAny<Exception>`).

Beyond the six, anything else the BCL throws in that branch escapes the same way: `File.Copy`/`File.Move`/`File.Delete` `IOException` and `UnauthorizedAccessException` (a game file held open, a full disk, a read-only folder) in steps 1-3 and in `RestoreTopLevelFrom`/`CopyDirOverwrite` (Orchestrator:813-848), and `Directory.CreateDirectory` failures. Those are the realistic ones; the six are mostly guards for a tampered archive. `TurnBackOn` and the remainder already catch per item; `RestorePluginsTxt` and the loader step swallow.

## What the person sees today

- Entry 1 (Settings): nothing. The Settings dialog has already closed and so has the confirm. `RestoreAsync` runs its body synchronously on the UI thread after the (uncontended) gate wait: `RestorePointService` does no `Task.Run`, and the non-kind branch has no other `await`, so the window is unresponsive for the whole replay, then the exception propagates out of `async void OnSettings` (the `finally` only resets `_settingsOpen`). `App.HookCrashLogging` (App.xaml.cs:155) logs it to `app-errors.log` (`AppDiagnostics.Log("ui", ...)`) and sets `Handled = true`, so the app keeps running. No "Restore failed" dialog (MainWindow:1591-1612 is only reached when `RestoreAsync` RETURNS `!Ok`), no refresh by hand (1583 skipped; but `_provider.Reload()` already raised `RegistryChanged`, so the library does refresh in the background). A person sees the UI freeze, thaw, and nothing said.
- Entry 2 (startup recovery): worse. The throw escapes `HandleInterruptedClearAsync` and `OnFirstActivated` itself. `_loaded = true` was set on line 285, so it never reruns, and everything after the recovery block is skipped: the interrupted-restore check, `RecoverInterruptedMoves`, and `ViewModel.LoadAsync()` (MainWindow:300-307). The window opens with the library never loaded, unless something else also triggers `LoadAsync` (not verified).
- Even the success-with-failure shape is silent: `SafeClearSummary.RestoreNotes(result)` returns null on `!Ok`, so `ShowRestoreNotesAsync` (MainWindow:361-377) shows nothing for a refused restore; entry 2 would be silent even if Core returned a refusal.

## State on disk after a throw

Order inside the branch matters: top-level launcher state is restored FIRST (games.json, themes, profile, app-settings overwritten, registry reloaded), then each game is replayed. A throw in `ReplayGame` leaves:
- launcher state: already the archived one (registry reloaded);
- the game: a mix. Step 1 data-dir files copied one at a time (each whole-old or whole-new via `.rp-tmp` + replace); step 2 moved files back one at a time; remainder, loader enable state, turn-ons and Plugins.txt not run (so mods the reset turned off stay off);
- 805 is the worst single case: the file is deleted and replaced BEFORE the hash check, so the game folder holds a file whose hash does not match the manifest, and nothing rolls it back. 799/831/1010 delete their `.rp-tmp` and leave the destination as it was. 787/823 throw before writing that file;
- a second game in the same point is never reached;
- `RestoreMarkers.ClearLastClear` (line 590) is not run, so the "undo your reset" marker stays (nothing in the App reads it today); the point stays in the list, so the person can retry from Settings;
- the gate is released (the `finally`).
Retrying is safe by design: `ReplayGame` is overwrite-per-file ("restore replays over a known layout"), `TurnBackOn` reconciles against one listing, and `CopyTreeVerifiedOverwrite` never relies on the destination being absent.

## Does RestoreJournal cover it?

No. `RestoreJournal.Write` is called in exactly one place, `RestoreKindPoint` (Orchestrator:645), after the pre-restore snapshot and before the overlay. The non-kind branch writes no journal, so `pending-restore.json` does not exist for a failed Safe Clear restore and `DetectInterruptedRestore` (MainWindow:297) returns null on the next launch. Nothing on the next launch says a restore stopped partway. What a restart can show: for entry 2 only, the `safe-clear.lock` is still there (a successful `RestoreAsync` also never deletes it; only `SafeClearAsync` end, `DiscardPartial` and `SafeClearLock.Acknowledge` do), so "A reset didn't finish ... Restore your saved setup now?" returns every launch. That is a separate wart from the same code, noted here because it makes the retry accidental; I did not run it live.

## How other restore paths catch and show a failure (the pattern to copy)

- Core, `RestoreKindPoint`: `try { applied = RestorePointEngine.ApplyOverlay(...); } catch (Exception e) when (e is not OperationCanceledException) { return Refused(CoreText.Format("RestorePoint_Kind_FinishFailed", CoreTextArg.MessageOf(e), undo)); }` (Orchestrator:651-658) and the same for `PlanOverlay` (634) and `RestoreJournal.Write` (645-649). Key text, `CoreStrings.resx:431-434`.
- App, Settings entry: `MainWindow.xaml.cs:1585-1612` builds the "Restore failed" `ContentDialog` from `r.RefusedReason` (or the conflicts sentence) with an OK button; applied only when `RestoreAsync` returns `!Ok`.
- App, Safe Clear itself: `SafeClearDialog.xaml.cs:70-76` shows `result.RefusedReason` in an error `InfoBar`, and 94-100 catches `Exception` into the same bar (as `Reset failed: {ex.Message}`, raw).
- App, Patch Day: `PatchDayDetector.cs:121-123` `catch (Exception e)` persists `ErrorRemedy.Describe(e)` / `DescribeEnglish(e)`.

## Smallest fix

Core (one place): in the non-kind branch of `RestoreAsync`, wrap everything from `RestoreTopLevelFrom(rpDir)` through the `foreach` in `try { ... } catch (Exception e) when (e is not OperationCanceledException) { return new RestoreResult(false, CoreText.Format("RestorePoint_Restore_FinishFailed", CoreTextArg.MessageOf(e)), Array.Empty<RestoreConflict>(), warnings); }`. Do not call `ClearLastClear` on this path. New whole-sentence key, for example "626 couldn't finish restoring your setup: {0} Some of it may already be back. Nothing in the restore point was changed, so restoring it again finishes the job." (no undo-snapshot clause: a Safe Clear restore takes none, unlike `Kind_FinishFailed`). This returns the failure through the path Entry 1 already renders: `r.RefusedReason` into the "Restore failed" dialog at MainWindow:1591-1612, with the existing `RegistryChanged` refresh.
App (one place): MainWindow:451 must show the refusal. Pull the "Restore failed" dialog (1585-1612) into one helper and call it from both sites; `ShowRestoreNotesAsync` returns silently on `!Ok` today, so Core alone does not fix entry 2.

Which throws become user-facing: all six, because `MessageOf(e)` puts the inner message into `RefusedReason`. That moves them from `// not-prose: LOG` to six whole-sentence keys: 787 and 823 (two "Restore refused" forms: game folder vs install root), 805 (checksum), 799, 831 and 1010 (three verify-failed forms: moved file, framework file, archived path). Throw types stay IS-A: `CoreInvalidOperationException` for 787/805/823, `CoreIOException` for 799/831/1010, with `ICoreText` args; the keys must reproduce today's English byte-for-byte (RestoreEnglishPinsTests:1267, 1273, 1280 are whole-string pins and stay green unchanged). Move the exact-type asserts to `ThrowsAny<>`: RestoreEnglishPinsTests:1266, 1272, 1278 and SafeClearReviewRegressionTests:249, 266. `EnglishOnDiskTests` is unaffected (the refusal is not persisted: `RestoreResult` is returned, not written). Remove the six `not-prose: LOG` markers; the fence baseline for `RestorePointEngine.cs` does not move (the markers hide them today; a keyed literal-free line is not counted).

## Tests for this path

Existing: direct `ReplayGame` throws only (RestoreEnglishPinsTests:1253-1282 pins text and types; SafeClearReviewRegressionTests:249, 266 type-only; RestorePointEngineReplayTests:61 any-exception plus a "nothing written" assert). `RestoreAsync` non-kind failures: none; the `RestoreAsync` tests are all kind refusals (`RestorePointOrchestratorKindRestoreTests`, 138-444) or the happy path (`RestorePointOrchestratorRestoreTests`). There is no App test (the App layer is headless-untestable), so the MainWindow:451 change is a smoke-checklist entry (`docs/smoke-tests/pending.md`), not a unit test.
New test to write, following `SafeClearReviewRegressionTests` / `RestoreEnglishPinsTests` fixtures (`PakGame`, `Make(p)`, `Provider`): SafeClear a vanilla point, corrupt a `vanilla-moved` file (same size, different bytes, so the manifest sha fails: 805) and `await orch.RestoreAsync(Ts, default)`; assert it does not throw, `Ok == false`, `RefusedReason` is the keyed sentence containing the checksum text, the top-level games.json is the restored one, and `last-clear.json` is still present. A second case with an escaping `MovedFile` (787). Run both under `PseudoTable` and assert the sentence comes out in `[...]` brackets.

## Open questions

1. Premise: confirm that "undo-reset" means the Safe Clear point restore (the only path that reaches `ReplayGame`), not the `beforeRestore` snapshot (already caught). The fix above is for the former.
2. Should the catch be per game (a failed second game does not hide the first's success) or whole-restore? The proposal returns a refusal for the whole restore because a "Restored, with notes" on a half-restored game is worse; per-game catching would need a new warning shape.
3. Should the 805 case (a hash-mismatched file already in place) roll back? Today it does not; this is reversibility-adjacent (the file the game folder now holds is a bad copy). Out of scope for L2; worth a task.
4. Also fix the stale `safe-clear.lock` after a successful interrupted-clear restore? Separate bug, same code. Not verified live.
5. Entry 2: add a try/catch around the recovery block in `OnFirstActivated` so a recovery failure can never skip `LoadAsync()`, regardless of what Core does? It is cheap and the failure mode (library never loads) is severe.
6. Saves labels 74/81/145 and the SaveType labels the manifest feed supplies: data (leave English, not-prose) or table entries? And should the ER/BND4 diagnostics keep their developer wording ("Bisect against a real save", "fixture") or be softened for people? Softening breaks byte-identical.
7. `IncompleteMark` coupling: OK to add an `Incomplete` bool to `SaveCharacter` in this PR (fixes the capital-I bug as a side effect)?
8. SaveBundle: confirm PR 7.
