# de-DE review log

## Glossary

Address form: `du`, per `voice.md`. Each term below is used the same way in every German sentence.

| Term | German | Reason |
|---|---|---|
| Safe Clear | Sicheres Leeren | Says what it does: every mod leaves the game, safely. Avoids "sicher entfernen", which Windows uses for ejecting hardware. |
| Patch Day | Patch-Tag | "Patch" is the normal German gaming word for an update; the hyphen compound reads as a feature name. |
| restore point | Sicherungspunkt | Not "Wiederherstellungspunkt": in German Windows that names System Restore, and reusing it would suggest 626 makes a Windows restore point. That overpromises what 626 touches. "Sicherungspunkt" still reads as "a point you can go back to". |
| load order | Ladereihenfolge | The established term on German Nexus pages and in German Skyrim and Fallout modding communities. |
| library check | Bibliotheksprüfung | "Bibliothek" is the word German Steam and Xbox use for a game library; "Prüfung" is the plain word for a check. |
| loadout | Mod-Set | A loadout is a saved set of mods (single-player, multiplayer). "Ausrüstung" would mean gear in a game. "Mod-Set" is short and clear without the English. |
| mod | Mod | Masculine: "der Mod", plural "Mods". Duden allows both genders; the glossary first said "die Mod", and the translators settled on "der Mod" from chunk 07 on. The controller ruled for "der Mod" because the whole catalog already used it (0 feminine uses at the end). |
| loader | Loader | German modding communities say "Loader" or "Mod-Loader"; a German word ("Lader") would read as a calque. |
| plugin | Plugin | "das Plugin" is standard German (Duden) and what German Bethesda modders say for .esp/.esm files. |
| framework | Framework | "das Framework" is the term German modders use for UE4SS, BepInEx and the like; no native word is in use. |
| game folder | Spielordner | Plain German for the game's install folder; matches the Windows Explorer word "Ordner". |
| holding folder | Ablageordner | Where 626 keeps turned-off mods. "Ablage" means a place things are set aside, and it does not suggest deletion. Avoid "Zwischenablage" (the clipboard). |
| ban risk | Bannrisiko | German gamers say "Bann" and "gebannt" for an account ban. The compound is short enough for the chip. |
| vanilla | Vanilla | German modding communities use "Vanilla" for the unmodded game. Where the English adds "(no mods)", keep "(ohne Mods)". |
| modded | gemoddet | The established German gamer participle ("gemoddet spielen"). |

## Surfaces

Route: opus for every chunk (the verifier probe ruled the Translation Verification tool out). Each chunk had a translator, an Opus fix pass (pass 1), then an independent Opus verdict review applied with `apply --write` (round 2). A final round 3 reviewed the 17 fields a cross-chunk term sweep and one hand fix changed.

| Chunk | Catalog | Translator | Pass 1 changes | Blockers fixed | Round 2 fixes |
|---|---|---|---|---|---|
| 01 | app | Sonnet | 11 | 1 (Adopt term, 7 keys) | 17 |
| 02 | app | Sonnet | 12 | 0 | 3 |
| 03 | app | Sonnet | 21 | 2 (ban-risk meaning; weakened "to fix") | 2 |
| 04 | app | Sonnet | 19 | 0 | 3 |
| 05 | app | Sonnet | 31 | 1 (dropped "the game's") | 5 |
| 06 | app | Sonnet | 17 | 0 | 2 |
| 07 | app | Sonnet | 13 | 0 | 0 |
| 08 | app | Sonnet | 17 | 0 | 0 |
| 09 | app | Sonnet | 9 | 0 | 0 |
| 10 | app | Sonnet | 12 | 1 (overstated duplicate warning) | 2 |
| 11 | app | Sonnet | 1 | 0 | 0 |
| 12 | app | Sonnet | 12 | 0 | 0 |
| 13 | app | Sonnet | 6 | 0 | 1 |
| 14 | core | Sonnet | 16 | 0 | 5 |
| 15 | core | Sonnet | 16 | 0 | 3 |
| 16 | core | Sonnet | 24 | 3 (meaning reversed or narrowed) | 2 |
| 17 | core | Sonnet | 22 | 1 (hedged a plain fact) | 1 |
| 18 | core | Sonnet | 13 | 2 (scope of "didn't touch"; put-back subject) | 1 |
| 19 | core | Sonnet | 8 | 2 (quoted a control that does not exist; subset vs all) | 2 |
| 20 | core | Opus | 5 | 1 in round 2 (Registry read as the Windows registry) | 2 |

Cross-chunk rulings: Adopt = aufnehmen, Apply = übernehmen, Take over = die Verwaltung übernehmen, theme = Design, icon = Symbol, game list = Spieleliste (never Registry), disk = Datenträger, Mod is masculine, Deploy stays a loanword.

