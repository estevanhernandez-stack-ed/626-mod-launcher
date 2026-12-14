# L2 PR 7c inventory: profiles and transport

Source: scanner replica (a line-for-line Python port of `CoreProseScanner`: raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule) over the ten 7c files plus every other file under `src/ModManager.Core/Transport/`. 56 counted segments in scope, and every file matches `core-prose-baseline.txt` exactly (Transport/ProfileReport 16, Transport/ProfileRestore 13, Transport/SaveBundle 7, Themes 6, Transport/PendingRestore 4, Transport/PersonalDataScan 3, ArchiveReader 2, BulkSnapshot 2, Tools/ToolRegistry 2, Transport/SafeExtractPath 1). No mismatch. The other three Transport files (`CredentialScan.cs`, `ProfileArchive.cs`, `SaveSeam.cs`) scan to 0 and are not on the baseline. A second pass for literals the fence cannot see is in *Hand-convert list*.

Class: UI = a person reads it in the App; AGENT = the MCP tool returns it (`+A` = the agent also reads it); LOG = thrown or logged but never read by a person; INTERNAL = matcher, token, identity, format string, fence false positive (gets a `// not-prose` marker); PERSISTED = written to disk; CATALOG = data in a catalog record (names, descriptions).
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts the exception type; UNPINNED = nothing. A test that compares a function to itself is UNPINNED for the English and is marked SELF.

A segment is a regex capture, not a sentence. One sentence spread over `+`-joined lines is several segments (ProfileRestore 84-85 is one sentence, three segments), and a nested quote inside an interpolation hole splits one literal in two (ProfileReport 54, 62, 134; Themes 179, 213). The ternary arms `""` / `"s"` / `"is"` / `"are"` inside those holes are invisible to the fence. The source has em-dash characters (shown as `-` here; where a hyphen-minus and an em-dash differ in the source, the table says so).

Abbreviations. SD `src/ModManager.App/SettingsDialog.xaml.cs`, SVD `src/ModManager.App/SavesDialog.xaml.cs`, MW `src/ModManager.App/MainWindow.xaml.cs`, MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, NTD `src/ModManager.App/NewThemeDialog.xaml.cs`, TCD `src/ModManager.App/Tools/ToolConfigureDialog.xaml.cs`, HBS `src/ModManager.App/Services/HeldBackupsService.cs`, ER `src/ModManager.Core/ErrorRemedy.cs`, GSS `src/ModManager.Core/GameStateStrip.cs`, AST `src/ModManager.Mcp/Tools/AppStateTools.cs`, IT `src/ModManager.Mcp/Tools/IntakeTools.cs`. Tests under `tests/ModManager.Tests/`: PRT ProfileReportTests, PRST ProfileRestoreTests, PDT PendingRestoreTests, SBT SaveBundleTests, SHBT ShareableBundleTests, SEPT SafeExtractPathTests, ART ArchiveReaderTests, BST BulkSnapshotTests, TCRT ThemesContrastReportTests, TRT Tools/ToolRegistryTests, ASTT Mcp/AppStateToolsTests, ASFT AppSettingsFileTests, GSST GameStateStripTests.

## How text reaches a person on this surface (read this first)

Four routes. Unlike 7b, **7c throws**: 11 thrown sentences, 9 of them reach a person through `ErrorRemedy.Describe`'s default arm.

- **Composed strings on result records, shown once.** `ProfileReport.Headline` (SD:197 `ArchiveStatusText`, SD:228 `ArchiveReportHeadline`), `ProfileReportText.DetailFor` (SD:278 `ArchiveGameDetail.<id>`), `RestoreResult.Summary` (SD:616 `ArchiveRestoreStatus`, MW:2046-2047 status line), `PersonalDataScan.MessageFor` (SD:151, SD:381, SVD:837), `BulkSnapshot.Reassurance` (MVM:1889, 1935 `StatusText`). Composed when read, never stored. The keyed form is `CoreText.Format` / `Plural` at the same site.
- **Noun-phrase fragments other sentences finish.** `PendingRestore.Describe` is the `{0}` of the keyed `StateStrip_BackupDetail` (MVM:619 -> GSS:303) and the subject of two App sentences (MW:1996-2003, "... is held for this game" / "... will be put back"). `RestoreOutcome.Skipped` ("the game is running", ...) is spliced into `Summary` as `"{GameId} - {Skipped}"` (ProfileRestore:89). `Themes.ContrastReport` lines are spliced after "Readability heads-up: " by App literals (NTD:50, MVM:826).
- **Thrown, then `ErrorRemedy.Describe`.** Every App call site of `ProfileRestore.Restore` (SD:624, MW:2049), `SaveBundle.Create` / `Restore` (SVD:844, 955, 1102) catches `Exception` and shows `ErrorRemedy.Describe(ex)`. For an `InvalidOperationException` that is the default arm: `Sentence(e.Message) + " If it keeps happening, try again after a Refresh."` (ER:64). A `CoreInvalidOperationException` takes the same arm, and `BodyEnglish` reads `CoreTextLog.English(e)`. For a `FileNotFoundException` or `DirectoryNotFoundException` the message is **never shown**: ER:37 and ER:63 replace it with `ErrorRemedy_Missing`. `ToolRegistry` and `ArchiveReader` messages are shown raw as `ex.Message` (MVM:4868, MVM:4827) and returned raw to the agent (IT:189, IT:199). `PendingRestore.Hold`'s two throws are swallowed by its only caller (SD:530 `catch { }`).
- **Agent-only.** `Themes.UnusableThemeFile.Reason` is read only by `list_themes` (AST:52) and `apply_theme`'s refusal (AST:84-88, written to the agent audit through `WriteTools.Refuse`). The App reads `UserThemeLoad.Themes` only (`ThemeService.cs:42`).

