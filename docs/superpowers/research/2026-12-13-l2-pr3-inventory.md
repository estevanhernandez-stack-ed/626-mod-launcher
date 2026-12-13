# L2 PR 3 inventory: Safe Clear and restore points

Source: scanner replica over the 10 PR 3 files (236 counted segments, matches the baseline file by file: OffBoardingHydrator 22, OffBoardingSheet 44, RestoreJournal 5, RestorePointEngine 45, RestorePointManifestStore 3, RestorePointOrchestrator 56, RestorePointOverlay 11, RestorePointRemainder 43, SafeClearSummary 6, VanillaLaunch 1). The replica is a line-for-line port of `CoreProseScanner` (raw-string collapse, comment/attribute/`Argument*Exception`/`// not-prose` skips, literal regex, hole and escape stripping, two-word rule), mapped back to original line numbers. Where one sentence holds a nested `""` inside an interpolation hole (a code-built plural), the scanner counts it as two segments; those rows are marked `a`/`b`.
Class: UI = person reads it in the App (or, for the sheet, in a file 626 writes); AGENT = MCP tool result; LOG = log only; INTERNAL = never shown; MIXED = see note (here: persisted into the restore-point manifest, printed on the sheet, and in most cases parsed back). `+A` = the agent also reads the same text.
Pin: PINNED = test asserts the text; PARTIAL = Contains/StartsWith on a fragment; TYPE-only = asserts exception type, not text; UNPINNED = nothing.

Test abbreviations (all under `tests/ModManager.Tests/RestorePoints/` unless noted): ST OffBoardingSheetTests, HT OffBoardingHydratorTests, R5..R11 SafeClearRound{n}Tests, RR SafeClearReviewRegressionTests, AL SafeClearAllowlistTests, RM SafeClearRemainderTests, HM SafeClearHoldsModsTests, SS SafeClearSummaryTests, KR RestorePointOrchestratorKindRestoreTests, CO RestorePointOrchestratorCaptureOnlyTests, PR RestorePointOrchestratorPruneTests, RJ RestoreJournalTests, RJO RestorePointOrchestratorRestoreJournalTests, MT RestorePointManifestTests, PT PluginsTxtRestorePointTests, EOD `Text/EnglishOnDiskTests`, BGF `BaseGameFilesTests`.
Display abbreviations: SCD `src/ModManager.App/SafeClearDialog.xaml.cs`, MW `src/ModManager.App/MainWindow.xaml.cs`, RPS `src/ModManager.App/Services/RestorePointService.cs`, PDD `src/ModManager.App/Services/PatchDayDetector.cs`, GSS `src/ModManager.Core/GameStateStrip.cs`. "Sheet file" = RPS:69-79 writes `<GameRoot>\626-launcher-how-to-launch.txt`. "Restore notes" = `SafeClearSummary.RestoreNotes` shown at MW:363 (reached from MW:451 and MW:1603). "Restore failed" = MW:1591 dialog (`RefusedReason`).

## RestorePoints/OffBoardingHydrator.cs (22)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 52 | managed by {owned.ManagedBy} — 626 didn't touch it | UI | no | fragment; spliced after "{line} — " at Sheet:112. Same text is also PERSISTED by Remainder:222/228 behind "left alone: " (two producers of one phrase) | PARTIAL R10:146 ("managed by Vortex") | Sheet file, StateNote |
| 74 | its loader was turned off | UI | no | fragment spliced at Sheet:112 | PINNED (fragment) R9:70 | Sheet file, StateNote |
| 75 | taken out with the game's mod files (in your restore point) | UI | no | fragment spliced at Sheet:112 | UNPINNED | Sheet file, StateNote |
| 90 | mod engine 2 | INTERNAL | no | location tag COMPARED BY VALUE (`IsConfig`); never translate, mark not-prose | n/a | none |
| 118 | Your game has been returned to vanilla — launch it the way you normally would (e.g. from Steam). | UI | no | whole sentence | PARTIAL HT:55, RM:141, AL:152 ("returned to vanilla") | Sheet file, HOW TO START |
| 122 | 626 turned off the mods it manages. Files it doesn't manage may still be in ... | UI | no | 122+123 are one message split over two literals joined by `+` | UNPINNED | Sheet file |
| 123 | so the game may not be fully vanilla. Launch it the way you normally would (e.g. from Steam). | UI | no | second half of 122 | PARTIAL HT:48 ("may not be fully vanilla") | Sheet file |
| 129 | Your mods are still active. Launch with: {def.Label} — {def.Target} | UI | no | two sentences; Label is a stored launch-target label (data) | PARTIAL ST:27, HT:71 | Sheet file |
| 131 | Your mods are still active. Launch the game the way you normally do. | UI | no | whole | UNPINNED | Sheet file |
| 133 | This game needs its mod launcher ({ga.RequiredLauncher}) while mods are installed — don't launch vanilla from Steam. | UI | no | whole | PARTIAL HT:72 ("mod launcher") | Sheet file |
| 162a | 626 didn't turn off any mods here | UI | no | `head` clause of WhatHappened; joined in code with `sweep` + `unknown` + 172 + 173 | PARTIAL R6:307 | Sheet file (via LaunchLines) |
| 162b | 626 didn't turn off any mods here: {Mods(activeMods)} {IsAre(activeMods)} still active | UI | no | code-built plural: `Mods()` ("1 mod"/"{n} mods", line 158) and `IsAre()` (159), both one-word fragments the fence can't see | PARTIAL R5:281 StartsWith | Sheet file |
| 166a | 626 turned off all {Mods(off)} it found | UI | no | `Mods()` plural in code | PARTIAL R5:298, R7:369 StartsWith | Sheet file |
| 166b | 626 turned off the 1 mod it could tell was a mod | UI | no | singular branch of a ternary pair | PARTIAL R6:328, R9:135 StartsWith | Sheet file |
| 166c | 626 turned off the {off} mods it could tell were mods | UI | no | plural branch | PARTIAL R7:362, R9:141 StartsWith | Sheet file |
| 167 | 626 turned off {off} of {off + activeMods} mods; {activeMods} {IsAre(activeMods)} still active | UI | no | two counts; the second picks is/are in code | PARTIAL R5:290 StartsWith (includes the sweep clause) | Sheet file |
| 168a | , and moved {moved} other file{(moved == 1 ? "" | UI | no | clause appended to head; leading comma; plural "s" built in code; one clause, two segments | PARTIAL R5:290 | Sheet file |
| 168b | )} from the mod folders into your restore point | UI | no | tail of 168a | PARTIAL R5:290 | Sheet file |
| 170a | . {items} item{(items == 1 ? "" | UI | no | clause starting with ". "; plural "s" in code; then `IsAre(items)` | PARTIAL R6:308/329, R7:363 | Sheet file |
| 170b | )} 626 can't tell from the game's own files {IsAre(items)} still in place | UI | no | tail of 170a | PARTIAL HM:354, R6:308 | Sheet file |
| 172 | . Some files are still in place (listed under STILL IN PLACE), so the game may not be fully vanilla. | UI | no | starts with ". ", trailing space; names the sheet heading at Sheet:88, so both must translate together | PARTIAL R5:299, HT:48 | Sheet file |
| 173 | Launch it the way you normally would (e.g. from Steam). | UI | no | joined to 172 by `+`; same text as the tail of 118 and 123 | UNPINNED | Sheet file |

## RestorePoints/OffBoardingSheet.cs (44)