### Chunk 01 (AddGame, AgentTool, Archive, Auto*, Backdrop, CharacterEdit, DiscoveryReview, Framework*)
Pass 1 (Opus fix): 11 items changed.
- AddGame_BatchSummary: "zum Übernehmen oder brich ab, um zu verwerfen" clumsy; rephrased with objects (rule 5)
- AgentTool_LauncherUnwritable: "one" means a launcher, not a path; meaning wrong (rule 4)
- AutoBackupCheck tooltip: Play button is "Spielen" (chunk 03 LibraryPlay), not "Play" (rule 3)
- BackdropBox tooltip: dropped "tint"; now "Desktopfarbe" (rule 1/4)
- CharacterEdit_Intro: "Bearbeite" read as imperative; now "Du bearbeitest" (rule 5)
- CharacterEdit_IntroWithClass: same; kept the dash for the class (rule 5)
- DiscoveryReview_ApproveName: "genehmigen" vs chunk 02 "bestätigen" for approve; aligned (rule 6)
- DiscoveryReview_LoadersBlurb: "das Stück" calque; now "der Baustein" (rule 5)
- FindModsButton tooltip: "gesucht für dieses Spiel" calque; now "mit einer Suche nach diesem Spiel" (rule 5)
- FrameworkInstall_OverwriteWarning_one/_other: verb order ("gesichert in <path>"); path moved before "gesichert" (rule 5)

### Chunk 02 (GameDef, GameName, GameOptions, GamePicker, GameSetup, GameStateStrip, GroupMode, HintBar, Home, IdentifyReview, IniEditor, InstallTool, IntBox, KeepCount, KeepNexus, LaunchSplit, LaunchVerify, Leftovers)
Pass 1 (Opus fix): 12 items changed.
- GameSetup_LocationCorrected: "korrigiert von {1} durch" read as "corrected by {1}"; now "von der Spieldefinition korrigiert, vorher {1}", decided term Spieldefinition (rule 4, 6)
- GameSetup_LocationCorrectedMissing: same fix (rule 4, 6)
- KeepCountBox ToolTip: "Backups" replaced with decided term "Sicherungen" (rule 6)
- GameSetup_LockIn, _LockInEngine, _LockInFileExtensions, _LockInGameFolder, _LockInGameName, _LockInGroupingRule, _LockInModFolder, _LockInRequiredLauncher, _LockInSteamAppId: "Definitions-Updates" changed to "Updates der Spieldefinition" (rule 6)

### Chunk 03 (Library, LibraryCheck, Loadout, Main626)
Pass 1 (Opus fix): 21 items changed.
- LibraryBanRisk.AutomationProperties.HelpText, LibraryModdingThisGame.ToolTip: the act of modding for online play is the risk, not "mods in the game"; now "Wenn du dieses Spiel für das Online-Spiel moddest, kann dein Konto gebannt werden" (rule 1)
- LibraryCheckApply.Content, LibraryCheckApplyAll.Content, LibraryCheckApplyAll.Name, LibraryCheck_ApplyName, LibraryCheck_ApplyFailed: Apply = übernehmen per ruling, was "anwenden" (rule 6)
- LibraryCheckRun.ToolTip, LibraryCheckYourModFiles.Text, LibraryCheck_RemoveConfirm, Library_CheckMatches: disk "Festplatte" aligned to "Datenträger", as chunks 02/06/20 and the same sentence in Main_RemoveGameBody (rule 6)
- LibraryCheck_GameRunning: "Schließe es" assumed the gender of {0}; now "Schließe das Spiel" (rule 5)
- LibraryNoInstalledGames.Text: "auf eines verweisen" calque; quoted the label „+ Spiel“, "um 626 selbst zu zeigen, wo eines liegt" (rules 3, 5)
- LibraryStartManaging.Content: "Verwalten starten" awkward, aligned to Library_StartManagingName "Verwaltung starten" (rules 5, 6)
- Library_CheckNotice_one/_other: "der behoben werden sollte" softened "to fix" and drifted from the Korrektur term; now "{0} Punkt(e) zum Korrigieren" (rules 1, 6)
- Library_ModState_one/_other: "{1} on" was "aktiv"; turn on = einschalten, now "eingeschaltet" (rule 6)
- Library_QuietManifestRelink: "seiner" assumed the gender of {0}; now "mit der aktuellen Spieldefinition" (rule 5)
- Library_UpdateBadgeTip_one/_other: "um es/sie anzusehen" was ambiguous (game or update); now names "das Update / die Updates" (rule 4)

### Chunk 04 (MainWindow, MainVm_A..MainVm_N)

Pass 1 (Opus fix): 19 items changed.