Agent reach (`src/ModManager.Mcp` grep for Transport, ProfileReport, ProfileRestore, PendingRestore, SaveBundle, PersonalDataScan, SafeExtractPath, BulkSnapshot: **no hits**). The agent reaches 7c through three doors: `Themes.ContrastReport` (`list_themes` AST:50, `apply_theme` AST:143), `Themes.LoadUserThemes(...).Unusable` (AST:52, 84-88), and the `ToolRegistry` / `ArchiveReader` messages as `reason = e.Message` in `intake` (IT:189 UE4SS Lua, IT:199 tool). `McpCulture.Pin` makes every one of them English.

**What is persisted, exactly.** No composed sentence in 7c is written to disk. The persisted strings are tokens and names:
- `bundle.json` and the profile archive manifest carry `excluded[].reason` and `notices[].reason` as tokens (`CredentialScan.Reason` "credential", `SaveSeam.Reason` "character", `PersonalDataScan.Reason` "personal", `ReasonFor` "steam-account-id"). They are compared by value at SD:363-368 (`ExcludedByReason.TryGetValue`) and PersonalDataScan:48. All one-word or kebab: invisible to the fence, INTERNAL, never keyed.
- `held.json` stores only `heldUtc`. `RestoreOutcome.Skipped` and `Summary` are never stored.
- `BulkSnapshot.NameFor` produces a **profile name** that becomes a profile file (`Scanner.SaveProfileAsync`, MVM:1914) and is matched by `IsAutomatic` (`StartsWith("Before ")`). Its "bulk change" and the `Prefix` are persisted data.
- `SaveManager.Backup(..., "before-restore", ...)` (ProfileRestore:209, SaveBundle:285) writes a snapshot label token, matched by PRST:99 and SBT:209 and quoted by an App literal (SVD:952). Invisible to the fence, INTERNAL.
- `tools.json` is persisted; its two error messages are not.

So 7c needs **no `StoredText`**. The `// not-prose` markers cover the persisted profile-name default and the agent-only theme reasons.

## Transport/ProfileReport.cs (16: UI 15, INTERNAL 1)

Display: `Headline` -> SD:197 (status line under the archive buttons) and SD:228 (flyout heading, id `ArchiveReportHeadline`). `DetailFor` -> SD:278 (per-game line, id `ArchiveGameDetail.<id>`). Not persisted, not agent-visible. Smoke scripts read `ArchiveReportHeadline` for display only (`smoke-profile-restore.ps1:76`, `smoke-real-restore.ps1:72`, `smoke-held-backup.ps1:70`), never match it.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 48 | This archive has no games in it. | UI | no | whole | PINNED PRT:108-109 | SD:197, 228 |
| 54 | {total} game{(total == 1 ? "" : "s")}, | UI | no | **two counts in one sentence**: game plural (`"s"` arm invisible) then file plural, then optional "backed up" clause (line 56). Segment 1 of 2 | PARTIAL PRT:94 (`Contains("3 games")`) | SD:197, 228 |
| 54 | , {files:N0} file{(files == 1 ? "" : "s")} | UI | no | file plural; `N0` follows `CurrentCulture` (ruling C, keep `{n:N0}` in the key) | UNPINNED | same |
| 56 | , backed up {made} | UI | no | optional clause, a branch of the head. `made` is `WhenMade` output, a pre-formatted date | UNPINNED | same |
| 59 | You already have all of them. | UI | no | whole, second sentence (joined by `". "`) | PARTIAL PRT:98 | same |
| 61 | None of them are set up on this machine yet. | UI | no | whole | PARTIAL PRT:101 | same |
| 62 | {here} of them {(here == 1 ? "is" : "are")} | UI | no | **verb agreement inside a ternary** (`is`/`are` invisible). Clause 1 of the mixed branch | PARTIAL PRT:95 (`"1 of them is set up here"`) | same |
| 62 | ) set up here; | UI | no | the tail of the same clause after the nested quote | same | same |
| 63 | {total - here} {(... "is" : "are")} waiting on the game. | UI | no | clause 2, a **second count with its own verb agreement**. See ruling 1 | PARTIAL PRT:96 (`"2 are waiting on the game"`) | same |
| 119 | yyyy-MM-dd HH:mm | INTERNAL | no | a date format; the fence reads `yyyy`, `MM`, `HH`. Marker. Note `:` in a custom format is the culture's time separator | UNPINNED (PRT:166-167 only the empty cases) | inside 56 |
| 126 | {n:N0} save files ({Human(bytes)}) | UI | no | **always plural "files"**: 1 save file reads "1 save files" (bug list). A list item joined by `"  ·  "` | PARTIAL PRT:140 (`"79 save files"`) | SD:278 |
| 127 | {n} mod{(n == 1 ? "" : "s")} | UI | no | plural, **no `N0`** (unlike 126); list item | PARTIAL PRT:141 (`"2 mods"`) | SD:278 |
| 132 | `  ·  not set up here yet` | UI | no | a fragment appended after the list separator | PARTIAL PRT:152 | SD:278 |
| 134 | `  ·  {n} mod{(n == 1 ? "" : "s")}` | UI | no | plural, fragment after the separator; segment 1 of 2 | PARTIAL PRT:143 (`"1 mod not installed here"`) | SD:278 |
| 134 | ) not installed here | UI | no | tail of the same fragment | same | SD:278 |