Every row: class UI (a document written into the game folder, in the UI language per the spec's exception), not thrown, display path Sheet file.

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 14 | How to launch {r.GameName} after resetting 626 Mod Launcher | UI | no | title; line 16 underlines with `'='` × `title.Length` | UNPINNED | Sheet file |
| 17 | Your mods are preserved. The full setup is saved in your restore point: | UI | no | path follows on its own line | PARTIAL ST:25 | Sheet file |
| 23 | YOUR SAVES | UI | no | heading | PINNED ST:78,89 | Sheet file |
| 24 | Your game saves were not touched by this reset — they stay exactly where the game keeps them. | UI | no | two-space indent inside the literal (every body line has one) | PARTIAL ST:79,90 ("not touched") | Sheet file |
| 28a | Plus {r.SaveBackupCount} save backup{(r.SaveBackupCount == 1 ? "" | UI | no | plural "s" in code | UNPINNED (ST:81 asserts only "3") | Sheet file |
| 28b | )} the launcher made are preserved in your restore point. | UI | no | tail of 28a; "are" is fixed plural even for 1 | UNPINNED | Sheet file |
| 31 | HOW TO START THE GAME | UI | no | heading | UNPINNED | Sheet file |
| 33 | Launch the game the way you normally do. | UI | no | | UNPINNED | Sheet file |
| 43 | MODS TURNED OFF | UI | no | heading | PINNED ST:104, ST:136 (DoesNotContain) | Sheet file |
| 47 | 626 turned off {mods}. | UI | no | `mods` = "1 mod" / "{n} mods" built at line 46 (invisible to the fence): noun phrase spliced in | PARTIAL ST:105, RR:371 | Sheet file |
| 52 | {inData} held in its data folder: | UI | no | count with no plural form | PARTIAL RR:373 | Sheet file |
| 57 | A copy of it is saved in your restore point too, so restoring works ... | UI | no | singular branch of a ternary pair (55-58) | PARTIAL RM:365 | Sheet file |
| 58 | A copy of each of them is saved in your restore point too, ... | UI | no | plural branch | PARTIAL ST:126 | Sheet file |
| 60 | A copy of {copied} of them is saved in your restore point. Keep that folder ... the other {inData - copied}. | UI | no | two counts, no plural forms | PARTIAL RR:376 | Sheet file |
| 61 | Keep that folder until you restore: it is where they are. | UI | no | | PARTIAL ST:109 | Sheet file |
| 64a | {r.Proxies} loader DLL{(r.Proxies == 1 ? "" | UI | no | plural "s" in code | UNPINNED | Sheet file |
| 64b | )} stepped aside into the game's _626\\vanilla-proxy folder. | UI | no | tail of 64a; path inside prose | PARTIAL RR:374 | Sheet file |
| 66 | {r.InConfig} switched off in Mod Engine 2's config. | UI | no | count with no plural; possessive of a product name | PARTIAL RR:375 | Sheet file |
| 67 | Restoring this setup turns exactly | UI | no | HALF SENTENCE, completed by 68a or 68b | PARTIAL ST:107,127 | Sheet file |
| 68a | that 1 back on. | UI | no | half sentence, singular branch | UNPINNED | Sheet file |
| 68b | those {r.TurnedOffCount} back on. | UI | no | half sentence, plural branch | PARTIAL ST:107,127, RR:377 | Sheet file |
| 71 | {s.Name} is still active: 626 couldn't turn it off. {s.Reason} | UI | no | splices the PERSISTED English `turnOffSkipped[].reason` after a localized sentence: mixed language on a German sheet | PARTIAL ST:110-112 | Sheet file |
| 78 | ALSO MOVED TO YOUR RESTORE POINT | UI | no | heading | UNPINNED | Sheet file |
| 79a | 1 other file | UI | no | noun phrase spliced into 80 | UNPINNED | Sheet file |
| 79b | {r.RemainderMoved} other files | UI | no | noun phrase spliced into 80 | UNPINNED | Sheet file |
| 80 | {files} in the game's mod folders (loose scripts, plugins, sidecars no mod row claims) | UI | no | HALF SENTENCE: 80 + "was"/"were" (invisible) + 81 + "it"/"them" (invisible) + " back." (invisible) | UNPINNED | Sheet file |
| 81 | moved into your restore point. Restoring puts | UI | no | half sentence, see 80 | UNPINNED | Sheet file |
| 88 | STILL IN PLACE | UI | no | heading; named inside Hydrator:172 | PINNED RM:192, R5:299 | Sheet file |
| 96a | YOUR MODS | UI | no | heading (split vanilla sheet) | UNPINNED | Sheet file |
| 96b | YOUR MODS (KEPT, TURNED OFF) | UI | no | heading | UNPINNED (only DoesNotContain R8:230) | Sheet file |
| 96c | WHAT'S STILL INSTALLED | UI | no | heading | PINNED R8:247, RM:142 | Sheet file |
| 98 | Frameworks:  (none) | UI | no | the non-empty branch "  Frameworks:  " (line 99) is one word and invisible | UNPINNED | Sheet file |
| 107 | {m.Name} — source not recorded — sideloaded; you'll need to find it again | UI | no | | PARTIAL ST:31 | Sheet file |
| 109 | {m.Name} — likely source: {m.SourceUrl}{date} | UI | no | `date` = "   (installed {d})" (line 104) and sibling "— source:" (110), both invisible | PARTIAL ST:30 | Sheet file |
| 119 | Turned off by 626 (restoring turns these back on) | UI | no | group label; "({count}):" appended at 128 (invisible) | PARTIAL R9:44 (test-side Section parser), R8:231, R10:142 | Sheet file |
| 120 | Still active (626 left these on) | UI | no | group label; tests parse by it | PINNED R9:44,53, R8:232 | Sheet file |
| 121 | Left alone (626 didn't touch these) | UI | no | group label | PINNED R10:143 | Sheet file |
| 122 | Already off before the reset | UI | no | group label | PINNED R9:44, R8:233 | Sheet file |
| 132 | Other mods ({rest.Count}): | UI | no | count, no plural form | UNPINNED | Sheet file |
| 137 | Mods ({r.Mods.Count}), with where to find each again: | UI | no | | UNPINNED | Sheet file |
| 145 | Managed by {grp.Key} ({grp.Count()}): {names} — clean these up in {grp.Key}. | UI | no | list joined in code with ", " | PARTIAL ST:32,59-60 | Sheet file |
| 149 | TO RESTORE THIS SETUP | UI | no | heading | UNPINNED | Sheet file |
| 150 | Open 626 Mod Launcher and choose "Restore a previous setup", or | UI | no | HALF SENTENCE over two lines (150+151); quotes a control the App has no label for by that text (grep finds none) | UNPINNED | Sheet file |
| 151 | Settings -> Restore points. | UI | no | half sentence; names App navigation that L3/L4 will translate | UNPINNED | Sheet file |

## RestorePoints/RestoreJournal.cs (5)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 91 | 626 was closed in the middle of restoring {r.GameName}'s snapshot from {when}. | UI | no | English possessive "{GameName}'s"; 91-93 joined into one message; `when` already uses `CurrentCulture` "g" | PARTIAL RJ:95,99 | MW:387 |
| 92 | Some files may be from the snapshot and some from before. | UI | no | joined | UNPINNED | MW:387 |
| 93 | To undo it, restore "{r.UndoSnapshot}" in Settings, under Restore points. | UI | no | names App navigation | PARTIAL RJ:96-98 | MW:387 |
| 98 | Choose Got it to stop this reminder. Only the reminder goes: the snapshot stays where it is, | UI | no | `public const` (cannot read the table); names the App button "Got it" (MW:394) | UNPINNED | MW:393 |
| 99 | and nothing is restored for you. | UI | no | second literal of the same const | UNPINNED | MW:393 |

## RestorePoints/RestorePointEngine.cs (45)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 175 | mod engine 2 | INTERNAL | no | location tag compared by value | n/a | none |
| 232 | it contains the game folder itself | MIXED | no | clause returned by `SystemFolderReason`, spliced into Remainder:235/236 and PERSISTED in leftInPlace | PINNED R11:151 Equal | manifest → Sheet:89 |
| 233 | it is a whole drive | MIXED | no | same | UNPINNED | manifest → Sheet:89 |
| 240 | it is {what} | MIXED | no | splices a noun phrase from 247-257; three splices deep (what → sysWhy → reason) | UNPINNED | manifest → Sheet:89 |
| 247 | your user profile folder | MIXED | no | noun phrase spliced into 240 | UNPINNED | manifest → Sheet:89 |
| 248 | your AppData folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 249 | your AppData folder | MIXED | no | noun phrase (duplicate) | UNPINNED | manifest → Sheet:89 |
| 250 | your Documents folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 251 | your Desktop folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 252 | your Desktop folder | MIXED | no | noun phrase (duplicate) | UNPINNED | manifest → Sheet:89 |
| 253 | the Windows folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 254 | the Windows system folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 255 | the Program Files folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 256 | the Program Files folder | MIXED | no | noun phrase (duplicate) | UNPINNED | manifest → Sheet:89 |
| 257 | the ProgramData folder | MIXED | no | noun phrase | UNPINNED | manifest → Sheet:89 |
| 263 | still active: 626 kept an earlier copy of a file here; turning this off could leave the game without it | MIXED | no | `public const ReplacedGameFileNote`; PERSISTED leftInPlace reason; COMPARED BY VALUE at Hydrator:62,149 | PARTIAL R7:298; R6:134, R5:273 compare to the const | manifest → Sheet:89; hydrator state + count |
| 458 | it was still on after the turn-off | MIXED | no | PERSISTED `turnOffSkipped[].reason` (Orch:204) beside `CoreTextLog.English` reasons; also Orch:183, Sheet:71 | UNPINNED | manifest; SCD:87; Sheet:71 |
| 478 | mod engine 2 | INTERNAL | no | location tag in `HeldFoldersFor`'s switch, compared by value | n/a | none |
| 521 | "{x.Rel}" has a name Windows can only reach exactly, so it can't be copied safely | UI | IOException | lowercase fragment completing Orch:194's "({e.Message})" | UNPINNED | Orch:194 → SCD:87 |
| 539 | checksum mismatch copying "{rel}" into the restore point | UI | IOException | lowercase fragment for Orch:194 | UNPINNED | Orch:194 → SCD:87 |
| 577 | its copy in the restore point names a path outside the data folder ("{f.Rel}"); nothing was restored for it | UI | no | lowercase reason spliced after "is not back on: " (Orch:574) | UNPINNED | NotBackOn → Orch:574 → Restore notes |
| 591 | its copy in the restore point is missing "{f.Rel}"; nothing was restored for it | UI | no | same | UNPINNED | same |
| 593 | its copy in the restore point is damaged (checksum mismatch on "{f.Rel}"); nothing was restored for it | UI | no | same | PARTIAL HM:521 ("checksum") | same |
| 608 | checksum mismatch after copying "{f.Rel}" back | UI | IOException, caught at 614 | fragment inside 619's "({e.Message})" | UNPINNED | 619 → Restore notes |
| 619 | its copy couldn't be put back into the data folder ({e.Message}); nothing was restored for it | UI | no | embeds e.Message (608 or OS) | UNPINNED | Restore notes |
| 624 | already on (a different copy), so 626 left it as it is | UI | no | `public const AlreadyOnDifferentCopy`; reason fragment | PARTIAL RM:316 | Restore notes |
| 628 | the data folder holds a different copy than the restore point, so 626 left it as it is | UI | no | `public const DifferentCopy` | PINNED (whole const) RR:203 | Restore notes |
| 751 | Restore refused: "{mf.Rel}" escapes the game folder. | LOG | InvalidOperationException | escapes `RestoreAsync`; MW:1574 has no catch, so App.xaml.cs:155 logs it and nobody sees it | TYPE-only RR:249 `Throws<InvalidOperationException>` (EXACT type) | app-errors.log |
| 763 | Restore verify failed copying "{mf.Rel}". | LOG | IOException | same path | UNPINNED | app-errors.log |
| 769 | Restore checksum mismatch on "{mf.Rel}". | LOG | InvalidOperationException | same path | UNPINNED | app-errors.log |
| 787 | Restore refused: framework file "{rel}" escapes the install root. | LOG | InvalidOperationException | same path; same text as Overlay:108 | TYPE-only RR:266 `Throws<InvalidOperationException>` (EXACT type) | app-errors.log |
| 795 | Restore verify failed copying framework file "{rel}". | LOG | IOException | same path | UNPINNED | app-errors.log |
| 817 | {rem.Count} file(s) no mod claims | UI | no | a counted noun phrase stored in `ClearSkip.Name`; "(s)" plural in the literal; rendered as "\"{name}\" was not put back: {reason}" (Orch:567) | UNPINNED | Orch:567 → Restore notes |
| 854 | this game carries a ban risk, so 626 won't turn mods on without your say-so. | UI | no | `public const BanRiskLeftOff` (854+855); two sentences; spliced after "are not back on: " | PARTIAL HM:414, KR:254 ("ban risk") | Restore notes |
| 855 | Turn them on from the launcher, which asks first. | UI | no | second literal of the const | UNPINNED | Restore notes |
| 932 | some of its files didn't come back from the restore point, so 626 left it off | UI | no | reason fragment for Orch:574 | PARTIAL AL:499 | Restore notes |
| 957 | it had stopped partway through turning off; it is back on | INTERNAL | no | `Recovered` reason is never read: Orch:570 writes its own sentence from the name | UNPINNED | none |
| 959 | it didn't come back on | UI | no | fallback reason for Orch:574 | PARTIAL AL:499 | Restore notes |
| 976 | Restore verify failed copying "{f}". | LOG | IOException | `CopyTreeVerifiedOverwrite`, ReplayGame only | UNPINNED | app-errors.log |
| 998 | Restore-point archive dir already populated: "{gameArchiveDir}". Capture requires a fresh directory. | UI+A | InvalidOperationException | programmer-guard wording. Shown raw at SCD:97 ("Reset failed: {ex.Message}"); on the Patch Day path it becomes Orch:423's `{e.Message}` and is PERSISTED in games.json `patchDay.restorePointError` | UNPINNED | SCD:97; PDD:132 → GSS:374; Mcp ModTools.cs:108 |
| 1097 | Plugins.txt: the restore point's copy is missing. | UI | no (return) | every Plugins.txt reason carries its own "Plugins.txt: " prefix, then rides as a `ClearSkip` named "Plugins.txt" (840): "\"Plugins.txt\" was not put back: Plugins.txt: ..." | PINNED PT:168 Equal | Orch:567 → Restore notes; Overlay:166 → Orch:649 |
| 1101 | Plugins.txt: this game no longer looks like Skyrim Special Edition, Fallout 4 or Starfield, so 626 left Plugins.txt alone. | UI | no | same prefix | PINNED PT:155 Equal | same |
| 1107 | Plugins.txt: the restore point's copy doesn't match what was captured, so 626 left the current one. | UI | no | same prefix | PARTIAL PT:81 StartsWith | same |
| 1112 | Plugins.txt: {e.Message} | UI | no | the whole sentence is e.Message (OS or `PluginsTxtException`) | PARTIAL PT:142 StartsWith | same |
| 1126 | Plugins.txt: the captured list is back, but 626 couldn't add the plugins turned on since ({e.Message}) | UI | no | embeds e.Message; no closing period | PARTIAL PT:223 StartsWith | same |

## RestorePoints/RestorePointManifestStore.cs (3)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 34 | No manifest found — the restore point is incomplete or missing. | UI | no (`Validation.Reason`) | | PARTIAL MT:90 ("incomplete") | Orch:542/598 → Restore failed |
| 35 | Restore point is incomplete (the Safe Clear didn't finish sealing it). | UI | no | | PARTIAL MT:90 | same |
| 37 | Restore point uses a newer format (schema {m.SchemaVersion} > supported {supportedSchema}) — update the launcher. | UI | no | technical "schema N > supported M" | UNPINNED | same |

## RestorePoints/RestorePointOrchestrator.cs (56)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 61 | Couldn't verify whether {g.GameName} is running — close it and try again. | UI | no (`SafeClearResult`) | near-duplicate of 613 with different punctuation | UNPINNED | SCD:74 |
| 65 | Close {g.GameName} before resetting the launcher. | UI | no | | UNPINNED | SCD:74 |
| 72 | {g.GameName}'s drive is unavailable — reconnect it and try again. | UI | no | English possessive | UNPINNED | SCD:74 |
| 92 | Not enough free space: need ~{Gb(...)} GB, have {Gb(...)} GB on {space.VolumeRoot}. | UI | no | unit "GB"; `Gb()` formats "0.0" in CurrentCulture | UNPINNED | SCD:74 |
| 183 | {g.GameName}: "{s.Name}" is still active: {s.Reason} | UI | no | splices the PERSISTED English reason (CoreTextLog.English / Engine:458): the localized reason is gone by here | UNPINNED | Summary "Note: " → SCD:87 |
| 194 | {g.GameName}: the turned-off mods couldn't be copied into the restore point ({e.Message}). | UI | no | 194+195 two sentences joined by `+`; embeds e.Message (Engine:521/539, SafeMove, OS) | PARTIAL RR:444 | SCD:87 |
| 195 | They are still held in {ctx.DataDir}; keep that folder until you restore. | UI | no | duplicate of 221 | UNPINNED | SCD:87 |
| 220 | {g.GameName}: the restore point's record of the copied mods couldn't be saved ({e.Message}). | UI | no | embeds e.Message | PARTIAL RR:351 | SCD:87 |
| 221 | They are still held in {ctx.DataDir}; keep that folder until you restore. | UI | no | duplicate of 195 | UNPINNED | SCD:87 |
| 223 | {g.GameName}: the restore point's record couldn't be updated ({e.Message}). | UI | no | duplicate of 290 | UNPINNED | SCD:87 |
| 240 | {g.GameName}: 626 couldn't read the mod folders to clear what's left in them ({e.Message}). Nothing more was moved. | UI | no | embeds e.Message | UNPINNED | SCD:87 |
| 264 | {g.GameName}: the restore point's record of the files left in the mod folders couldn't be saved ({e.Message}), so 626 left them in place. | UI | no | embeds e.Message | UNPINNED | SCD:87 |
| 290 | {g.GameName}: the restore point's record couldn't be updated ({e.Message}). | UI | no | duplicate of 223 | UNPINNED | SCD:87 |
| 292 | {g.GameName}: {stayed.Count} file(s) in the mod folders couldn't be moved and are still in place, | UI | no | "(s)" plural in literal; HALF SENTENCE completed by "e.g. {Path} ({Reason})." (293, invisible); splices the persisted English reason | UNPINNED | SCD:87 |
| 359 | Couldn't save a restore point: the restore point's name isn't a plain name. | UI+A | no (`CaptureOnlyResult`) | PERSISTED in games.json `patchDay.restorePointError` (PDD:132); spliced into `PatchDay_RestorePointFailed` with `.TrimEnd('.')` (GSS:374) | UNPINNED | PDD:132 → GSS:374; Mcp ModTools.cs:108 |
| 361 | Couldn't find the game "{gameId}" to save a restore point. | UI+A | no | persisted, as 359; identical to 363 | UNPINNED | same |
| 363 | Couldn't find the game "{gameId}" to save a restore point. | UI+A | no | duplicate of 361 | UNPINNED | same |
| 366 | A reset didn't finish. Deal with it first, then 626 can save a restore point. | UI+A | no | persisted | UNPINNED | same |
| 370 | {game.GameName}'s drive is unavailable, so 626 couldn't save a restore point. | UI+A | no | persisted; possessive | UNPINNED | same |
| 374 | Couldn't save a restore point for {game.GameName}: its id can't be used in a name. | UI+A | no | persisted | UNPINNED | same |
| 378 | A restore point named {name} already exists, so 626 didn't save another. | UI+A | no | persisted; identical to 399 | UNPINNED | same |
| 383 | Not enough free space: need ~{Gb} GB, have {Gb} GB on {space.VolumeRoot}. | UI+A | no | persisted; duplicate of 92 | PARTIAL CO:168, KR:565 ("free space") | same; also nested at Orch:626 → Restore failed |
| 388 | Couldn't save a restore point for {game.GameName}: {e.Message} | UI+A | no | persisted; embeds e.Message (localized once PR 2 keyed SafeMove) | UNPINNED | same |
| 399 | A restore point named {name} already exists, so 626 didn't save another. | UI+A | no | duplicate of 378 | UNPINNED | same |
| 404 | Couldn't save a restore point for {game.GameName}: {e.Message} | UI+A | no | as 388 | UNPINNED | same |
| 423 | Couldn't save a restore point for {game.GameName}: {e.Message} | UI+A | no | as 388; carries Engine:998 and every CaptureGame/SafeMove throw | UNPINNED | same |
| 547 | Some games have moved since this restore point — resolve the conflicts first. | INTERNAL | no | returned only with `Conflicts.Count > 0`, and MW:1583-1587 replaces it with the App's own sentence | UNPINNED | never shown |
| 558 | {ga.GameName}: not in the restored registry — skipped. | UI | no | | UNPINNED | Restore notes |
| 566 | and {names.Count - 5} more | UI | no | list tail built in code, no plural form | UNPINNED | Restore notes |
| 567a | {ga.GameName}: {shown} {(names.Count == 1 ? " | UI | no | list joined in code; was/were in code; splices a reason fragment | UNPINNED | Restore notes |
| 567b | )} not put back: {grp.Key} | UI | no | tail of 567a | UNPINNED | Restore notes |
| 570 | {ga.GameName}: "{rec.Name}" had stopped partway through turning off; it is back on now. | UI | no | | UNPINNED | Restore notes |
| 574a | {ga.GameName}: {string.Join(" | UI | no | list join; is/are in code; grouped by reason VALUE at 571 | PARTIAL RM:316, HM:521 | Restore notes |
| 574b | , names)} {(names.Count == 1 ? " | UI | no | middle of 574 | PARTIAL (as 574a) | Restore notes |
| 574c | )} not back on: {grp.Key} | UI | no | tail; splices `EnableOutcome.Reason`, e.Message or an Engine reason | PARTIAL RR:453 (DoesNotContain), RM:316 | Restore notes |
| 596 | Couldn't restore: the restore point's name isn't a plain name. | UI | no (`RestoreResult`) | | UNPINNED | Restore failed |
| 600 | A reset didn't finish. Deal with it first, then 626 can restore this snapshot. | UI | no | | UNPINNED | Restore failed |
| 601 | This snapshot isn't of a single game, so 626 can't restore it. | UI | no | | UNPINNED | Restore failed |
| 605 | This snapshot's files are missing, so nothing was restored. | UI | no | | UNPINNED | Restore failed |
| 608 | {ga.GameName} has moved since this snapshot, so 626 didn't restore it. | INTERNAL | no | returned with conflicts, so MW:1583-1587 replaces it | UNPINNED | never shown |
| 610 | {ga.GameName} isn't in your library any more, so 626 can't restore its snapshot. | UI | no | | UNPINNED | Restore failed |
| 613 | Couldn't verify whether {game.GameName} is running. Close it and try again. | UI | no | near-duplicate of 61 | UNPINNED | Restore failed |
| 614 | Close {game.GameName} before restoring its snapshot. | UI | no | | UNPINNED | Restore failed |
| 622 | This snapshot can't be restored safely: {e.Message} Nothing was changed. | UI | no | a sentence (Overlay:108 or OS) nested mid-sentence | PARTIAL KR:468, RJO:208 | Restore failed |
| 626 | Couldn't save your current setup first, so nothing was restored. {snap.RefusedReason} | UI | no | splices a whole capture refusal (359-423) | PARTIAL KR:564-565 | Restore failed |
| 637 | Couldn't note the restore first, so nothing was restored. {e.Message} Your setup from before is saved as {undo}. | UI | no | e.Message nested between two sentences | UNPINNED | Restore failed |
| 646 | 626 couldn't finish the restore: {e.Message} Your setup from before it is saved as {undo}; restore that to go back to where you were. | UI | no | e.Message (Overlay:226 or OS) nested | PARTIAL PR:315 | Restore failed |
| 650 | Your setup from before this restore is saved as {undo}. Restore it to go back. | UI | no | | UNPINNED | Restore notes |
| 699 | Removed {removed} older undo snapshot{(removed == 1 ? " | UI | no | plural "s" in code; HALF SENTENCE with 700 | PINNED PR:141,157,194,230,245 (exact element) | Restore notes |
| 700 | (kept the newest {RestorePointRetention.KeepBeforeRestore}). | UI | no | half sentence | PINNED (as 699) | Restore notes |
| 702 | Couldn't fully remove {stuck.Count} older undo snapshot{(stuck.Count == 1 ? " | UI | no | plural in code; half sentence with 703 | PARTIAL PR:340,363,389 StartsWith | Restore notes |
| 703 | , stuck)}. 626 will try again later. | UI | no | list joined in code | PARTIAL PR:340 | Restore notes |
| 785 | A reset made by a newer version of 626 didn't finish. Its restore point is complete, but this version | UI | no | `public const InterruptedNewerMessage` (785+786) | PARTIAL RR:335 ("newer") | MW:427 |
| 786 | can't read it. Update 626 to restore it. Nothing has been discarded. | UI | no | second literal of the const | UNPINNED | MW:427 |
| 790 | Choose Got it to stop this reminder. Only the reminder goes: the restore point stays where it is, | UI | no | `public const InterruptedNewerAcknowledge`; names the App button "Got it" | PARTIAL R11:204 | MW:428 |
| 791 | and the newer version of 626 can still restore it. | UI | no | second literal of the const | UNPINNED | MW:428 |

## RestorePoints/RestorePointOverlay.cs (11)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 15 | this game carries a ban risk, so 626 left its mod loader files as they are. | UI | no | `public const FrameworksKeptForBanRisk` (15+16); spliced after "{Game}: " (Orch:649) | PARTIAL KR:254 | OverlayPlan.Notes → Orch:649 → Restore notes |
| 16 | Put them back from the launcher, which asks first. | UI | no | second literal | UNPINNED | same |
| 84 | Play vanilla is on for this game (626 stepped some mod loader files aside), so 626 left its mod loader files as they are. | UI | no | names the App feature "Play vanilla" | UNPINNED | same |
| 96 | {fw.DisplayName} isn't installed now, so 626 didn't put it back. | UI | no | | PARTIAL KR:333 | same |
| 98 | {fw.DisplayName} was installed or updated since the snapshot, so 626 left its files as they are. | UI | no | | UNPINNED | same |
| 100 | {fw.DisplayName} now lives somewhere else, so 626 left its files as they are. | UI | no | | PARTIAL KR:429 | same |
| 102 | {fw.DisplayName} is switched off, so 626 left its files as they are. | UI | no | | PARTIAL KR:374,394 | same |
| 108 | Restore refused: framework file "{rel}" escapes the install root. | UI | InvalidOperationException | caught at Orch:621 (any non-OCE) and nested into Orch:622; same text as Engine:787 | UNPINNED | Orch:622 → Restore failed |
| 148 | {rel} couldn't be merged with the snapshot's copy, so 626 replaced it whole. | UI | no | 148+149 two sentences joined by `+` | UNPINNED | ApplyOverlay notes → Orch:649 → Restore notes |
| 149 | Anything added to it since the snapshot is only in the copy saved before this restore. | UI | no | second literal | UNPINNED | same |
| 226 | Restore verify failed copying "{Path.GetFileName(src)}". | UI | IOException | rethrown out of ApplyOverlay → Orch:646 `{e.Message}`; same text as Engine:763 | UNPINNED | Orch:646 → Restore failed |

## RestorePoints/RestorePointRemainder.cs (43)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 23 | 626 can't tell the game's own files from mods in {0}; {1} files no mod claims are still in place | MIXED | no | `public const CantTellNote`, `string.Format` template; `{1}` is a count string OR the word "any" (line 251): a count hole that sometimes holds a word; "files" plural fixed | PARTIAL RM:172, AL:150,396 | manifest leftInPlace (Orch:251) → Sheet:89 |
| 27 | left alone: | MIXED | no | `public const LeftAlonePrefix`: PARSER KEY (Hydrator:55-56 StartsWith, then slices the rest onto the sheet) | PARTIAL R10:197 (via const) | manifest → hydrator → Sheet:112 |
| 30 | still active: it sits in | MIXED | no | `public const CantTellRowPrefix`: PARSER KEY (Hydrator:65,152 StartsWith); HALF SENTENCE completed at 209/250 | PARTIAL R5:223,356, AL:177 StartsWith("still active") | manifest → Sheet:89; hydrator state + count |
| 33 | still active: it looks like the base game's own pak, so 626 left it on | MIXED | no | `public const BasePakRowNote`: PARSER KEY (equality, Hydrator:62,153) | PARTIAL (as 30); R6:321 uses const | same |
| 38 | still active: it is the game's own file, so 626 left it on | MIXED | no | `public const BaseFileRowNote`: PARSER KEY (Hydrator:63,154) | PARTIAL (as 30); BGF:221-223 compare to const | same |
| 49 | from a modded copy it didn't install. Verify the game's files in Steam before playing online. | MIXED | no | `public const UnprovenGameFileSuffix`: PARSER KEY (EndsWith, Hydrator:64,155); doc at 45-48 declares it FROZEN WORDING; leading space | PINNED HM:349 (via 54) | same |
| 54 | 626 can't tell the game's {file}{UnprovenGameFileSuffix} | MIXED | no | English possessive with a spliced file name; suffix glued on | PINNED HM:349 Equal | same |
| 57 | not a mod folder: | MIXED | no | `public const SystemFolderPrefix`; marker prefix, read only by tests | PARTIAL R6:167 (via const) | manifest → Sheet:89 |
| 146 | its name can only be reached exactly, so 626 can't move it safely | MIXED | no | persisted leftInPlace reason | UNPINNED | manifest → Sheet:89 |
| 151 | couldn't be read ({CoreTextLog.English(e)}) | MIXED | no | persisted; inner already English (PR 2a guard) | UNPINNED | manifest → Sheet:89 |
| 154 | looks like the base game's own pak — 626 doesn't move it | MIXED | no | persisted | UNPINNED | manifest → Sheet:89 |
| 158 | couldn't be read ({CoreTextLog.English(e)}) | MIXED | no | persisted; duplicate of 151 | UNPINNED | manifest → Sheet:89 |
| 180 | managed by {own.Owner} — clean it up there | MIXED | no | persisted; Owner is a tool name | UNPINNED | manifest → Sheet:89 |
| 185 | it is a link to somewhere else, so 626 doesn't sweep it | MIXED | no | persisted; duplicate of 207 | UNPINNED | manifest → Sheet:89 |
| 199 | this location names a drive but no folder (it would mean whatever folder is current), so 626 ignored it | MIXED | no | persisted | PARTIAL R7:239 | manifest → Sheet:89 |
| 200 | its location names a drive but no folder, so 626 didn't touch it | MIXED | no | persisted behind "left alone: " and sliced back out by the hydrator as a StateNote | PARTIAL R7:239 | manifest → Sheet:112 |
| 207 | it is a link to somewhere else, so 626 doesn't sweep it | MIXED | no | duplicate of 185 | UNPINNED | manifest → Sheet:89 |
| 209 | {CantTellRowPrefix}{full}, a link to somewhere else | MIXED | no | completes the 30 half sentence with a path | UNPINNED | manifest → Sheet:89 |
| 221 | managed by {loc.Managed} — clean it up there | MIXED | no | persisted | UNPINNED | manifest → Sheet:89 |
| 222 | managed by {loc.Managed} — 626 didn't touch it | MIXED | no | behind "left alone: "; same text as Hydrator:52 | PARTIAL R10:146 | manifest → Sheet:112 |
| 227 | managed by {owned.Owner} — clean it up there | MIXED | no | persisted | UNPINNED | manifest → Sheet:89 |
| 228 | managed by {owned.Owner} — 626 didn't touch it | MIXED | no | behind "left alone: " | PARTIAL R10:146 | manifest → Sheet:112 |
| 235 | {SystemFolderPrefix}{sysWhy}, so 626 left it alone | MIXED | no | prefix + spliced clause from Engine:232-257 | PARTIAL R6:167 | manifest → Sheet:89 |
| 236 | it sits in {full}, which is not a mod folder ({sysWhy}), so 626 didn't touch it | MIXED | no | behind "left alone: "; splices Engine:232-257 | UNPINNED | manifest → Sheet:112 |
| 241 | the game folder itself | MIXED | no | noun phrase stored in `InPlaceNote.PATH` (a path field holding prose), compared by value at 267, spliced into `CantTellNote {0}` and into 250 | PARTIAL AL:351 | manifest → Sheet:89 |
| 250 | {CantTellRowPrefix}{where}, where 626 can't tell the game's own files from mods | MIXED | no | completes 30; `where` is 241's phrase or a path | PARTIAL RM:172, AL:150 | manifest → Sheet:89 |
| 266 | the game folder itself | MIXED | no | as 241 (compared at 267) | PARTIAL AL:351 | manifest → Sheet:89 |
| 268 | 626 moved the mods it recognises there; it can't tell any other file there from the game's own, so it left them | MIXED | no | persisted | UNPINNED | manifest → Sheet:89 |
| 309 | couldn't be read ({CoreTextLog.English(e)}) | MIXED | no | persisted; duplicate of 151 | UNPINNED | manifest → Sheet:89 |
| 316 | it is a link to somewhere else, so 626 doesn't follow or move it | MIXED | no | persisted | UNPINNED | manifest → Sheet:89 |
| 336 | mod engine 2 | INTERNAL | no | location tag compared by value | n/a | none |
| 399 | it was gone before 626 could move it | MIXED | no | `SweepRemainder` stayed → persisted (Orch:282); also Orch:293 warning | UNPINNED | manifest; SCD:87 |
| 406 | it changed while 626 was moving it, so it was left in place | MIXED | no | as 399 | UNPINNED | manifest; SCD:87 |
| 414 | couldn't be moved ({CoreTextLog.English(e)}) | MIXED | no | as 399; already guarded | PINNED EOD:77 Equal | manifest; SCD:87 |
| 422 | kept in your restore point because of ban risk; restore it after turning mods on with the acknowledgment | UI | no | `public const RemainderKeptForBanRisk`; reason for Engine:817's ClearSkip | PARTIAL HM:414 | Orch:567 → Restore notes |
| 439 | its path is outside the game folder, so it was refused | UI | no | display-only `ClearSkip` (RemainderIssues) | UNPINNED | Orch:567 → Restore notes |
| 446 | it isn't in a folder 626 knows holds only mods now, so it was left in your restore point at | UI | no | HALF SENTENCE + a path concatenated (447) | PARTIAL AL:524 | same |
| 454 | "{Rel(gameRootNorm, link)}" is now a link to somewhere else, so 626 won't write through it | UI | no | | UNPINNED | same |
| 463 | a different file is in its place now, so 626 left that file as it is | UI | no | | PARTIAL RM:248 | same |
| 466 | it is missing from the restore point | UI | no | | UNPINNED | same |
| 469 | its copy in the restore point is damaged (checksum mismatch) | UI | no | | UNPINNED | same |
| 479 | checksum mismatch after the copy | UI | IOException, caught at 485 | fragment inside 485's "({e.Message})" | UNPINNED | 485 → Restore notes |
| 485 | couldn't be put back ({e.Message}) | UI | no | embeds e.Message (479 or OS) | UNPINNED | Orch:567 → Restore notes |

## RestorePoints/SafeClearSummary.cs (6)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 21 | Reset complete. | UI | no | joined with " " to 39/42/43 and "Note: " (49, one word, invisible) + warnings | PARTIAL SS:32 | SCD:87 |
| 33 | Your setup is restored. A few things need a look:\n\n | UI | no | newlines in the value; bullets "- " (invisible) joined in code | PARTIAL SS:73 | MW:363 |
| 39 | No restore point was created. | UI | no | | PARTIAL SS:33 | SCD:87 |
| 42a | Saved a restore point from {dt.ToString(" | UI | no | date format fixed "yyyy-MM-dd HH:mm", InvariantCulture (ruling C wants the UI culture: a visible change, so later) | PARTIAL SS:21,53 | SCD:87 |
| 42b | ", CultureInfo.InvariantCulture)}. Find it in Settings → Restore points. | UI | no | names App navigation | PARTIAL SS:23-24,54 | SCD:87 |
| 43 | Saved a restore point. Find it in Settings → Restore points. | UI | no | | PARTIAL SS:53-54 | SCD:87 |

## VanillaLaunch.cs (1)

| line | literal excerpt | class | throw | shape issues | pin | display path |
|---|---|---|---|---|---|---|
| 126 | {ex.Message} These didn't go back and are still set aside: {string.Join(", ", stuck)}. | UI | no (`VanillaLaunchResult.Error`) | leads with e.Message; list joined in code; then spliced after "Couldn't switch to vanilla: " | UNPINNED | MainViewModel.cs:2818 |

## Strings the fence cannot see (convert by hand)

One-word or punctuation-only literals that a person reads, all on this surface:

- OffBoardingSheet: "  Location:  " (26), "  Frameworks:  " (99), "1 mod" / "{n} mods" (46), "was"/"were" (81), "it"/"them" (82), " back." (82), "   (installed {d})" (104), "    {m.Name} — source: {url}{date}" (110), "{line} — {m.StateNote}" (112), "  {label} ({these.Count}):" (128), "  {n.Path} — {n.Reason}" (89), the `'='` underline sized by the English title (16).
- OffBoardingHydrator: "{f.DisplayName} (by {f.Author})" (13, the frameworks line), `Mods()` "1 mod" / "{n} mods" (158), `IsAre()` "is"/"are" (159).
- RestorePointOrchestrator: "was"/"were" (567), "is"/"are" (574), `"" : "s"` (699, 702), "\"{n.Name}\"" quoting (565, 573), "{ga.GameName}: {n}" prefix (649), "e.g. {Path} ({Reason})." (293).
- SafeClearSummary: "Note: " (49), "- " bullet (33).
- No multi-line verbatim or raw strings on this surface.

## Answers

### 1. The off-boarding sheet: is its text read back?

No production code reads the sheet file. It is rendered from the manifest (`OffBoardingHydrator.Hydrate` → `OffBoardingSheet.Render`, RPS:68-69) and written to `<GameRoot>\626-launcher-how-to-launch.txt` (RPS:79). The only other touches are by path, never by content: an existing file is backed up byte-for-byte through `ReplacedStore` before the write (RPS:71-77), and Restore deletes it (Engine:844-847) without reading it. The sheet is not copied into the restore point and is compared with nothing; the manifest is the authoritative copy (comment at RPS:80). The only parser of sheet text is in tests: R9:38-50 (`Section` splits the sheet on "  Turned off by 626", "  Still active (626 left these on)", "  Already off before the reset" and "\n\n"), and IndexOf on the same headings plus "Left alone (626 didn't touch these)" at R8:231-233 and R10:142-143. Those run invariant, so they keep passing as long as the English stays byte-identical.

The parser that matters reads the MANIFEST. `OffBoardingHydrator` parses persisted `leftInPlace[].reason` prose to decide each mod's state and the counts in the launch line:

- `LeftAlonePrefix` "left alone: " (Remainder:27): StartsWith, then the remainder is sliced off and printed as the mod's state note (Hydrator:55-56).
- `ReplacedGameFileNote` (Engine:262-263), `BasePakRowNote` (Remainder:33), `BaseFileRowNote` (Remainder:38): equality (Hydrator:62-63, 149, 153-154).
- `UnprovenGameFileSuffix` (Remainder:49): EndsWith (Hydrator:64, 155). Documented as frozen wording (Remainder:45-48).
- `CantTellRowPrefix` "still active: it sits in " (Remainder:30): StartsWith (Hydrator:65, 152).
- Also by value: `EndState` "vanilla" (Hydrator:78), location "mod engine 2" (Hydrator:90), `SourceConfidence` "nameSearch" (Sheet:108), launch-target kind "exe" (Hydrator:128).

These strings are sealed into every restore-point manifest on disk today. They must stay fixed English, or move to kind and data with the English matchers kept for old manifests. The sheet also prints persisted English verbatim: turn-off skip reasons (Sheet:71), STILL IN PLACE reasons (Sheet:89) and the sliced left-alone notes (Sheet:112). A sheet rendered in German would therefore carry English fragments until those records store kinds.

### 2. Persisted composed sentences

| record (writer) | what it stores | guard today | kind-and-data replacement |
|---|---|---|---|
| manifest `games[].turnOffSkipped[].reason` (Engine:433 `TurnOffSkip`, Engine:458; sealed at Orch:204) | A composed sentence: the toggle's refusal (`CoreTextLog.English(e)`), or the literal "it was still on after the turn-off" (Engine:458) | `CoreTextLog.English` on the exception (PR 2a, the TODO comment is at Engine:431-432); Engine:458 is a plain literal, so it would localize if converted naively | `ClearSkip { name, kind, args }` where kind ∈ {`refused` + the exception's `TextKey`/`TextArgs` (or English for a non-keyed one), `stillOn`}; keep `reason` (English) for older builds |
| manifest `games[].leftInPlace[].reason` (Remainder:113-114, 146-158, 180-268, 309, 316; SweepRemainder 399-414; Engine:263; sealed at Orch:251, 282) | Composed sentences with spliced paths, tool names and the system-folder clause (Engine:232-257); several are parser keys (Answer 1) | Only the embedded exception text: `CoreTextLog.English` (Remainder:151, 158, 309, 414). Everything else is English because it is still a literal | `InPlaceNote { path, kind, args }`. Kinds: `replacedGameFile`, `basePak`, `baseFile`, `unprovenGameFile{file}`, `cantTellRow{where}`, `cantTellFolder{where,count}`, `leftAlone{why-kind,args}`, `systemFolder{which}`, `managedBy{tool}`, `link`, `driveRelative`, `exactNameOnly`, `unreadable{english}`, `gone`, `changed`, `notMoved{english}`, `playFolderLeft`. The hydrator matches on kind, falling back to today's English matchers for manifests without one |
| manifest `leftInPlace[].path` = "the game folder itself" (Remainder:241, 266) | A noun phrase in a path field, compared by value at Remainder:267 | none | Store the real path (or an empty-path marker) and let the renderer say "the game folder itself" |
| games.json `patchDay.restorePointError` (PDD:132 ← `CaptureOnlyResult.RefusedReason`, Orch:359-423; or `ErrorRemedy.Describe(e)` at PDD:123; or the App literal "the snapshot could not be written" at PDD:132) | A composed sentence. 388/404/423 embed `e.Message`, which is localized now that PR 2 keyed SafeMove. Read back at GSS:374 (spliced into `PatchDay_RestorePointFailed` after `.TrimEnd('.')`) and served to the agent at Mcp ModTools.cs:108 | **NONE**: the only unguarded persisted prose on this surface | `CaptureOnlyResult { refusal kind, args }` → `PatchDayRecord.restorePointErrorKind` + args (camelCase, omitted when null), composed at GSS:374; the agent gets the invariant English from the same key. Minimum fix: persist `CoreTextLog.English` |
| `pending-restore.json` (RestoreJournal) | Data only: restorePoint, undoSnapshot, gameId, gameName, startedUtc | n/a | none needed; `Message()` composes at show time already |
| manifest `frameworks[].displayName/author`, `ownedMods[].managedBy` (`owner.ToString()`, Engine:1044), `mods[]`, `vanillaRemainder` | Data | n/a | none |
| `ReplayResult` / `ClearSkip` from Engine:950-952 (`reasons[cm.Name] = o.Reason` and `= e.Message`) | `EnableOutcome.Reason` and the exception message, localized | Not persisted: NotBackOn → Orch:574 → `RestoreResult.Warnings` → MW:363 | Display only, so no fix is needed for persistence. Orch:571 groups by Reason VALUE; within one process this is safe. Two keyed reasons that differ only in their args group apart, as today |
| `RestoreRemainder` issues (Remainder:439-485), Overlay notes, prune notes, Safe Clear warnings | Composed sentences | Display only (SCD:87, MW:363, MW:1591) | none for persistence |
| library-check log, games.json other fields | Not written by this surface | n/a | n/a |
| Agent audit (carried items): GameWriteTools.cs:134-135 and 235-236 (`ErrorRemedy.Describe(e)`), SaveModTools.cs:173, 215, 273 (`ErrorRemedy.Describe(e)` via `Error`/`Refuse`), ProfileTools.cs:63 ("Couldn't read the loadout '{name}': {e.Message}") | `AgentAuditEntry.Detail`, a composed sentence (Core `Agent/AgentAudit.cs:14-20`) | Only the agent process writes it (no App or Core caller of `AgentAudit.Append`), and that process pins the invariant UI culture first (`McpCulture.Pin`, Mcp Program.cs:6). Keyed Core text and `ErrorRemedy` therefore come back English. Residual risk: OS-sourced `e.Message` (the IOException text inside Describe, and ProfileTools:63's JSON/IO message) follows the Windows display language, not the UI culture, as already noted in PR 2. GameWriteTools.cs:225 and WriteTools.cs:90 already use `CoreTextLog.English` | No kind needed: ruling D keeps the audit English. Optional: route these six through `CoreTextLog.English` (a no-op under the pin, but it survives a future unpinned caller). None of them is on the restore-point surface |
| ProfileTools.cs:63 | as above | as above | as above |

### 3. Exception types caught by type, and strings compared by value

Caught by type on these throw paths:

- `IOException` / `UnauthorizedAccessException`: `SweepRemainder` (Remainder:409) catches what `SafeMove.Move` throws by these types. Any SafeMove or `FileTally` throw converted in Core must stay an `IOException` (`CoreIOException` is). Engine:1066 and 1110 catch the same pair around Plugins.txt reads and writes. `PluginsTxtException : InvalidOperationException` (Plugins/PluginsTxtFile.cs:3) is not caught there; it escapes `RestorePluginsTxt` to Overlay:166 or Engine:839, and from there to Orch:646 or the global handler.
- `catch (IOException) when (File.Exists(claim))` (Orch:396): the OS's own FileStream exception, not ours.
- `catch (JsonException)` (Overlay:179): not ours.
- `when (e is not OperationCanceledException)` (Orch:387, 401, 418, 621, 635, 643): a type filter that excludes only OCE. The Overlay:108 and 226 throws land here and are nested into 622 and 646.
- Exact-type test pins: RR:249 and RR:266 `Assert.Throws<InvalidOperationException>` on ReplayGame (Engine:751 and 787). `CoreInvalidOperationException` is a subclass, so those two must move to `Assert.ThrowsAny<InvalidOperationException>` if the throws are keyed (rule: never to a different base). RestorePointEngineReplayTests.cs:61 and KR:638 already use `ThrowsAny<Exception>`.
- No App catch-by-type on this surface: SCD:95 is `catch (Exception)`, PDD:121 is `catch (Exception)` (it then persists `ErrorRemedy.Describe(e)`), and MW:1574 has no catch (the global `UnhandledException` at App.xaml.cs:155 logs it).

Compared by value or substring:

- The hydrator's manifest-reason matchers (Answer 1).
- "mod engine 2" location tag (Hydrator:90, Engine:175, 478, Remainder:336): an identity, never translate.
- "the game folder itself" compared as a path (Remainder:267).
- `EndState` "vanilla"/"modsActive" (Engine:50, 52, 741, 868; Hydrator:78; Orch:83, 129).
- Orch:563 and 571 `GroupBy(Reason)`.
- GSS:374 `.TrimEnd('.')` on the persisted capture refusal: a shape dependency on a final ASCII period that a translation may not keep.

### 4. What the App and tests compare against this surface's text

- **App:** no value comparisons. MW:1583-1587 ignores `RefusedReason` whenever `Conflicts.Count > 0`, so Orch:547 and 608 are never shown (dead text: drop or not-prose). MW:451 → `RestoreNotes` returns null on `!Ok`, so a refusal of an interrupted-clear restore is shown nowhere (behavior, not text). App-side literals wrapping this surface: SCD:74 "Couldn't reset.", SCD:97 "Reset failed: {ex.Message}", MW:1586-1587, MW:1591 "Restore failed.", MW:365 "Restored, with notes", MW:394 "Got it", PDD:132 "the snapshot could not be written", MainViewModel.cs:2818 "Couldn't switch to vanilla: {r.Error}". These are L3, but PDD:132's literal is PERSISTED.
- **Exact pins (Equal, or Contains of a whole element):** R11:151, HM:349, PT:155, PT:168, EOD:77, EOD:87/94/301-315 (turn-off skip English), PR:141/157/194/230/245 (whole warning string), RR:203 (whole `DifferentCopy` const).
- **Test-side sheet parsing:** R9:38-53, R8:231-237, R10:142-145.
- **Persisted-reason assertions that break if a writer localizes:** R5:223, R5:356, AL:177 `Reason.StartsWith("still active")`; RM:172, AL:150, AL:396 Contains "can't tell the game's own files from mods"; R7:239 Contains "names a drive but no folder".
- **Const-identity tests:** R6:134, R6:167, R6:321-322, R7:298-299, R7:355, R8:226, R9:79, R9:127, R5:273, R10:197, BGF:221-223. These keep passing even if the consts became table reads under the invariant test culture. That is exactly why they would not catch a German manifest breaking the hydrator: a new test must run the writer under `PseudoTable` and assert the manifest stays English.
- **Goldens:** none. No golden file exists for the sheet, the summary or the journal message.
- **Not pinned at all:** `InterruptedNewerAcknowledge` second half, `RestoreJournal.AcknowledgeNote`, all 12 capture refusals except "free space", most restore refusals, the whole sheet tail (149-151) and VanillaLaunch:126.

### 5. AggregateException, Task.WhenAll, Parallel

None. No `Task.WhenAll`, `Parallel` or `AggregateException` in the 10 files or their App callers (RPS, SCD, PDD, MW restore paths). The async-over-sync calls use `.GetAwaiter().GetResult()` (Engine:452, 637, 696, 949, 1019), which rethrows the original exception, not an AggregateException. PDD:119 `await Task.Run(...)` also unwraps. `CoreTextLog` following only `InnerException` is safe here.

### 6. Task groupings (about 10 tasks)

| # | task | files and segments | hardest shape problem |
|---|---|---|---|
| 1 | Pin first, move nothing | Full-sheet goldens for five archives (modsActive; fully vanilla; vanilla with skips + remainder + items + held copies; older archive with no turn-off record; owned mods), the `WhatHappened` branch matrix, `RestoreJournal.Message` + `AcknowledgeNote`, `InterruptedNewer*`, every capture and restore refusal as Equal | A byte-exact golden with paths and dates in it; the `'='` underline keyed to the title length |
| 2 | Manifest reasons: record shape + legacy reader (decision task) | `InPlaceNote` / `ClearSkip` gain optional `kind` + `args` (camelCase, omitted when null, round-trip test, rule list updated); hydrator matches on kind with today's English matchers as fallback. Moves no segments by itself | Frozen wording already sealed in manifests on disk (Remainder:45-48); a phrase stored in a PATH field (Remainder:241/266) |
| 3 | Manifest reasons: writers | Remainder MIXED 33, Engine:263 + 458 + system-folder 232-257 (14) = **49 MIXED** | Three-deep noun-phrase splice (Engine:247-257 → 240 → Remainder:235/236 → "left alone: " prefix sliced by the hydrator); `CantTellNote`'s count hole that sometimes holds the word "any" |
| 4 | Hydrator | OffBoardingHydrator **21 UI** (+ "mod engine 2" marker) | `WhatHappened`: head × sweep × unknown clauses with `Mods()`, `IsAre()` and two "s" plurals built in code, joined to 172/173. It needs whole-sentence keys per branch, or a split into separate sentences, which is not byte-identical |
| 5 | Sheet | OffBoardingSheet **44 UI** + the one-word labels | 80-82: one sentence in five pieces, was/were and it/them in code; 67-68 half sentences; 71 splices a persisted English reason |
| 6 | Safe Clear: pre-flight, warnings, summary | Orch:61-292 (**14 UI**) + SafeClearSummary (**6 UI**) = 20 | Orch:183 and 292 splice persisted English reasons (fixed only after task 3); the "Note: " join; the invariant date at Summary:42 (ruling C says the UI culture, a visible change, so defer) |
| 7 | Capture-only refusals + Patch Day persistence | Orch:359-423 (**12 UI+A**) + Engine:998 (**1 UI+A**) = 13, plus `PatchDayRecord` kind/args, PDD:123/132, GSS:374 | Persisted in games.json and read by the agent; spliced into `PatchDay_RestorePointFailed` after `TrimEnd('.')`; `{e.Message}` holes |
| 8 | Restore, kind restore, prune, manifest validation | Orch:558-703 minus 608 (**24 UI**) + Orch:785-791 consts (**4 UI**) + ManifestStore (**3 UI**) = 31 | Grouped list lines with is/are, was/were and "and N more" built in code; e.Message or a whole refusal nested mid-sentence (622, 626, 637, 646); public consts become properties |
| 9 | Replay and overlay reasons | Engine UI **19** (521-628, 817, 854-855, 932, 959, 1097-1126) + Overlay **11** + Remainder restore issues **9** = 39 | Lowercase reason fragments that only read as sentences after "is not back on: "; the "Plugins.txt: " prefix doubled by the ClearSkip name; consts that can't read the table |
| 10 | Leftovers and decisions | LOG throws Engine:751-976 (**6**): keep English with `// not-prose` (a person never sees them) or key them and move RR:249/266 to `ThrowsAny`. INTERNAL (**7**): four "mod engine 2" markers, Engine:957, Orch:547 and 608 (drop the dead text or mark it). RestoreJournal (**5**), VanillaLaunch (**1**). Then baseline to zero for these 10 files, the ledger and `PseudoTable` proofs = 19 | Deciding not-prose versus key for text no one sees today, without hiding a future display path |

Segment check: 49 + 21 + 44 + 20 + 13 + 31 + 39 + 19 = 236.

## Summary

Total 236. By class: AGENT 0, INTERNAL 7, LOG 6, MIXED 49, UI 161, UI+A 13. UI and UI+A segments not PINNED (UNPINNED + PARTIAL + TYPE-only): 161 of 174.

| file | AGENT | INTERNAL | LOG | MIXED | UI | UI+A | total |
|---|---|---|---|---|---|---|---|
| RestorePoints/OffBoardingHydrator.cs | 0 | 1 | 0 | 0 | 21 | 0 | 22 |
| RestorePoints/OffBoardingSheet.cs | 0 | 0 | 0 | 0 | 44 | 0 | 44 |
| RestorePoints/RestoreJournal.cs | 0 | 0 | 0 | 0 | 5 | 0 | 5 |
| RestorePoints/RestorePointEngine.cs | 0 | 3 | 6 | 16 | 19 | 1 | 45 |
| RestorePoints/RestorePointManifestStore.cs | 0 | 0 | 0 | 0 | 3 | 0 | 3 |
| RestorePoints/RestorePointOrchestrator.cs | 0 | 2 | 0 | 0 | 42 | 12 | 56 |
| RestorePoints/RestorePointOverlay.cs | 0 | 0 | 0 | 0 | 11 | 0 | 11 |
| RestorePoints/RestorePointRemainder.cs | 0 | 1 | 0 | 33 | 9 | 0 | 43 |
| RestorePoints/SafeClearSummary.cs | 0 | 0 | 0 | 0 | 6 | 0 | 6 |
| VanillaLaunch.cs | 0 | 0 | 0 | 0 | 1 | 0 | 1 |