- MainVm_Adopted_one / _other: Adopt was "übernommen"; ruling says aufnehmen (rule 6)
- MainVm_ApplyFailed_one / _other: "angewendet" -> "übernommen", Apply = übernehmen (rule 6)
- MainVm_LoadOrderApplied: "angewendet" -> "übernommen" (rule 6)
- MainVm_BanRiskWarning: "Online-Modus" read as 626's ONLINE anti-cheat mode; now "Online-Spiel", claim unchanged (rule 1/5)
- MainVm_BulkRefusedOff / On: "{0} konnten" breaks at count 1; rephrased number-neutral (rule 5)
- MainVm_DepHint: "hol es dir" assumed neuter gender for {0}; phrased around it (rule 5)
- MainVm_LooseModCount_one / _other: used only after "von" in IdentifiedLoose; dative "losem Mod" / "losen Mods" (rule 5)
- MainVm_NexusArchiveCount_other: used after "aus" in Backfilled; dative "Nexus-Archiven" (rule 5)
- MainVm_BackToSetup: {0} is a date ("MMM d"); "Setup von" -> "Setup vom" (rule 5)
- MainVm_MissingList: "Fehlt" is singular, list can be many; "Fehlend" (rule 5)
- MainOneOfSeveral tooltip / MainVariantChip HelpText: "toggle" was "einschalten"; now "umschalten" (rule 4)
- MainLoaderChip HelpText / MainTheModLoader tooltip: "Umschalten schaltet" calque; rephrased with du (rule 5)
- MainMarkSPOnly.Text: "Als nur für SP markieren" awkward; "Als Nur-SP markieren" (rule 5)

### Chunk 05 (MainVm_N..MainVm_V, MainWhatDoThe, Main_A..Main_ChipMp)
Pass 1 (Opus fix): 31 items changed.
- MainVm_NothingAdopted, MainVm_NothingToAdopt, MainVm_NothingToAdoptIdentified, MainVm_NothingToAdoptNoFile: Adopt was "übernehmen"; ruling says "aufnehmen" (rule 6); NoFile also "passende" -> "zugeordnete" for "matched" (rule 4)
- MainVm_Remapped, MainVm_SetAside_one, Main_ChipLoaderExplain: Mod used as feminine; decided gender is "der Mod" (rule 6)
- MainVm_ReorderHint: "Apply when done" named no control; now "Übernimm die Reihenfolge" per Apply = übernehmen (rule 3)
- MainVm_PartialBack_one/_other: "Stand" for "setup"; decided "Setup", as in MainVm_BackToSetup (rule 6)
- MainVm_OwnedToggled: "its next deploy" lost the owner {1}; "es" had wrong gender for a mod (rule 4)
- MainVm_PutOriginalBack: "the game's" dropped; {0} is a file name (rule 1)
- MainVm_Rescan_one/_other, MainVm_RescanMe2_one/_other, MainVm_RescanNone: "Neuscan" vs decided "Erneut scannen"; now "Erneuter Scan" (rule 6)
- MainVm_NoLooseToIdentify: unnatural word order (rule 5)
- MainVm_ToolSnapshotting: no verb, did not say the snapshot is being made (rule 4)
- MainVm_NexusTipSignedIn: "es" had no referent; now "das Konto" (rule 5)
- Main_BatchAdded_one/_other: "darauf" placement unnatural; now "bei diesem Spiel" / "bei jedem davon" before the path (rule 5)
- MainVm_TakeOverFailed, MainVm_TookOver, MainVm_TookOverGame: bare "übernehmen" for Take over; ruling says "die Verwaltung übernehmen" (rule 6)
- MainVm_SaveModWorlds_one/_other: "Save-Mod" vs decided "Spielstand-Mod" (rule 6)
- MainVm_NoCfId: "Registry" reads as the Windows registry; now "Eintrag des Spiels in der Spieleliste" (rule 1)
- MainVm_NoMpSpSet, MainVm_ThemeApplied, MainVm_ThemeReadability: "anwenden" for apply; ruling says "übernehmen" (rule 6)

### Chunk 06 (Main_Chip* .. Main_WhichConfigFile)

Pass 1 (Opus fix): 17 items changed.
- Main_ChipMpSafeExplain: calque "geprüfter Sicher-Liste" (rule 5)
- Main_ChipPluginExplain: "game root" rendered as game folder; now Stammordner des Spiels (rule 4)
- Main_CoopLauncherMissingFix: Re-scan label unquoted; now klicke auf „Erneut scannen“ (rule 3)
- Main_DeleteRestorePointBody: restore-point setup Einrichtung -> Setup, per decided row (chunk 20) (rule 6)
- Main_DownloadsFolderBody: "nach Name" -> "nach Namen" (rule 5)
- Main_EnableModsOn: "Mods auf {0}" -> "Mods für {0}" (rule 5)
- Main_InterruptedMoveCheckFailed: subjectless "Konnte nicht prüfen" (rule 5)
- Main_OwnedToggleBepInExOff / On, Main_OwnedToggleUe4ssOff / On: "es" assumed neuter for {0} (a mod, der Mod); phrased around it (rule 5)
- Main_PlayThis: calque "Dies spielen" -> "Damit spielen" (rule 5)
- Main_ResetPartialBody, Main_ResetSealedBody, Main_RestoreSetupOverlay, Main_RestoreSetupReset, Main_RestoreSetupTitle: restore setup Einrichtung -> Setup, matches chunk 20 (rule 6)