Hidden in the same method (hand-convert): `"settings"` (128) and `"nothing"` (129), one word each, both list items a person reads (PARTIAL PRT:142, 159). `Human()` (106-113): `{v:0.#}` follows `CurrentCulture`, units `B`/`KB`/`MB`/`GB`/`TB` are English (L6 carry, as 7a's `Mb()`).

Keys (recommended shape, see ruling 1): `ProfileReport_NoGames`; `ProfileReport_Head_one/_other` ("{0} game, {1} ({2})." / "{0} games, {1} ({2}).") and `ProfileReport_HeadMade_one/_other` (same plus ", backed up {3}."), where `{1}` is the shared counted phrase `Transport_FileCount_one/_other` ("{0:N0} file" / "{0:N0} files"); `ProfileReport_AllHere`; `ProfileReport_NoneHere`; `ProfileReport_SomeHere_one/_other` ("{0} of them is set up here;" / "... are ...") and `ProfileReport_SomeWaiting_one/_other` ("{0} is waiting on the game." / "... are ..."); `ProfileReport_DetailSaves` ("{0:N0} save files ({1})", byte-identical, ruling 3); `ProfileReport_DetailMods_one/_other`; `ProfileReport_DetailSettings`; `ProfileReport_DetailNothing`; `ProfileReport_DetailNotHere` ("not set up here yet"); `ProfileReport_DetailMissing_one/_other`. 14 names plus the shared `Transport_FileCount`, 22 resx entries counting the shared family. The `"  ·  "` separator stays in code (L6). One marker (line 119).

## Transport/ProfileRestore.cs (13: UI 10, UI-thrown 3)

Display: `Summary` -> SD:616 (`ArchiveRestoreStatus`, followed by an App tail at SD:617-619) and MW:2046-2047 (status line, with an App EA tail at MW:2046). Not persisted, not agent-visible. **Smoke scripts match this English**: `smoke-real-restore.ps1:96` (`-match "Restored 1 game"`), :98 (`-notmatch "Restored 1 game - 0 file"`, em-dash), `smoke-profile-restore.ps1:108` (`"Restored|skipped|running"`), `smoke-held-backup.ps1:131` (`"Restored"`). They hold under the English UI only (L3 note).

Thrown messages: `InvalidOperationException` at 125-126 and 129-131. Callers: SD:612 and MW:2026, both `catch (Exception)` -> `ErrorRemedy.Describe` default arm. No Core `catch` on the path. Tests assert the exact type: PRST:203 (`Throws<InvalidOperationException>`, `Contains("newer version")`), PRST:244 (junk file). Both move to `ThrowsAny<InvalidOperationException>` with a `CoreInvalidOperationException`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 75 | Nothing was selected, so nothing changed. | UI | no | whole | PINNED PRST:217 | SD:616, MW:2047 |
| 78 | Nothing was restored. | UI | no | whole; head when every game was skipped | UNPINNED | same |
| 79 | Restored {did.Count} game{(... "" : "s")} - | UI | no | **two counts**: games (plural arm invisible) and files (line 80). Em-dash | PARTIAL PRST:232 (`"Restored 1 game"`); smoke `"Restored 1 game"` | same |
| 80 | {TotalFiles:N0} file{(... "" : "s")} ({Human(TotalBytes)}). | UI | no | the same "N file(s)" phrase as ProfileReport:54. `N0`, `Human()` | UNPINNED | same |
| 84 | {moved} mod file{(moved == 1 ? "" : "s")} | UI | no | plural on `moved`, **no `N0`**; leading space is the sentence join. Segment 1 of 3 | PARTIAL PRST:315 (`"1 mod file"`) | same |
| 84 | ) came from a different folder than | UI | no | segment 2 | PARTIAL PRST:316 (`"different folder"`) | same |
| 85 | this machine uses, and went to the main mod folder. | UI | no | segment 3 (leading space in the literal) | UNPINNED | same |
| 126 | That file is not a 626 backup, or its description could not be read. Nothing was changed. | UI (thrown) | InvalidOperationException | whole. A third variant of this sentence lives in PendingRestore:66 ("Nothing was held.") and an App literal at SD:189 (no second sentence); SaveBundle:270 is a fourth ("not a save bundle") | TYPE-only PRST:244 | ER default arm via SD:624, MW:2049 |
| 130 | This backup was made by a newer version of the launcher (format {manifest.ArchiveVersion}). | UI (thrown) | InvalidOperationException | segment 1 of 2; `{0}` an int | PARTIAL PRST:205 (`"newer version"`) | same |
| 131 | Update, then try again - nothing was changed. | UI (thrown) | same | segment 2, **em-dash** (SaveBundle:275 uses a hyphen-minus). ER then appends "If it keeps happening, try again after a Refresh.": a double "try again" (bug list, as 7a) | same | same |
| 145 | this backup does not contain that game | UI (fragment) | no | `RestoreOutcome.Skipped`, a lowercase reason spliced at line 89 into `"{GameId} - {Skipped}"`. Compared by value in tests only | PINNED PRST:149 (`Equal`), PARTIAL PRST:235 | inside `Summary` |
| 157 | the game is running | UI (fragment) | no | same | PINNED PRST:119, 137 | same |
| 197 | this backup holds nothing for the parts you chose | UI (fragment) | no | same | UNPINNED | same |

Hidden (hand-convert): line 88 `$" {Skipped.Count} skipped: "` (one word after holes), line 89 `$"{s.GameId} - {s.Skipped}"` and the `"; "` join, the trailing `"."`, and the plural arms. `{GameId}` is the id, not the game name (bug list).

Keys: `ProfileRestore_NothingSelected`; `ProfileRestore_NothingRestored`; `ProfileRestore_Restored_one/_other` ("Restored {0} game - {1} ({2})." / "... games ..."), `{1}` = `Transport_FileCount`; `ProfileRestore_Relocated_one/_other` (whole sentence, `{0}` without `N0`); `ProfileRestore_Skipped` ("{0} skipped: {1}."), `{1}` the list; `ProfileRestore_SkippedItem` ("{0} - {1}"); `ProfileRestore_NotABackup`; `ProfileRestore_NewerFormat` ("This backup was made by a newer version of the launcher (format {0}). Update, then try again - nothing was changed.", em-dash); `ProfileRestore_SkipNotInBackup`, `ProfileRestore_SkipGameRunning`, `ProfileRestore_SkipNothingForParts`. 11 names, 13 resx entries. The `"; "` join stays in code (L6).