### Chunk 07 (ManualMatch, Menu*, Mnd, Mod*, ModRow_*, NewTheme*)
Pass 1 (Opus fix): 13 items changed.
- MenuCheckCurseForge ToolTip: calque "für jeden Mod per Namenssuche (nach bestem Bemühen)" (rule 5)
- MenuIdentifyMods ToolTip: "verfolgt" collides with Nexus Track = Verfolgen; now "erfasst" (rule 6)
- ModRow_GameFileTipHeld: "Aktiviere" for "Turn it on"; now "Schalte sie ein" per decided einschalten (rule 6)
- ModRow_GameFileTipMoved: "Aktiviere sie wieder" for "turn it back on"; now "Schalte sie wieder ein" (rule 6)
- ModRow_GameFileTipOn: "deaktiviert" for "turn it off"; now "schaltet ... aus" (rule 6)
- ModRow_ToggleLockedName: "es" assumed a gender for {0}; phrased around with "diese Datei", and ausschalten (rules 5, 6)
- ModRow_ManagedWarning: "its" dropped; now "dieses Tools" (rule 4)
- NewThemeImport AutomationProperties.Name, NewThemeNewTheme.Text, NewThemeTHEMEAIASSISTED.Text, NewTheme_ImportedWarning, NewTheme_ImportedWarningMore_one/_other: "Theme" to "Design" per controller ruling (rule 6)

### Chunk 08 (NexusCatalog*, NexusModDetail*, NexusOAuth*, Nexus*, Open*, PatchDay*, PickImage*, PluginFeed*, PluginsTxt*, PopularGames*, Profile*, Refresh*, RegistrationRepair*)
Pass 1 (Opus fix): 17 items changed.
- NexusCatalogGet ToolTip: feminine "dieser Mod"; decided is "der Mod" (rule 6)
- NexusCatalogViewGet ToolTip: same (rule 6)
- NexusCatalogViewEndorsedBadge HelpText: "diese Mod" to "diesen Mod" (rule 6)
- NexusCatalogYouHaveEndorsed ToolTip: same (rule 6)
- NexusCatalogViewInstalledBadge HelpText: same (rule 6)
- NexusCatalogYouHaveAlready ToolTip: same (rule 6)
- NexusCatalogViewUpdateBadge HelpText: same, plus comma before "und" main clause (rule 6)
- NexusCatalogYouHaveThis ToolTip: same (rule 6)
- NexusModDetailEndorseToggle ToolTip: same (rule 6)
- NexusModDetailLoadingThisMod.Text: "Diese Mod" to "Dieser Mod" (rule 6)
- NexusModDetailTrackToggle ToolTip: same (rule 6)
- NexusModDetail_LinkTipNexus: "dieser Mod" to "dieses Mods" (rule 6)
- NexusModDetail_LoadFailed: same (rule 6)
- NexusModDetail_LoadFailedBrowser: "dieser Mod" / "der Mod" to "dieses Mods" / "des Mods" (rule 6)
- OpenOnNexusButton ToolTip: "dieser Mod" to "dieses Mods"; never-downloads claim kept (rule 6)
- PluginFeed_UpdatesOff: quoted a guessed label „Plugins aktuell halten“; no Settings control sets KeepPluginsUpdated (no chunk 12 label exists), so a plain description replaces the fake label (rule 3)
- ProfileNameBox.Header: colloquial "an hast" to "eingeschaltet hast" (decided turn on = einschalten) (rule 5)

### Chunk 09 (RemoveAvatar..SaveWriteRisk)
Pass 1 (Opus fix): 9 items changed.
- SaveOffer_Title: {0} is the save type's feed label (Vanilla, Seamless Co-op, Reforged, Alt Saves); "{0}-Charaktere" breaks on multi-word labels, now "Charaktere für {0}" (rule 5)
- SaveOffer_SentenceOne: "{0}-Spielstand" compound with a multi-word label; now "Spielstand für {0}"; "im Modus {2}" kept, {2} is the target type label (rule 5)
- SaveOffer_SentenceMany: "nicht in {0}" vague, now "nicht im Spielstand für {0}"; {0} and {2} are both the target label (rule 5)
- SaveOffer_DetailOne: "{0}-/{2}-Spielstand" compounds; {0} and {2} are both the SOURCE label (code passes s.Type.Label twice); now "Spielstand für {0}/{2}" (rule 5)
- SaveOffer_DetailMany: same as DetailOne (rule 5)
- SaveOffer_Acknowledge: {0} is the source type label, not an item type; "{0}-Gegenstände" now "Gegenstände aus {0}"; "Online-Modus" collided with the mode sense, now "Online-Spiel" (rules 1, 5)
- SaveOffer_SourceLabel: {2:MMM d} renders month-first ("Dez. 15") under de-DE, so "am" read wrong; now "zuletzt gespielt: {2:MMM d}" (rule 5)
- SaveWriteRisk_Body: "zurückspielen" for "put it back"; decided term is "zurücklegen" (rule 6)
- RequiredLauncherBox.Header: "relative exe" left half-English; now "relativer EXE-Pfad" (rule 5)

### Chunk 10 (Saves*, Saves_*)
Pass 1 (Opus fix): 12 items changed.
- SavesCloneTo ToolTip: "überschreibt nie" lacked an object; "überschreibt nie etwas" (rule 5)
- Saves_Cloned: "unverändert" for untouched; "unberührt", as in Saves_Duplicated and Saves_ReplaceWorldBody (rule 6)
- Saves_CloseFirstOverwrite: "es" for a game name of unknown gender; "das Spiel" (rule 5)
- Saves_DeleteConfirmBody: "Dieser hier ist endgültig weg" read as already deleted in a confirm; "Er ist dann endgültig weg" (rule 4)
- Saves_DuplicateBlurb: "der sichere Weg, die falsche zu löschen" added certainty and read as a calque; "löscht man schnell die falsche" (rules 1, 5)
- Saves_GameHoldsWorld: "hält diese Welt" is not German for holds; "verwaltet" (rule 5)
- Saves_Named: "Hier „{0}“ genannt" ungrammatical; "Name hier auf „{0}“ gesetzt" (rule 5)
- Saves_RenameBlurb: "in einem festen Platz" ungrammatical for fixed space; "in einem Feld fester Länge", "das Feld" (rule 5)
- Saves_SaveOfferDismissed: "{0}-Spielstand" compound banned by decided row; "Spielstand für {0}"; passive ask rephrased "626 soll nicht fragen" (rules 3, 5)
- Saves_ScannedNoSlots_one/_other: "die MD5" and "jeder Wert null ist"; "die MD5-Prüfsumme", "alle Werte null sind" (rule 5)
- Saves_SharePacked: "als er selbst" gendered and awkward; "mit dem eigenen Charakter" (rule 5)
Checked: Saves_EditorCredit "Einstellungen → Info" matches chunk 12 SettingsAboutHeading.Text "Info". SavesEmptyText „Jetzt sichern“ matches chunk 01 BackupNowButton.Content.

### Chunk 11 (Saves_World*, Saves_ZipGone)
Pass 1 (Opus fix): 1 item changed.
- Saves_ZipGone: "aus dem es installiert wurde" gave {0} (a save mod, der Mod) a neuter pronoun; phrased around {0} (rule 5).

### Chunk 12 (Settings*, Settings_*)
Pass 1 (Opus fix): 12 items changed. No label changed: Einstellungen, Sicherungspunkte, Info, Zurücksetzen, Alles sichern, Zurückgebliebene Ordner, Übernehmen stay.
- SettingsLeftoversIntro.Text: "leere einen Ordner" read as "empty a folder" and clashed with Sicheres Leeren; the action removes it, now "entferne einen Ordner" (rule 1, 6).
- SettingsResetIntro.Text: "Festplatte" for disk, now "Datenträger" (decided); "auf den Erststart" now "auf den Zustand beim ersten Start" (rule 6, 5).
- SettingsShowTipsAgain tooltip: dismissed was "geschlossen", now "ausgeblendet" (Dismiss = Ausblenden, decided) (rule 6).
- Settings_ArchiveLeftPersonal_one/_other: "identifizierende Datei" calque, now "Datei, die dich identifiziert" (rule 5).
- Settings_ArchiveLooking: subjectless "Schaue nach" read as first person, now "Wird geprüft, was du hast…" (rule 5).
- Settings_ArchiveNoGamesHere: "Keines … ist schon" unnatural, now "Noch keines … ist"; "man" removed; machine = Rechner (rule 5, 6).
- Settings_ArchiveSectionHere, Settings_ArchiveUnresolved, Settings_LeftoverCopied, Settings_NexusExplainerSignedOut: "machine" was "PC" here but "Rechner" in the same chunk and chunks 01, 09; now "Rechner" ("PC" kept where the English says PC) (rule 6).
- Settings_LeftoverCheckFailed: said the folders could not be checked; the English means the search for them failed, now "Suche nach zurückgebliebenen Ordnern fehlgeschlagen" (rule 4).

### Chunk 13 (Settings_* tail, Setup*, Snapshot*, StateChip*, Steam*, Theme*, Tool*/Tools*, TrayIcon*, UpdateMods*, Updates*, UseAsIcon, Vig, Vortex*, WorldList)
Pass 1 (Opus fix): 6 items changed.
- VortexTakeoverTakeOverFolder.PrimaryButtonText: bare "Ordner übernehmen" reads as Apply; now "Verwaltung übernehmen" (rule 6, controller ruling)
- VortexTakeoverVORTEXTAKEOVER.Text: "ÜBERNAHME" same clash; now "VERWALTUNG ÜBERNEHMEN" (rule 6)
- VortexTakeover_Body: imperative with a question mark, bare "Übernimm", "ihn" of unknown gender; now a question with "Die Verwaltung übernehmen" and "den Mod" (rules 5, 6)
- Tools_RemoveBody_one / _other: "zu {2} hinzugefügt" for a path; now "in {2}" (rule 5)
- UpdatesView_NoneChecked: unnatural word order; now "Es wurden noch keine Spiele geprüft." (rule 5)