## Transport/SaveBundle.cs (7: UI-thrown 5, LOG 2)

Thrown messages, all reached through `SaveBundle.Create` (SVD:825, 1090) or `SaveBundle.Restore` (SVD:949), each `catch (Exception)` -> `ErrorRemedy.Describe`. `SaveBundle.Restore` has no other caller (`ProfileRestore` extracts on its own). No Core `catch` on the path.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 151 | Shareable needs this game's world/character seam, which is not curated. | LOG | NotSupportedException | **programming guard by its own comment (145-147)**: the UI offers no share for a game without a seam. Marker, `// not-prose: programming guard, the panel never asks (see the comment above)` | PARTIAL SBT:274 (`"seam"`); TYPE-only SHBT:131, 133 | ER default arm, unreachable |
| 154 | Save folder not found: {saveDir} | LOG | DirectoryNotFoundException | **never shown**: ER:63 replaces a `DirectoryNotFoundException` with `ErrorRemedy_Missing`, and every caller goes through ER. No keyed stand-in exists for this type. Marker, `// not-prose: ErrorRemedy shows its own sentence for this type; the message is never read` | UNPINNED | none |
| 270 | That file is not a save bundle, or its description could not be read. Nothing was changed. | UI (thrown) | InvalidOperationException | whole | TYPE-only SBT:304 | ER via SVD:955 |
| 274 | This bundle was made by a newer version of the launcher (format {manifest.BundleVersion}). | UI (thrown) | InvalidOperationException | segment 1 of 2 | PARTIAL SBT:242 | same |
| 275 | Update, then try again - nothing was changed. | UI (thrown) | same | segment 2, **hyphen-minus** (ProfileRestore:131 has an em-dash): separate key, byte-identical | same | same |
| 280 | That bundle is a save for {manifest.Game.Name ?? manifest.Game.Id}. Restoring it here | UI (thrown) | InvalidOperationException | segment 1 of 2; `{0}` is the bundle's own game name, untrusted data | PARTIAL SBT:226, 430 (`"different game"`) | same |
| 281 | would replace a different game's save. | UI (thrown) | same | segment 2 | same | same |