### Chunk 14 (Adoption, AntiCheat, ArchiveReader, BepInEx, Bnd4, BrokenMods, BulkSnapshot, CoreText, CurseForge, Cyberpunk, DamagedFiles, DataDirMove*, Detail, DirectInject, DropRouter, EditedGameFile, EldenRing, EnginePresets, Engine, ErrorRemedy)
Pass 1 (Opus fix): 16 items changed.
- Adoption_Covered_Match: "abwählst" aligned to the decided tick term (Haken entfernen) (rule 6)
- Adoption_Covered_Md5: same (rule 6)
- Adoption_NameSearchDisagrees: "Das" pointed at {0} of unknown gender; now "Der Vorschlag" (rule 5)
- DamagedFiles_CouldNotRead: "bis es wieder geht" was vague and added "again" (rule 1)
- DamagedFiles_SetAside: "Es wird neu angelegt" had no referent; now "Die Datei" (rule 5)
- DataDirMoveJournal_NeedsYou: "Spieleinrichtung des Spiels" doubled, and "verweise dorthin" had no object (rule 5)
- DataDirMove_NotEnoughSpace: "Schaffe etwas Platz" replaced with the Windows phrasing "Gib Speicherplatz frei" (rule 5)
- ErrorRemedy_DiskFull: same (rule 5)
- DirectInject_DisableFailedClean: "Es ist nichts verschoben geblieben" was ungrammatical; now "Nichts bleibt verschoben" (rule 5)
- DirectInject_EnableFailedStranded_one: "Ablage" is the glossary "Ablageordner" (rule 6)
- DirectInject_EnableFailedStranded_other: same (rule 6)
- DirectInject_OlderBuildOriginal: "die mit dieser nicht startet" attached the failure to the version, not the original file (rule 4)
- DropRouter_ModEngine2Notice: "Config" is now "Konfiguration" (rule 5)
- EldenRing_VerifyReReadFailed: "nur Nullwerte bei den Werten" was a tautology; now "alle Werte null" (rule 5)
- Engine_Reason_DifferentCopy: "ihn" pointed at the data folder; the English "it" is the mod (rule 4)
- ErrorRemedy_TryAgainSuffix: "nach einem Aktualisieren" was a calque; now names the Aktualisieren button as an action (rule 5)
Refresh = "Aktualisieren" checked against app.json RefreshButton (AutomationProperties.Name).

### Chunk 15 (FrameworkDeps, FrameworkInstaller, FrameworkOffer, FrameworkRegistry, FrameworkUsage, GameDefinition, GameFile, Hint, HoldingName, Identify, KnownGood, LaunchOptions, LaunchStatus, LaunchVerification, LibraryCheck, List)
Pass 1 (Opus fix): 16 items changed.
- FrameworkDeps_Note_EldenModLoader: "direkt eingespielte" aligned to the decided "Direct-Inject" term (rule 6)
- FrameworkDeps_Note_ModEngine2: same (rule 6)
- FrameworkInstaller_NoGameExecutable: "Spieldatei" said "game file", not "game executable" (rule 4)
- FrameworkUsage_Ue4ssConsoleOff: "setze ConsoleEnabled" gave no value; now "aktiviere" (rule 4)
- Hint_BanRiskAsks: impersonal "Wer ... modded" (wrong conjugation, no du); now "Wenn du ... moddest, kann dein Konto gebannt werden" (rule 5)
- Hint_BanRiskOffline: same (rule 5)
- Hint_LibraryFoundGames: button named "Verwalten starten"; real label is „Verwaltung starten“ (LibraryStartManaging.Content) (rule 3)
- KnownGood_GameUpdatedSince: word order "nicht allein" was unnatural (rule 5)
- KnownGood_RemovedCantReturn_one: "bring back" uses the decided "zurückholen" (rule 6)
- KnownGood_RemovedCantReturn_other: same (rule 6)
- LaunchOptions_Ac8_Detail: "im Modded-Betrieb" ignored the glossary "gemoddet" and read awkwardly (rule 6)
- LaunchOptions_EldenRing_Detail: "Der Tausch" was a calque of "the trade"; now "Der Kompromiss" (rule 5)
- LibraryCheck_LaunchStaleFix: "Festplatte" is banned by decided.md (Datenträger); imperative aligned to the infinitive fix labels (rule 6)
- LibraryCheck_MovedBlocked: "es dorthin verweisen" was ungrammatical; now "das Spiel dorthin umstellen" (rule 5)
- LibraryCheck_MovedFix: "Auf {0} verweisen" aligned to "umstellen" (rule 6)
- LibraryCheck_UndoDone: "wieder so hergestellt" read as "manufactured"; now "{0} ist wieder so, wie es war" (rule 5)
LaunchVerification_Started / _OneLoaded / _AllLoaded_*: game token already at sentence start; unchanged.

### Chunk 16 (LoadOrder, LoaderIdentity, LongOperation, LooseRoot, LooseScan, MissingGameFile, ModBrowse, ModList, ModListing, ModRow, ModToggle, ModTrees, ModUninstall, NameSearch, OffBoarding)
Pass 1 (Opus fix): 24 items changed.
- OffBoarding_WhatHappened_Unknown_one/_other: "anhand ... nicht einordnen" said "can't classify from"; English is "can't tell apart from the game's own files" (rule 1)
- ModListing_LibraryIdle: "Gerade braucht sie nichts" made the library the one needing; rephrased so nothing that needs it is on; {0} (name list) phrased number-neutral (rule 1)
- OffBoarding_WhatHappened_AllOff_one, _MovedMany_one, _MovedOne_one: dropped "all"; now "den {0} gefundenen Mod" (rule 1)
- OffBoarding_WhatHappened_SureOff_* (6): missing definite article ("the {0} mods") and missing comma before "und" (rule 4/5)
- LoadOrder_StuckMirror_one/_other: "sicher" read as "certainly"; now "gefahrlos"; "einen Namen zurücklegen" was a calque (rule 1/5)
- LoaderIdentity_DlssEnabler: present tense stated a current fact; English is a consequence (rule 4)
- ModList_NoModLane: "verfolgt" is Nexus Track; decided term for 626 tracking is "erfasst" (rule 6)
- ModList_NoneMarked_one: "Dein 1 Mod" ungrammatical for count 1 (rule 5)
- NameSearch_Failed_one/_other: bare count as subject ("1 konnte nicht durchsucht werden"); now "{0} Fund(e) ... nachgeschlagen" (rule 5)
- NameSearch_SearchedAuto/_SearchedRequested: "per Namen" unidiomatic; "sucht mehr" now "sucht weitere" (rule 5)
- LoadOrder_NoPrefix: "Keine Dateien tragen" now singular, natural German (rule 5)
- LoadOrder_PrefixRemoved_one/_other: double "von ... von" (rule 5)