Exact-type asserts to move to `ThrowsAny<InvalidOperationException>`: SBT:223, 239, 304, 426 (and SBT:259, which is SafeExtractPath's throw). SHBT:131/133 stay exact (marker keeps `NotSupportedException`).

Keys: `SaveBundle_NotABundle`, `SaveBundle_NewerFormat`, `SaveBundle_WrongGame`. 3. Markers: 2.

## Themes.cs (6: UI+A 2, AGENT 2, INTERNAL 2)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 179 | `0 0 {t.AccentBloom.Blur}px {HexToRgba(t[` | INTERNAL | no | a CSS `box-shadow` value; the nested `"accent"` splits it | UNPINNED as text | CSS var `--accent-bloom` |
| 179 | `], t.AccentBloom.Alpha)}` | INTERNAL | no | second half of the same literal. One marker covers the line | same | same |
| 213 | {fg} on {bg} is {ratio.ToString( | UI+A | no | one sentence split by the nested `"F1"`. `fg`/`bg` are theme **token names** (`text_secondary`, `bar_bg`): data, English. The ratio is formatted **invariant** `F1` on purpose; keep it a pre-formatted `{2}` so the key stays byte-identical in every culture (ruling 5). "4.5:1" stays in the key | PARTIAL TCRT:25, 32, 39 (`Contains("text")`, `"danger"`, `":1"`); ASTT:239 count only | NTD:50 (after an App "Readability heads-up: "), MVM:826 status line; agent `contrastWarnings` AST:50, 143 |
| 213 | , System.Globalization.CultureInfo.InvariantCulture)}:1 - below the 4.5:1 readability floor. | UI+A | no | segment 2, em-dash | same | same |
| 244 | not theme JSON | AGENT | no | `UnusableThemeFile.Reason`, read only by the agent (AST:52, 86) and written into the agent audit (`apply_theme` refusal). Ruling D: marker | PINNED ASFT:99, ASTT:94 (`Equal`) | agent only |
| 248 | missing required colors: | AGENT | no | same, with a `", "` list of token names joined in code | PARTIAL ASTT:110 (`StartsWith`), :224 (`Contains`) | agent only |

Not persisted: the comment at MVM:820 says contrast is derived, never stored. The built-in theme names (`"Forge"`, `"Obsidian"`, ... lines 75-105) are one word each, invisible, and are catalog names returned to the agent as `name`: leave them (L6 decides if theme names translate).

Keys: `Themes_ContrastBelowFloor` ("{0} on {1} is {2}:1 - below the 4.5:1 readability floor."). 1. Markers: 3 lines (4 segments).

## Transport/PendingRestore.cs (4: UI-thrown-but-swallowed 2, UI fragment 2)

Thrown: `InvalidOperationException` at 65-66 and 70-71. The only caller is `HBS:25` <- SD:529, inside `try { ... } catch { }`: **no person ever reads these today**. Tests: PDT:121 `Throws<InvalidOperationException>` (exact) -> `ThrowsAny`. No Core catch.

`Describe(HeldGame)` (205-219) is a **noun phrase** that two sentences finish: `StateStrip_BackupDetail` ("{0} from an earlier backup are waiting for this game - ...", GSS:303 via MVM:619) and MW:1996-2003 (App: "{x} is held for this game." / "{x} will be put back into this install."). Not persisted (`HeldGame` is read from the archive each time).

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 66 | That file is not a 626 backup, or its description could not be read. Nothing was held. | UI (swallowed) | InvalidOperationException | whole; differs from ProfileRestore:126 in its last word | TYPE-only (none hits this branch) | none today (SD:530 swallows) |
| 71 | This backup does not contain {gameId}, so there is nothing to hold. | UI (swallowed) | InvalidOperationException | whole; `{0}` is the **id**, not a name | TYPE-only PDT:121 | none today |
| 209 | {held.ModFileCount:N0} mod file{(... "" : "s")} | UI (fragment) | no | plural; joined to 211 with `" and "` (hand-convert) | PINNED PDT:197-198 (whole) | GSS:303, MW:1996, 2000 |
| 211 | {held.SaveFileCount:N0} save file{(... "" : "s")} | UI (fragment) | no | plural | PINNED PDT:197, 199 | same |

Hidden (hand-convert): line 215 `"Settings"` (one word, **capitalised** because it opens the strip sentence; PINNED PDT:200) and line 217 `" and "`. **Agreement bug**: `StateStrip_BackupDetail` says "are waiting", so 1 mod file reads "1 mod file from an earlier backup are waiting", and the App's MW:1997 says "12 mod files and 79 save files is held" (bug list).

Keys: `PendingRestore_NotABackup`, `PendingRestore_NotInBackup`, `PendingRestore_ModFiles_one/_other`, `PendingRestore_SaveFiles_one/_other`, `PendingRestore_Settings`, `PendingRestore_Both` ("{0} and {1}"). 6 names, 8 resx entries. Ruling 4 decides whether the two swallowed throws are keyed.

## Transport/PersonalDataScan.cs (3: UI 3)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 51-53 | It also carries your Steam account id (steam_autocloud.vdf), which is how Steam tracks cloud saves. That is fine for moving between your own machines - but it does identify you, so this is not a file to post publicly. | UI | no | one paragraph, three segments, **hyphen-minus** " - but". File name and "Steam" stay inside the key. Appended to App sentences with `" "` (SD:158, SVD:842) | PARTIAL SBT:506-508 | SD:151 (after a backup), SD:381 (archive flyout), SVD:837 (after packing) |

Not persisted. Composed from persisted tokens: `Reason = "personal"` (23) and `"steam-account-id"` (33, compared at 48). Both INTERNAL, invisible.

Keys: `PersonalData_SteamAccountId`. 1.

## ArchiveReader.cs (2: UI-thrown 2, both nearly unreachable)

`Handle.Extract` throws. Callers: DirectInject:781, 870; Scanner:2091, 2179, 2322; Ue4ssLuaInstaller:96. Every caller passes an entry name taken from `EntryNames`, so line 56 fires only if the archive changes under an open handle. Line 60 fires only with `overwrite: false` on an existing file: DirectInject:870 checks `Exists` first (line 868), Ue4ssLuaInstaller:96 writes into a fresh GUID staging folder. Where they do fire, the message is shown **raw**: MVM:4827 (`luaFailures`, `ex.Message`), Scanner:2190 (`SkippedItem` reason), IT:189 (agent `reason`). A `FileNotFoundException` through `ErrorRemedy` shows `ErrorRemedy_Missing` instead.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 56 | Archive entry not found: {entryName} | UI (raw) +A | FileNotFoundException | whole; `{0}` an entry key. Keyed stand-in: `CoreFileNotFoundException(key, args, fileName: entryName)` keeps the type for ER:37, 63 | TYPE-only ART:132 (`ThrowsAny<Exception>`, needs no move) | MVM:4827, Scanner:2190, IT:189 |
| 60 | The file '{destAbs}' already exists. | UI (raw) +A | IOException | whole; deliberately the BCL's own wording (comment line 58). Keyed stand-in: `CoreIOException`. No `catch (IOException)` matches its text | TYPE-only ART:106 (`ThrowsAny<Exception>`) | same |

Keys: `ArchiveReader_EntryNotFound`, `ArchiveReader_DestExists`. 2. Alternative: markers, as text that mirrors the BCL (ruling 6).

## BulkSnapshot.cs (2: PERSISTED 1, UI 1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 28 | bulk change | PERSISTED | no | default operation word inside a **profile name** (`NameFor` -> `Scanner.SaveProfileAsync`, MVM:1913-1914, a file on disk), matched by `IsAutomatic` via `Prefix` "Before " (invisible). Unreachable from the App (both callers pass an operation: MVM:1932 `$"apply {MODE}"`, and the bulk toggle's own word). Marker, `// not-prose: part of a profile name, written to disk and matched by IsAutomatic` | PINNED BST:45-46 | profiles list (as a name) |
| 43 | Saved your current set as "{profileName}" - restore it from Profiles. | UI | no | whole, em-dash, escaped quotes stay in the key. `{0}` is the English profile name (L6 note). Names the App's **Profiles** surface (L3 coupling, as 7b's "Play") | PARTIAL BST:55-56 | MVM:1889, 1935 status line |

Keys: `BulkSnapshot_Saved`. 1. Marker: 1.

## Tools/ToolRegistry.cs (2: UI (raw) +A 2)