### Chunk 17 (Overlay, Palworld, PatchDay, PendingRestore, PersonalData, PluginOrder, PluginsTxt, ProfileReport, ProfileRestore, ProxyLoader, RegistrationChange, RegistrationRepair, RegistryStore)
Pass 1 (Opus fix): 22 items changed. All 101 items filled (the translator's 99 was a miscount).
- RegistrationChange_GameRootNote: guessed label „Erneut erkennen“; real MenuRedetect.Text is „Launcher & Frameworks neu erkennen“; Launch button label is dynamic, so unquoted „Start-Schaltfläche“ (rule 3)
- Overlay_FileEscapesInstallRoot: subjunctive „läge“ hedged a fact; „liegt“ (rule 1)
- Overlay_NotInstalledNow: „es“ for {0} of unknown gender; repeat {0} (rule 5)
- Overlay_ReplacedWhole: „es“ for {0} (a file path); „die Datei“ (rule 5)
- PatchDay_LibraryVanilla: „Vanilla gespielt“ read as past act; status form (rule 5)
- PatchDay_LoaderBeforeUpdate: "mod loader" dropped to „Loader“ (rule 4)
- PatchDay_LoaderUpdatedDetail: "your" dropped (rule 4)
- PersonalData_SteamAccountId: sentence-initial „Sie“ read as formal address; „Diese Datei“ (rule 5)
- PluginOrder_GroupRefusal: „legt es nicht über“ unnatural; „platziert“ (rule 5)
- PluginsTxt_NoFile: "first" dropped (rule 4)
- ProfileReport_AllHere: „alle davon“ unnatural (rule 5)
- ProfileReport_HeadMade_one/_other: {3} is a date-time; „gesichert am {3}“ (rule 5)
- ProfileReport_NoneHere: word order, "yet" as „noch“ (rule 5)
- ProfileRestore_Relocated_one/_other: „ging in“ calque; „landete(n) im“ (rule 5)
- ProxyLoader_Description_Known: "tracked" uses decided „erfassen“ (rule 6)
- RegistrationChange_EngineChange: „womit … an Standardwerten“ garbled (rule 5)
- RegistrationRepair_Clobbered_Moved/_MovedSourceRemains/_NothingMoved: „laut Anzeige“ wrong sense of "reads as"; „Laut Eintrag“ (rule 4)
- RegistrationRepair_SavedOldFolderRemains: „das“ for {1} ambiguous; „dieser Ordner“ (rule 5)

### Chunk 18 (Remainder_, SafeExtract_, SafeMove_, SaveBundle_, SaveModFlow_, SaveModInstaller_, SaveWrite_, Saves_, Scanner_, Sentence_, Shape_)
Pass 1 (Opus fix): 13 items changed.
- Remainder_BasePakRow: capital "Sie" read as formal address; aligned to "Es ..." of BaseFileRow (rule 5)
- Remainder_LeftAlone_DriveNoFolder: "dort nichts angefasst" widened the claim from "it" to everything there (rule 1)
- Remainder_Reason_NowALink: "nicht hindurch" unclear; "nicht durch ihn hindurch" (rule 5)
- Remainder_ReplacedGameFile: calque "kann das Spiel sie nicht mehr haben"; "könnte dem Spiel diese Datei fehlen" (rule 5)
- Remainder_SystemFolder_WholeDrive: pronoun "ihn" for neuter Laufwerk; "es" (rule 5)
- SafeMove_PutBackFailed: "konnte nicht zurückgelegt werden" had "Das Verschieben" as subject; "kept at" now "aufbewahrt" (rule 1)
- SaveBundle_NewerFormat: bare "Aktualisiere"; "Aktualisiere ihn und versuche es dann erneut" (rule 5)
- SaveBundle_WrongGame: "Ihn" mismatched neuter Bundle (rule 5)
- SaveModFlow_AlreadyPresentNotOurs: calque "schreibt nicht darüber"; "überschreibt 626 sie nicht" (rule 5)
- Saves_CloneExists: {0} is an extension (.co2); "{0}-Spielstand" compound replaced by "Spielstand mit der Endung {0}" (rule 3, decided row)
- Scanner_HoldingFolderShadowed: "jenen Mod" stilted and ambiguous; names „{2}“ (rule 5)
- Scanner_ProfileApplyFailed_one/_other: "angewendet" vs decided Apply = übernehmen, matches MainVm_ApplyFailed (rule 6)

### Chunk 19 (Sheet_, Size_, StaleLoader_, StateStrip_, Themes_, ToolRegistry_, Transport_, TreeHolding_, Ue4ss*, Vanilla*)
Pass 1 (Opus fix): 8 items changed.
- Sheet_Restore_How: quoted a guessed label; no App control is named "Restore a previous setup" (Resources.resw has none), so the quote is dropped and the step follows SettingsRestoreIntro's German ("ein früheres Setup wieder her"); path keeps Einstellungen -> Sicherungspunkte (rule 3)
- Sheet_TurnedOff_Restoring_one: {0} is r.TurnedOffCount, a mod count; "genau {0} davon" read as a subset, now "genau dieser {0} Mod" (rule 1)
- Sheet_TurnedOff_Restoring_other: same, now "genau diese {0} Mods" (rule 1)
- Sheet_TurnedOff_Skip: "es" for a mod (der Mod); now "den Mod" (rule 5)
- StaleLoader_Sentence_NoUrl: "aktualisiere es" ambiguous (game or loader); English means the loader, now "den Loader" (rule 4)
- StaleLoader_Sentence_WithUrl: same (rule 4)
- StateStrip_BanRiskDetail: "für Online-Spiele" reads "for online games"; aligned to the other chunks' "für das Online-Spiel ... gebannt werden" (rules 1, 6)
- Themes_ContrastBelowFloor: "4,5:1" beside {2}, which Core formats invariant ("3.2"); now "4.5:1" so both ratios match (rule 4)

### Chunk 20 (BaseGameFiles, LibraryCheck, LoadOrder, RestorePoint, SafeClear)
Pass 1 (Opus fix): 5 items changed.
- LibraryCheck_UndoMovedRefused: "auf den alten Ort verweisen" a calque for re-pointing a path; now "auf den alten Speicherort umstellen" (rule 5)
- RestorePoint_Restore_NotPutBack_one: "put back" was "zurückgebracht"; chunk 06 uses "zurückgelegt" (rule 6)
- RestorePoint_Restore_NotPutBack_other: same (rule 6)
- RestorePoint_Restore_Recovered: "had stopped" rendered as present perfect; now pluperfect "war ... stehen geblieben" (rule 4)
- SafeClear_RemainderUnreadable: "den Rest leeren" empties the remainder, not the folder; now "den Rest daraus zu räumen" (rule 5)

### outside activation, 2026-12-29
Pass 1 (Opus fix): 1 item changed.
- Activation_UnknownGame: "Starten-Menü" is no UI label and reads as the Windows Startmenü; the English "Launch menu" is the split button's menu, and Core already calls that button "Start-Schaltfläche" (RegistrationChange_GameRootNote); now "Erstelle über das Menü der Start-Schaltfläche des Spiels ein neues Symbol." (rules 3, 6)
Pass 2 (English revised, Activation_UnknownGame re-translated and Opus-reviewed): Dieses Symbol verweist auf ein Spiel, das 626 nicht mehr verwaltet. Öffne das Spiel in 626 und erstelle über das Menü der Schaltfläche „Spielen“ ein neues Symbol.
Pass 3 (final review fix, 2 keys added, translated and Opus-reviewed): 0 items changed. Activation_FinishWhatIsOpen keeps "nichts geändert" as Activation_UnreadableLink has it and "Symbol" for the icon; MainVm_GameChangedNothingMoved keeps both {0} and the du form, and claims only what the English does (nothing changed, open the game and try again).