Both throw `InvalidDataException` (sealed) and splice the inner `e.Message`. Catch sites:
- **MVM:1301 `catch (InvalidDataException)`**: by name. `CoreInvalidDataException` is an `IOException`, not an `InvalidDataException`, so this `catch` must change to `catch (CoreInvalidDataException)` in the same commit (an App edit), or the tool list reload throws on a malformed `tools.json`.
- TCD:89, 117 `catch { }`: unaffected.
- `ToolIntake.Install` (ToolIntake:53) -> MVM:4868 `ex.Message` into `toolFailures` (UI, raw), IT:199 `reason = e.Message` (agent).
- TRT:77 `Assert.Throws<InvalidDataException>` -> `Assert.ThrowsAny<CoreInvalidDataException>`.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 34 | Couldn't read tools.json: {e.Message} | UI (raw) +A | InvalidDataException | embeds another failure's message: pass `CoreTextArg.MessageOf(e)`. File name stays in the key | TYPE-only TRT:77 (malformed case only) | MVM:4868, IT:199 |
| 43 | tools.json is malformed: {e.Message} | UI (raw) +A | InvalidDataException | same; inner is a `JsonException` | TYPE-only TRT:77 | same |

Keys: `ToolRegistry_ReadFailed`, `ToolRegistry_Malformed`. 2.

## Transport/SafeExtractPath.cs (1: UI-thrown 1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 50 | This archive tries to write outside the folder it was given ({relativeEntry}). Refused. | UI (thrown) | InvalidOperationException | whole; `{0}` is the attacker-chosen entry name (deliberately not the resolved path, comment 42-44). Thrown out of `ProfileRestore.Restore` (ProfileRestore:272, 309) and `SaveBundle.Restore` (SaveBundle:303), shown through ER | PARTIAL SEPT:63 (entry), PRST:191, SBT:262; TYPE-only SEPT:31-33, 39, 41, 60, PRST:186, SBT:259 (all exact `Throws<InvalidOperationException>` -> `ThrowsAny`) | SD:624, MW:2049, SVD:955 |

Keys: `SafeExtract_Outside`. 1.

## Hand-convert list (invisible to the fence)

| file:line | literal | why the fence misses it | action |
|---|---|---|---|
| ProfileReport.cs:54, 62-63, 127, 134 | `""` / `"s"`, `"is"` / `"are"` | one word, inside ternary holes | into the plural families |
| ProfileReport.cs:57 | `". "` | punctuation | the head key ends in "."; join sentences with `" "` |
| ProfileReport.cs:128 | `"settings"` | one word | `ProfileReport_DetailSettings` |
| ProfileReport.cs:129 | `"nothing"` | one word | `ProfileReport_DetailNothing` |
| ProfileReport.cs:131 | `"  ·  "` | no letters | list separator, stays in code (L6) |
| ProfileReport.cs:108, 112 | `"B"`, `"KB"`, `"MB"`, `"GB"`, `"TB"`, `{v:0.#}` | one word | size units, L6 carry (as 7a's `Mb()`); `Human()` is also called by SD:536 and ProfileRestore:80 |
| ProfileRestore.cs:79-80, 84 | `""` / `"s"` | ternary holes | plural families |
| ProfileRestore.cs:88 | `$" {Skipped.Count} skipped: "` | one word after hole removal | `ProfileRestore_Skipped` ("{0} skipped: {1}.") |
| ProfileRestore.cs:89 | `$"{s.GameId} - {s.Skipped}"`, `"; "`, `"."` | no words | `ProfileRestore_SkippedItem`; `"; "` stays in code (L6) |
| ProfileRestore.cs:209; SaveBundle.cs:285 | `"before-restore"` | one token | snapshot label, persisted and matched: INTERNAL |
| PendingRestore.cs:215 | `"Settings"` | one word | `PendingRestore_Settings` (capitalised, PINNED PDT:200) |
| PendingRestore.cs:217 | `" and "` | one word | `PendingRestore_Both` ("{0} and {1}") |
| PendingRestore.cs:43, 213 | `"held.json"`, `"game"` | tokens | file name and file-name fallback: INTERNAL |
| PersonalDataScan.cs:23, 33, 48 | `"personal"`, `"steam-account-id"`, `"steam_autocloud.vdf"` | tokens | persisted reasons, compared by value: INTERNAL |
| CredentialScan.cs:26; SaveSeam.cs:26 | `"credential"`, `"character"` | tokens | same: INTERNAL |
| BulkSnapshot.cs:20 | `Prefix = "Before "` | one word | persisted inside the profile name, matched by `IsAutomatic`: INTERNAL, stays English |
| SaveBundle.cs:56, 86-88, 201 | `"portable"`, `"bundle.json"`, `"save/"`, `".626save"` | tokens | persisted / file names: INTERNAL |
| Themes.cs:75-105 | `"Forge"`, `"Obsidian"`, ... | one word | built-in theme names (catalog data, agent `name`): leave for L6 |
| Themes.cs:124, 180 | `rgba(...)`, `"none"` | no prose | CSS: INTERNAL |
| Themes.cs:248 | `", "` | no letters | joins token names, agent-only: stays |

App literals in the same flows, outside the Core fence (L3): SD:150-158 (backup made: "Backed up N games - ...", "sign-in file(s) ... left out", "Snapshot history was left out."), SD:186, 189 ("Reading…", a third "not a 626 backup" sentence), SD:222, 352-353 (flyout heading, section titles), SD:300-302 (part checkboxes "Saves", "Mods", "Settings"), SD:308, 333, 365-371 ("Left out on purpose: ", per-reason phrases), SD:396-398, 437, 455, 464, 476, 509, 517, 535-538, 604, 617-619, SVD:832-842, 952, 1097-1100, MW:1993-2003, 2046, NTD:50-51, MVM:822-827.

## Plan inputs

### 1. Recommended 7c scope and counts

Files: the ten in the spec, **56 segments**, matching the baseline. The other three Transport files are already at zero.
- **Markers: 8 segments on 6 lines.** ProfileReport:119 (date format), SaveBundle:151 (programming guard), SaveBundle:154 (never-shown DNFE), Themes:179 (CSS, 2 segments), Themes:244 and 248 (agent-only reasons, ruling D), BulkSnapshot:28 (persisted profile name).
- **Conversions: 48 segments.** ProfileReport 15, ProfileRestore 13, SaveBundle 5, Themes 2, PendingRestore 4, PersonalDataScan 3, ArchiveReader 2, BulkSnapshot 1, ToolRegistry 2, SafeExtractPath 1.
- **About 43 key names, about 53 resx entries** (ProfileReport 14 + shared `Transport_FileCount`, ProfileRestore 11, SaveBundle 3, PendingRestore 6, PersonalDataScan 1, SafeExtractPath 1, Themes 1, ArchiveReader 2, BulkSnapshot 1, ToolRegistry 2). Larger than 7b's ~19 because the profile sentences are plural-heavy.
- **Thrown sentences: 11 converted** (`CoreInvalidOperationException` x8: ProfileRestore 2, SaveBundle 3, PendingRestore 2, SafeExtractPath 1; `CoreFileNotFoundException` x1 and `CoreIOException` x1 in ArchiveReader; `CoreInvalidDataException` x2 in ToolRegistry), plus 2 marked (SaveBundle `NotSupportedException`, `DirectoryNotFoundException`).
- **One App edit is required**: MVM:1301 `catch (InvalidDataException)` -> `catch (CoreInvalidDataException)`.
- **One PR** is fine. If a split is wanted, the seam is file-level: (a) Transport (ProfileReport, ProfileRestore, PendingRestore, PersonalDataScan, SaveBundle, SafeExtractPath: one display family, shared `Transport_FileCount`), (b) the four loners (Themes, BulkSnapshot, ToolRegistry, ArchiveReader).

### 2. English pins needed before anything moves

Write one `Pr7cEnglishPinsTests` (whole strings, invariant culture), then a `TransportReadsTheTableTests` under `PseudoTable`, branch by branch:
- **ProfileReport.Headline**, every branch whole, with and without a `CreatedUtc`: 0 games; 1 game 1 file (`"1 game, 1 file (... B), backed up ..."`); all here; none here; mixed with here=1/rest=2, here=2/rest=1, here=1/rest=1 (the `is`/`is` case), and a total with `files >= 1000` (pins `N0`'s `"1,000"` under invariant). Today only fragments.
- **ProfileReportText.DetailFor** whole: saves+mods+settings, 1 save file (`"1 save files"`, pins the bug byte-for-byte), 1 mod, nothing, not-here tail, missing 1 and 2.
- **RestoreResult.Summary** whole: nothing selected (PINNED), nothing restored with 1 skipped, restored 1 game 1 file, 2 games, relocated 1 and 2, skipped 2 (pins the `"; "` join and the trailing `"."`).
- **The thrown sentences** whole: ProfileRestore not-a-backup, newer format (em-dash); SaveBundle not-a-bundle, newer (hyphen-minus), wrong game with a name and with only an id; PendingRestore both; SafeExtractPath with an entry; ToolRegistry malformed (with a known inner message) and read-failed; ArchiveReader both. Then each through `ErrorRemedy.Describe` once, to pin the composed status line.
- **PersonalDataScan.MessageFor** whole.
- **PendingRestore.Describe**: PINNED already (PDT:197-200); add the `StateStrip_BackupDetail` composition with "1 mod file" so the agreement bug is a visible, pinned fact.
- **Themes.ContrastReport** one line whole (e.g. `"text on bg is 1.0:1 - below the 4.5:1 readability floor."`), **and the same line under a `de-DE` `CurrentCulture`** to pin that the ratio stays `1.0`, not `1,0`.
- **BulkSnapshot.Reassurance** whole.
- **Markers stay English (the load-bearing pins):** `BulkSnapshot.NameFor("", t)` under `PseudoTable` still returns `"Before bulk change ..."` and `IsAutomatic` still matches; `LoadUserThemes` reasons under `PseudoTable` still `"not theme JSON"` (ASFT:99, ASTT:94 already pin the value; add the PseudoTable run).
- **Agent side:** `list_themes` `contrastWarnings` English with the table in place (the `SharedSurfacesStayEnglishForTheAgentTests` model).
- Every converted literal gets its `conversion-ledger.txt` line. None of the plural families here has a singular without `{0}`.

### 3. Riskiest conversions

1. **Two counts in one sentence, three times.** ProfileReport:54 (games and files), ProfileRestore:79-80 (games and files), ProfileReport:62-63 (here and waiting, each with its own verb). `CoreText.Plural` takes one count. The plan must pick a shape (ruling 1) and every option is an L6 carry of some kind.
2. **The `catch (InvalidDataException)` at MVM:1301.** `InvalidDataException` is sealed, the stand-in is an `IOException`, and the App catches the old type by name. Missing this edit makes a malformed `tools.json` throw out of the tool-list reload instead of leaving it empty. The App is headless-untestable: a code-read check or a grep test is the only guard.
3. **Fragments that other sentences finish.** `PendingRestore.Describe` (subject of a Core key and two App sentences), `RestoreOutcome.Skipped` (lowercase reasons after an id), `ContrastReport` (after an App lead-in). Keying them keeps English byte-identical but leaves a translator half-sentences. Carry to L6.
4. **Exact-type asserts.** 15 `Throws<InvalidOperationException>` across PRST (3), SBT (5), PDT (1), SEPT (6) move to `ThrowsAny<InvalidOperationException>`; TRT:77 moves to `ThrowsAny<CoreInvalidDataException>`. SHBT:131/133 stay exact (marker).
5. **Near-identical sentences that must not be merged.** "Update, then try again" with an em-dash (ProfileRestore:131) and with a hyphen-minus (SaveBundle:275); "Nothing was changed." vs "Nothing was held."; the App's own third variant at SD:189. One key each, byte-identical.
6. **Culture-sensitive numbers.** `N0` counts and `Human()`'s `0.#` follow `CurrentCulture` (ruling C, fine to keep as `{0:N0}` in the key). The contrast ratio is deliberately invariant and must be passed pre-formatted. `WhenMade`'s `HH:mm` uses the culture's time separator.
7. **Smoke scripts match the English summary** (`smoke-real-restore.ps1:96, 98`, `smoke-profile-restore.ps1:108`, `smoke-held-backup.ps1:84, 114, 131`). Byte-identical English keeps them green; they break under any non-English UI (L3).
8. **No persisted sentence.** Every persisted string in 7c is a token or a name (bundle and archive reasons, `before-restore`, the snapshot profile name). No `StoredText`, no English-on-disk move.

### 4. Behavior bugs noticed (listed, not fixed)

- **"1 save files".** ProfileReport:126 has no singular: a game with one save file reads "1 save files (... B)".
- **"1 mod file from an earlier backup are waiting".** `StateStrip_BackupDetail` hardcodes "are" after `PendingRestore.Describe`; MW:1997 hardcodes "is" after the same phrase, so "12 mod files and 79 save files is held for this game".
- **Double "try again".** ProfileRestore:131 and SaveBundle:275 end "Update, then try again - nothing was changed." and `ErrorRemedy`'s default arm appends "If it keeps happening, try again after a Refresh." (the same pattern 7a filed).
- **The skipped list names ids, not games.** ProfileRestore:89 prints `elden-ring - the game is running`; the manifest has `Game.Name`. PendingRestore:71 likewise names `{gameId}`.
- **PendingRestore.Hold's refusals are never shown.** SD:529-530 swallows every failure into the count, so "Nothing could be kept from this backup." is all a person sees, and two written sentences have no reader.
- **`SaveBundle`'s "Save folder not found: ..." is never shown.** `ErrorRemedy` replaces a `DirectoryNotFoundException` with its generic missing-file sentence, which says "Hit Refresh to re-scan" for a save folder that is simply not set.
- **ToolRegistry hides the in-use case.** A sharing violation on `tools.json` is wrapped in `InvalidDataException`, so `ErrorRemedy`'s Win32 in-use arm (which reads the outer `HResult`) cannot fire, and the person sees "Couldn't read tools.json: The process cannot access ...". Shown raw at MVM:4868 anyway.
- **Three spellings of "not a 626 backup".** ProfileRestore:126 ("Nothing was changed."), PendingRestore:66 ("Nothing was held."), SD:189 (App, no second sentence).
- **The camelCase rule's list omits three persisted shapes.** `bundle.json` (`SaveBundleManifest`, round-trip asserted at SBT:170-172), the profile archive manifest (`ProfileArchiveManifest`), and `held.json` (`PendingRestore.Stamp`) all use camelCase options but are not listed in `.claude/rules/camelcase-json-on-disk.md`.
- **`BulkSnapshot`'s "bulk change" default is unreachable** from the App (every caller names its operation). Defensive, harmless.

### 5. Rulings the plan must make

1. **Two counts in one sentence.** Recommend: a plural family on the first count with the second count passed as a counted noun phrase (`ProfileReport_Head_one/_other` and `ProfileRestore_Restored_one/_other`, `{1}` = `Transport_FileCount_one/_other`), and for the here/waiting pair two clause families joined with `" "` (`ProfileReport_SomeHere` ends in ";"). Record all three as L6 carries ("counted phrase spliced", "two clause keys"). Alternative: rephrase to one count per sentence, which changes the English and needs an explicit yes.
2. **`RestoreOutcome.Skipped` fragments.** Recommend keyed lowercase fragments (`ProfileRestore_Skip*`), resolved when the outcome is built, plus `ProfileRestore_SkippedItem` "{0} - {1}". They are never stored and only tests compare them. Alternative: a kind enum on `RestoreOutcome`, outside L2 (spec: no new kind enums for text).
3. **"1 save files".** Recommend byte-identical: one Format key `ProfileReport_DetailSaves` "{0:N0} save files ({1})", the bug filed. Alternative with an explicit yes: a plural family that fixes it.
4. **PendingRestore's swallowed throws.** Recommend keying both as `CoreInvalidOperationException`: they are written for a person, `Hold` is public, and a later caller that shows them should not have to revisit L2. Alternative: markers with "never shown (SD:530 swallows)".
5. **The contrast ratio.** Recommend passing it pre-formatted with the invariant culture as `{2}`, keeping today's bytes in every culture (as 7b kept the stale-log date). Alternative under ruling C: `{2:F1}` in the key, so a German UI reads "1,0:1" while the agent stays "1.0:1".
6. **ArchiveReader's two messages.** Recommend keying them with `CoreFileNotFoundException` (pass `entryName` as `fileName`) and `CoreIOException`: they reach a person raw at MVM:4827 and Scanner:2190 when they fire. Alternative: markers, since both are near-unreachable and deliberately mirror BCL wording.
7. **Theme reasons (`not theme JSON`, `missing required colors: `).** Recommend markers, ruling D: the agent is the only reader and pins English. Keying them would also work (the agent reads the invariant table) but adds two keys nobody sees in another language.
8. **SaveBundle's `NotSupportedException` and `DirectoryNotFoundException`.** Recommend markers: one is a programming guard by its own comment, the other is never shown because `ErrorRemedy` substitutes its own sentence. Keying the DNFE would need a new `CoreDirectoryNotFoundException` stand-in for text nobody reads.
9. **`BulkSnapshot.NameFor` and the `Before ` prefix.** Recommend English, marked: the name is a profile file on disk and `IsAutomatic` matches the prefix. A localized prefix would stop recognising snapshots made under another language.
10. **App surface names inside Core sentences.** "Profiles" (`BulkSnapshot_Saved`) joins 7b's "Play" / "Stop" as an L3 coupling: keep the English word in the key and record it.
