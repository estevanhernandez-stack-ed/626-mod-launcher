# ru-RU review log

## Glossary

Address form: `вы`, per `voice.md`. Lowercase inside a sentence, never the polite capital `Вы`. Each term below is used the same way in every Russian sentence.

| Term | Russian | Reason |
|---|---|---|
| Safe Clear | Безопасное снятие модов | Says what it does: every mod comes off the game, safely. Avoids "очистка", which Russian Windows uses for Disk Cleanup ("Очистка диска") and which reads as deleting files. "Снятие" means taking off, not destroying. |
| Patch Day | День патча | "Патч" is the normal Russian gaming word for an update; the phrase reads as a feature name. |
| restore point | точка возврата | Not "точка восстановления": in Russian Windows that names System Restore, and reusing it would suggest 626 makes a Windows restore point. That overpromises what 626 touches. "Точка возврата" still reads as "a point you can go back to". |
| load order | порядок загрузки | The established term on Russian Nexus pages and in Russian Skyrim and Fallout modding communities. |
| library check | проверка библиотеки | "Библиотека" is the word Russian Steam and Xbox use for a game library; "проверка" is the plain word for a check. |
| loadout | набор модов | A loadout is a saved set of mods. "Снаряжение" would mean gear in a game. "Набор модов" is short and clear without the English. |
| mod | мод | Masculine: "мод", plural "моды", genitive plural "модов". The standard word in Russian modding communities. |
| loader | загрузчик | Russian modders say "загрузчик" (as in "загрузчик модов", "загрузчик скриптов"). The transliteration "лоадер" is slang. |
| plugin | плагин | Standard Russian, and what Russian Bethesda modders say for .esp/.esm files. |
| framework | фреймворк | The term Russian modders use for UE4SS, BepInEx and the like; no native word is in use. |
| game folder | папка игры | Plain Russian for the game's install folder; matches the Windows Explorer word "папка". |
| holding folder | папка хранения | Where 626 keeps turned-off mods. "Хранение" means keeping, and it does not suggest deletion. Avoid "буфер" (the clipboard is "буфер обмена") and "корзина" (the Recycle Bin). |
| ban risk | риск бана | Russian gamers say "бан" and "забанить" for an account ban. The phrase is short enough for the chip. |
| vanilla | ванилла | Russian modding communities use "ванилла" for the unmodded game (adjective "ванильный"). Where the English adds "(no mods)", keep "(без модов)". |
| modded | с модами | The natural Russian phrase ("играть с модами"). The slang participle "модованный" is not settled usage. |

## Surfaces

Route: opus for every chunk. Each chunk had a translator, an Opus fix pass (pass 1), then an independent Opus verdict review applied with `apply --write` (round 2). Then one Opus pass over 26 `_one` plural forms (Russian `one` also covers 21, 31…; 16 fixed), a sweep of ё to е, 7 controller fixes the fences caught (one duplicated `{2}`, six sentences that dropped 626 as the subject), and a final round 3 over the 46 fields those changed (45 approved, 1 revised).

| Chunk | Catalog | Translator | Pass 1 changes | Blockers fixed | Round 2 fixes |
|---|---|---|---|---|---|
| 01 | app | Sonnet | 9 | 0 | 3 |
| 02 | app | Sonnet | 6 | 1 ("no identity is saved" widened to "nothing is saved") | 3 |
| 03 | app | Sonnet | 22 | 3 (auto-clear read as cleanup; back-to-setup; wrong case after «из») | 0 |
| 04 | app | Sonnet | 16 | 4 (3 uninstall lines softened a permanent delete; partial put-back meaning) | 1 |
| 05 | app | Sonnet | 19 | 0 | 1 |
| 06 | app | Sonnet | 16 | 0 | 18 |
| 07 | app | Sonnet | 11 | 1 ("the launcher" became "626") | 0 |
| 08 | app | Sonnet | 12 | 1 (dropped "installed") | 0 |
| 09 | app | Sonnet | 22 | 2 (an instruction read as automatic; added "only") | 4 |
| 10 | app | Sonnet | 11 | 1 (wrong folder in "nothing deletes") | 3 |
| 11 | app | Sonnet | 13 | 0 | 0 |
| 12 | core | Sonnet | 29 | 3 (copy vs mod; dropped "back"; a date read as a game) | 2 |
| 13 | core | Sonnet | 38 | 3 (626's lookup cap called Nexus's; launcher data vs launcher; selected vs resolved) | 2 |
| 14 | core | Sonnet | 35 | 2 ("needs no one" reversed; dropped "none of") | 8 |
| 15 | core | Sonnet | 19 | 1 ("tell by the files" vs "tell from them") | 1 |
| 16 | core | Sonnet | 2 | 1 (ban-risk acknowledgment made vague) | 0 |
| 17 | core | Sonnet | 12 | 3 ("via" for "managed by", twice; dropped "its") | 0 |
| 18 | core | Opus | 11 | 3, plus 1 in round 2 (a loader called a mod) | 0 |

Cross-chunk rulings: Adopt = принять, Apply = применить, Take over = взять управление на себя, game list = список игр (never реестр), Remove from 626 = Убрать, Uninstall = Удалить (626's uninstall deletes the files), agent tool = инструмент для агента, the Setup dialog = окно «Конфигурация», е not ё except «всё», аккаунт for the game account a ban hits and учетная запись for Nexus.

### Chunk 01

Pass 1 (Opus fix): 9 items changed.
- AutoCheckModUpdatesCheck tooltip: "Refresh Nexus stats" is no control's label; it is the Refresh button's job. Now names «Обновить» and "обновление данных Nexus", as in RefreshButton's tooltip (rule 3)
- BackdropBox tooltip: «Сплошной» verified against SettingsBackdropSolid (chunk 09); "tint" was dropped from the Mica sentence (rule 4)
- AddGamePickTheSteam: "register on Add" now names the button «Добавить» (rule 3)
- ArchiveIncludeHistoryCheck tooltip: "by far" was dropped (rule 4)
- CloseToTrayCheck.Content: calque "Оставлять работать" (rule 5)
- CloseToTrayCheck tooltip: "instead" dropped; "трей" now "область уведомлений", the term the checkbox uses (rules 4, 6)
- FrameworkInstallReversibleRemoveIt: doubled "его" (rule 5)
- FrameworkInstall_Author: "от {0}" calque, now "автор: {0}" (rule 5)
- FrameworkUnrecognizedNudgeThisZipLooks: dangling "этим" now "этим фреймворком" (rule 5)

### Chunk 02

Pass 1 (Opus fix): 6 items changed.
- IdentifyReviewBlurb.Text: "ничего не сохраняется" widened "no identity is saved"; now "определения не сохраняются" (rule 1)
- LaunchSplitButton ToolTip: "между запуском с модами, ванилла" ungrammatical; "выбранную" for "shown" (rule 5, rule 4)
- GameSetup_LocationCorrected: "по определению" reads as "by definition"; now "согласно определению" (rule 5)
- GameSetup_LocationCorrectedMissing: same as above (rule 5)
- LibraryCheck_CannotFixMissing: "больше нет насовсем" unnatural; now "пропала насовсем" (rule 5)
- LibraryCheck_CannotMoveHere: "конфигурацией игры" named no control; now окно «Конфигурация», the dialog's real title (rule 3)

### Chunk 03

Pass 1 (Opus fix): 22 items changed.
- LibraryNoInstalledGames.Text: «+ Игра» already matched AddGameButton (chunk 01); "укажите 626 игру" reworded to "укажите игру для 626" (rule 5)
- LibraryModdingThisGame tooltip: "в этой игре при игре онлайн" repeated игре; same ban-risk strength kept (rule 5)
- MainVm_BanRiskWarning: same rewording as the tooltip, kept in step (rule 6)
- Library_QuietManifestRelink: feminine "связана" agreed with {0} of unknown gender; now "Игра {0}" (rule 5)
- MainVm_AlreadyInLibrary: "на нее" agreed with {0}, impersonal "переключились"; now "Игра {0} … 626 переключился на нее" (rule 5)
- Library_RemoveFailed: dropped the "so" of "so nothing was changed" (rule 4)
- Library_UpdatesEntryTip_one/_few/_many: missing comma and wrong object in "увидеть какие"; now "увидеть, у каких" (rule 5)
- LoadoutMpSegment/LoadoutSpSegment.Content: MP/SP, but the chips are МП/СП (decided, Main_ChipMp) (rule 6)
- MainMarkMPRisky/MainMarkMPSafe/MainMarkSPOnly: MP/SP changed to МП/СП (rule 6)
- MainAutoClear.Text: "очистка" misread; the item clears the manual MP mark, now "Авто (снять пометку)" (rule 4)
- MainConfigCockpitEdit tooltip: "привязки клавиш" changed to the decided Keybinds term "горячие клавиши" (rule 6)
- MainVm_AutoBackupFailed: calque "резервная копия … не удалась" (rule 5)
- MainVm_BackToSetup: noun "Возврат" read as in progress; now "Возвращена ваша конфигурация" (rule 4)
- MainVm_Backfilled_one/_few/_many: "из {1}" put the nominative MainVm_NexusArchiveCount phrase in the wrong case, and "Дозаполнено N мода" was unnatural; now "Сведения дополнены для {0} мода/модов. Источник: {1}." (rule 5)
- MainVm_DepHint: "Совет" for "Heads up" was too weak, and masculine "нужен … его" agreed with {0} of unknown gender (rules 4, 5)

### Chunk 04

Pass 1 (Opus fix): 16 items changed.
- MainVm_FrameworkUninstallFailed: Деинсталлировать, controller ruling is Удалить (rule 1)
- MainVm_FrameworkUninstalled: Деинсталлировано, now Удалено (rule 1)
- MainVm_ModUninstalled: Деинсталлировано, now Удалено (rule 1)
- MainVm_NexusChipAccount: Аккаунт, decided term is учетная запись (rule 6)
- MainVm_NexusConnectFirst: аккаунт, now учетная запись (rule 6)
- MainVm_NexusNotConnected: аккаунт, now учетная запись (rule 6)
- MainVm_NexusTipConnect: аккаунт, and "войти из Настроек" calque (rules 5, 6)
- MainVm_NexusTipSignedIn: "управлять в Настройках" had no object (rule 5)
- MainVm_NexusFinalizing: "завершается вместе с Nexus" calque (rule 5)
- MainVm_NoMpSpSet: MP/SP, decided МП/СП (rule 6)
- MainVm_NoWayToStart: "game setup" named as окно «Конфигурация» (controller ruling); "Steam or game exe target" restored (rules 3, 4)
- MainVm_PartialBack_one/_few/_many: "в вашей конфигурации" said changes made inside the setup, not back to it (rule 4)
- MainVm_PutMissingBack: {1} is a mod name, added Мод for agreement (rule 5)
- MainVm_LuaInstalled: "в Mods для UE4SS" misread the folder ue4ss\Mods (rule 4)

### Chunk 05

Pass 1 (Opus fix): 19 items changed.
- MainVm_RescanNone: "mod launchers" rendered as загрузчики (loaders); now лаунчеры (rule 6)
- MainVm_SaveCopied: "не тронуто" unnatural; осталось нетронутым (rule 5)
- MainVm_SearchRateLimited: "остальное запустите позже" garbled; запустите поиск снова для остального, as MainVm_SearchStopped (rule 5)
- MainVm_SecSinglePlayer: СИНГЛПЛЕЕР slang, the chips say одиночная игра; ОДИНОЧНАЯ ИГРА (rule 6)
- MainVm_SetAside_one/few/many: "до обновления" dropped whose update; до его/их обновления (rule 4)
- MainVm_ThemeUnknown: «которую» attached to the wrong noun; split the sentence (rule 5)
- MainVm_TookOver: {0} is a folder name; Взято управление папкой {0} ... ею (rule 5)
- Main_BanRiskBody: word order unclear ("Моды в этой игре для онлайн-игры"); reordered, claim unchanged (rule 5)
- Main_BatchAdded_one/few/many: «Еще» → «Найти существующие моды» names no control; the More menu item is MenuIdentifyMods «Определить мои моды…» (rule 3)
- Main_ChipConfigExplain: keybinds = горячие клавиши per decided table (rule 6)
- Main_ChipMpSafeExplain: "говорит" calque; указывает (rule 5)
- Main_ChipMpUnknownExplain: badge as значок collides with icon = значок; метку (rule 6)
- Main_ChipPluginExplain: "в корне игры"; в корне папки игры (rule 5)
- Main_CoopLauncherMissingFix: launch label "Play (Seamless Co-op)" is an unkeyed persisted literal, shows in English; quoted as is. "задают" read as a statement; нужно задать (rules 3, 4)
- Main_EnableModsOn: {0} is a game name; в игре {0} (rule 5)

### Chunk 06

Pass 1 (Opus fix): 16 items changed.
- Main_NexusReconnectBody: quoted label did not match the Settings button «Подключить учетную запись Nexus» (rule 3)
- Main_NexusReconnectTitle: аккаунт -> учетная запись, one term for Nexus account (rule 6)
- Main_MoveDataChoice: said "626 запишет" where the English says the launcher; the clause now follows the English (rule 6)
- Main_NoParseableEntries: unnatural "удается разобрать" (rule 5)
- Main_OwnedToggleBepInExOff/On: ".dll ... переименован" lacked a noun, now "файл .dll" (rule 5)
- Main_RestoreSetupReset: архивированной -> заархивированной (rule 5)
- Main_WhichConfigFile: missing verb, read as a fragment (rule 5)
- ManualMatchUrlBox.PlaceholderText: English "or" left untranslated (rule 3)
- MenuCheckSetup tooltip: calque "что говорит конфигурация" (rule 5)
- MenuRedetect.Text: aligned with «Определить заново», the label Core RegistrationChange_GameRootNote names (rule 3)
- ModRow_BadgeSpOnly: aligned with the СП chip (Main_ChipSp), and 2.3x the English on a badge (rules 2, 6)
- ModRow_ClassBoth/ClassMp/ClassSp: loadout is "набор модов" (glossary), MP is мультиплеер (decided) (rule 6)
- ModRow_ClassLoader: отключить -> выключить, the decided turn-off verb (rule 6)

### Chunk 07

Pass 1 (Opus fix): 11 items changed.
- ModRow_UninstallName: Деинсталлировать -> Удалить; uninstall permanently deletes the mod's files (Main_UninstallModBody), matches Main_Uninstall and FrameworkRow_UninstallName (rule 1, 6)
- ModRow_GameFileTipMoved: calque "переместила в сторону"; "turn it back on" lost "back" (rule 5, 4)
- ModRow_ManagedWarning: "Управляется через {0}" reads as "via"; now "Под управлением {0}" (rule 5)
- ModRow_MpSpOnlyTip: loadout now glossary "набор модов" (rule 6)
- ModRow_ToggleLockedName: "не будет это выключать" unnatural and gender-unsafe; phrased around {0}, matches GameFileTipOn (rule 5)
- NewTheme_PromptCopied: "верните JSON сюда" unnatural (rule 5)
- NexusLoadMoreButton tooltip: Получить is the Get button's label; now Загрузить (rule 6)
- NexusModDetail_LinkTipExternal, NexusModDetail_LinkTipNexus: future "Откроет" -> "Открывает", matches OpenOnNexusButton tooltip (rule 6)
- NexusOAuth_NotConfigured: "настраивается вместе с Nexus" off-meaning; now "через Nexus еще настраивается" (rule 4)
- OpenOnNexusButton tooltip: "The launcher" had become "626"; now Лаунчер per decided table (rule 1)

### Chunk 08

Pass 1 (Opus fix): 12 items changed.
- RefreshButton.ToolTip: "если подключение есть" misread "when connected" (to Nexus); now "если вы подключены" (rule 4)
- SafeClearYourModsAre.Text: "сбросится к первому запуску" unidiomatic; "вернется к состоянию первого запуска" (rule 5)
- SaveBundleImportButton.Content: "Загрузить сохранение" reads as in-game load; "Импортировать сохранение…" (rule 5)
- Saves_BroughtIn: "сохранение было сохранено в снимок" awkward; aligned to import label (rules 5, 6)
- SaveEditor_EditFailed: "Snapshots list" now names the list label «Снимки» (rule 3)
- SaveOffer_Acknowledge: "принести" -> "перенести" (rule 5)
- SaveWriteRisk_Title: "для {0}" -> "игры {0}" (rule 5)
- SavesEdit.Content: "Править" -> "Изменить", matches Saves_EditName and other chunks (rule 6)
- SavesSaveModEmpty.Text: dropped "installed"; now "не установлены" (rule 1/4)
- SavesShare.ToolTip: "передать другому" -> "кому-то другому" (rule 5)
- SaveOffer_DetailMany / SaveOffer_DetailOne: "остается" -> "останется" for "stays" (rule 5)

### Chunk 09

Pass 1 (Opus fix): 22 items changed.
- Saves_ModsNotInstalled_one/_few/_many: {0} is missing.Count (a bare number); the noun now rides in each form ("{0} мод/мода/модов"), and "пока вы не добавите его" no longer reads as the save (rule 5). Saves_ModCount forms kept nominative: they are also used in Saves_Packed, so the colon form in Saves_ModsBuiltWith / Saves_ModsAllInstalled stays.
- Saves_BudgetOver_one/_few/_many: "too long" rendered as "слишком много" (rule 4).
- Saves_DeleteConfirmBody, Saves_WhyNotInGameHosted, Saves_WhyNotInGameOwnSave, SettingsAppearanceIntro.Text: "the launcher" was 626, decided term is лаунчер (rule 6).
- Saves_WhyNotInGameHosted: added "только" not in English (rule 1).
- SettingsAppearanceIntro.Text: English instructs ("Use it as ... derive"); Russian stated it as automatic (rule 1).
- Saves_Duplicated: {1} (world name) took masculine agreement; phrased as «мир «{1}»» (rule 5).
- Saves_WorldRestored, Saves_ZipGone: pronoun agreeing with an unknown-gender {0}; phrased around it (rule 5).
- Saves_EditorCredit: path labels unquoted and "for credits" dropped (rules 3, 1).
- Saves_SharePacked: "как он сам" calque, now "своим персонажем" (rule 5).
- SettingsButton tooltip: "аккаунт Nexus" vs decided "учетная запись Nexus" (rule 6).
- Saves_Edited, Saves_NoCharacters, Saves_RenameBlurb, Saves_SignInLeftOut_one, Saves_SnapshotSaved, SettingsArchiveIntro.Text: ё written where е is the rule (decided).

### Chunk 10


Pass 1 (Opus fix): 11 items changed.
- Settings_ArchiveNothingDeletes: "в папке мода" (a mod's folder) for "a mod folder", and "моды ... не очищают" made the mods the actor of clearing (rule 1, rule 5)
- Settings_ArchiveUnresolved: bare count {0} as object of «найти» read as a number being found; count moved into parentheses (rule 5)
- Settings_LeftoverDetail_one/_few/_many: em dash replaced by "·", restored "—" (rule 4)
- Settings_LeftoverNotLeftOver: masculine "оставшимся" agreed with {0} of unknown gender; phrased around with «Папка {0}» (rule 5)
- Settings_NexusConnectAccount: "аккаунт" vs decided label «учетная запись Nexus» for NexusConnectButton.Content (rule 6)
- Settings_NexusSwitchAccount: same, «Сменить учетную запись» (rule 6)
- Settings_NexusExplainerConnected: "аккаунт" to «учетная запись», agreement fixed (rule 6)
- Settings_NexusExplainerSignedOut: "Ваш вход ... отправляется" unnatural for the stored sign-in; now «Данные входа хранятся ... отправляются только в API самого Nexus», claim unchanged (rule 1, rule 5)
- Settings_NexusFinalizing: "на стороне Nexus" shifted the action to Nexus's side; now «Защищенный вход в Nexus завершается.» (rule 4)

### Chunk 11

Pass 1 (Opus fix): 13 items changed.
- StopButton tooltip: "kept for review" read as проверка; Все needed ё (rules 5, 6)
- ToolsBanSafeMod.Text: colloquial "в плане бана"; now "безопасный с точки зрения бана", same claim, no more (rules 1, 5)
- Tools_RemoveBody_one/_few/_many: все → всё (ё rule, decided table) (rule 5)
- TrayIcon_WindowFailed: "в трее" vs "область уведомлений" in TrayIcon_AddFailed (rule 6)
- UpdatesOpenGame tooltip: chips = чипы, as in other chunks, not значки (значок = icon) (rule 6)
- UpdatesView_EmptyUnchecked_one, UpdatesView_Unchecked_one: "откройте ее" wrong for 21, 31 (one category); now "откройте игру" (rule 5)
- UpdatesView_InstalledListed: separator · restored (rule 4)
- UpdatesView_NoneCheckedBody: "обновления с Nexus" read as updates, not Refresh runs; всё (rules 4, 5)
- VortexTakeover_Body: "управление ... управлять здесь" left the object unclear; "управлять этим модом здесь" (rule 5)
- VortexTakeoverVORTEXTAKEOVER.Text: ПЕРЕДАЧА УПРАВЛЕНИЯ → ВЗЯТЬ УПРАВЛЕНИЕ, decided Take over term (rule 6)
Kept: STR/VIG Latin (official Russian abbreviations not certain). Tools_RemoveIt and ToolConfigureSave Uninstall stay Удалить: code deletes files (FrameworkInstaller undo; ToolConfigureDialog deletes InstallDir).

### Chunk 12


Pass 1 (Opus fix): 29 items changed.

- Adoption_Headline_Inert, Adoption_Headline_InertTitled, Adoption_Headline_Unidentified: masculine agreement with {0} (a file name of unknown gender); neuter impersonal form now (rule 5).
- Adoption_NameSearchDisagrees: "Он" agreed with {0} of unknown gender; now "Этот вариант" (rule 5).
- BrokenMods_SummaryOn_one/_few/_many: {2} is a date, "обновления игры {2}" read as a game name; now "от {2}" (rule 4).
- BulkSnapshot_Saved: Profiles is a dialog, not a section; "в окне «Профили»", and "Восстановить" for "restore" (rules 1, 3). «Профили» matches ProfilesButton.Content in chunk 08.
- DamagedFiles_SetAside: "It starts fresh" had no subject; now "Файл начинается заново" (rule 5).
- DataDirMoveJournal_NeedsYou: "the game's setup" now names the dialog label «Конфигурация» (GameSetupTitle, chunk 02), and "point it there" names {2} (rules 3, 4).
- DirectInject_AlreadyBack: "back" was dropped; "уже снова" (rule 1).
- DirectInject_EnableFailedStranded_one/_few/_many: "в хранение" replaced by the glossary term "в папку хранения" (rule 6).
- Engine_Reason_DifferentCopy: "оставил её" pointed at the copy, the English means the mod; now "оставил мод" (rule 1).
- ErrorRemedy_TryAgainSuffix: "после «Обновить»" was ungrammatical; now "нажмите «Обновить» и повторите попытку" (rule 5).
- ё replaced by е per ru-RU-decided.md (всё kept): Adoption_NameSearchAgrees, BepInEx_DisabledCopyExists, DataDirMove_InUse, DirectInject_DisableFailedClean, DirectInject_OlderBuildOriginal, DirectInject_TakenInGameFolder_one/_few/_many, EditedGameFile_Detail, EldenRing_VerifyByteDrift, Engine_Reason_AlreadyOnDifferentCopy, Engine_Reason_PluginsTxtNoAdd, Engine_StillOnAfterTurnOff, plus the items above (rule 6).

### Chunk 13

Pass 1 (Opus fix): 38 items changed.
- FrameworkInstaller_NoGameExecutable: "выбранной" for "resolved" (rule 1)
- FrameworkOffer_MayNeed / _Needs / _Title: gender agreement on {0} of unknown gender; anchored on "фреймворк {0}" (rule 5)
- FrameworkUsage_InstalledAt: calque "Установлено в:" (rule 5)
- FrameworkUsage_Ue4ssConsoleOff: "включите ... чтобы включить" doubled verb (rule 5)
- FrameworkUsage_Ue4ssModsPath: awkward "Моды кладите в:" (rule 5)
- GameDefinition_SteamAppIdDigits: neuter agreement on {0} field name; "Значение {0}" (rule 5)
- Hint_BanRiskAsks / Hint_BanRiskOffline: clumsy "Моды для этой игры при игре онлайн"; claim unchanged (rule 5)
- HoldingName_TooLong: "его" referred to the name, not the file; held = поместить на хранение (rules 4, 6)
- Identify_Downloads_Capped_one/_few/_many: "лимит Nexus" claimed the limit is Nexus's; it is the per-run limit on Nexus lookups (rule 1)
- KnownGood_RemovedCantReturn_one/_few/_many: tautology "Возврат назад", "вернет это" (rule 5)
- LaunchOptions_Ac8_Detail: set aside = откладывает (decided term) (rule 6)
- LaunchOptions_EldenRing_Detail: calque "идет своим путем" (rule 5)
- LaunchVerification_Loaded / _NotAmongOpen / _StaleLog / _Unknown / _WroteLog: masculine agreement on {0}; anchored on "Загрузчик {0}" (rule 5)
- LaunchVerification_OneLoaded: "его загрузчик" gendered on game name {0} (rule 5)
- LibraryCheck_LaunchStaleFix: Re-scan names the control, «Пересканировать» (rule 3)
- LibraryCheck_MovedBlocked: "указать на эту папку" lost "626" and "point the game there" (rule 4)
- LibraryCheck_MovedData_one/_few/_many: "ее лаунчера" read as the game's own launcher; it is 626's data for the game (rule 1)
- LibraryCheck_RelinkFix: word order "ID ее магазина" (rule 5)
- LibraryCheck_UndoChangedSince: "он" gendered on {0}; 626 as actor restored (rule 5)
- LibraryCheck_UndoDone: neuter agreement on {0} (rule 5)
- LoadOrder_AppliedByRenaming_one/_few/_many: Undo names the state-strip button «Отменить» (StateStrip_LoadOrderAction) (rule 3)
- LoadOrder_LeftThese / _LeftThis: "Эти объекты" filler (rule 5)

### Chunk 14

Pass 1 (Opus fix): 35 items changed.
- ModListing_LibraryUnknown: «ей никто не нужен» said "it needs no one", the reverse of "nothing needing it" (rule 1)
- ModList_NoneMarked_one: "Ваш мод ({0})" wrong for 21, 31 (Russian one category) and dropped "none of"; rephrased (rule 1)
- NameSearch_Failed_one/few/many: {0} counts unnamed finds (r.Failed, DiscoveryNameSearch.cs); added noun "позиции/позиций" replaced by the siblings' "находки/находок" (rule 6)
- ModList_NoModLane: "об её" ungrammatical; "won't do" rendered as "doesn't do" (rules 4, 5)
- ModUninstall_NotAnInstalledMod: dropped "instead" (rule 4)
- ModTrees_LeftoverHeld: "куда они относятся" calque for "where they go"; also gender around {0} (rule 5)
- LooseScan_EvidenceLoose: adjective on a genderless extension token; added "файл" (rule 5)
- MissingGameFile_NoCopy, MissingGameFile_OlderCopy, MissingGameFile_PutBack: gender agreed with a name of unknown gender; "Мод «{0}»" (rule 5)
- ModListing_LibraryInUseSingle, ModTrees_LeftoverUnreadable: same, "Мод {0} включен" (rule 5)
- ModUninstall_Left_one/few/many: agreement with a name list; neutral "Удалено: {1}" (rule 5)
- OffBoarding_WhatHappened_SomeOff_* and _StillActive_* (18 items): "все еще активны" can read "all still active"; "по-прежнему" (rule 4)

### Chunk 15

Pass 1 (Opus fix): 19 items changed.
- OffBoarding_WhatHappened_Unknown_one/_few/_many: "отличить по файлам" said "distinguish by means of the game's files", not "from them" (rule 1)
- Overlay_VerifyFailed: double "при", clumsy (rule 5)
- PatchDay_LibraryUpdated: "с ... с" calque for "since"; now "после" (rule 5)
- PatchDay_ModdedDetail: "после обновления {0}" broke when {0} is the "Эта игра" fallback; phrased as "{0}: ..."; "загрузчик может не загрузиться" tautology (rule 5)
- PluginOrder_MasterRefusal: "move" rendered as "поставит" (place); now "переместит" (rule 4)
- ProfileRestore_NewerFormat: "Обновитесь" unnatural; "Обновите лаунчер" (rule 5)
- ProfileRestore_Relocated_one/_few/_many: "из другой папки, чем используется" ungrammatical calque (rule 5)
- ProxyLoader_Description_Known/_Unknown: "загружается в игру Windows" read as "into the game Windows"; now "Windows загружает его в игру" (rule 4)
- RegistrationRepair_Clobbered_Moved/_MovedSourceRemains/_NothingMoved: "setup" is «Конфигурация» per decided table, not "настройку" (rule 6)
- RegistrationRepair_SavedOldFolderRemains: "проверенной" dangling agreement after path {1} (rule 5)
- Remainder_LinkNotFollowed, Remainder_LinkNotSwept: pronoun "его" did not agree with "ссылка" (rule 5)

Counted nouns checked against call sites: ProfileRestore_Skipped counts RestoreOutcome per game (ProfileRestore.cs:88), ProfileReport_Head/HeadMade/SomeHere/SomeWaiting count games (ProfileReport.cs:48-65), DetailMods/DetailMissing count mods, DetailSaves counts save files. The translator's "игра" assumption holds; no change.

### Chunk 16

Pass 1 (Opus fix): 2 items changed.
- Remainder_Reason_KeptForBanRisk: "с подтверждением" was vague (reads as any confirmation); now names the ban-risk acknowledgment, "восстановите это" made "его" (rule 1, rule 5)
- Sheet_Group_TurnedOff: "Выключено" did not agree with plural "они" and the sibling headings (rule 5)

Checked and kept: Reset/Remove world = Сбросить/уберите (matches Saves_ResetName / Saves_RemoveName, chunk 09); «Сохранения» = SavesButton.Content (chunk 08); lane = канал and registration = запись игры (already in ru-RU-decided.md); Shape_LoaderChecked keeps «Пользователь» because the English says "The user".

### Chunk 17

Pass 1 (Opus fix): 12 items changed.
- Sheet_Owned: "управляется через" read as "via", not "managed by" (rule 1)
- Sheet_TurnedOff_CopiedAll_one: "Его копия" wrong for 21, 31 (one category); count-neutral now (rule 5)
- Sheet_TurnedOff_CopiedSome: "Копия {0} из них" ungrammatical for counts above 1 (rule 5)
- Sheet_TurnedOff_Restoring_one: "этот {0} мод" wrong for 21, 31 (rule 5)
- Sheet_TurnedOff_InConfig: "конфигурация" collided with setup term; now "файл конфигурации" (rule 6)
- Sheet_TurnedOff_InData: "its" (the game's) dropped (rule 1)
- StaleLoader_Sentence_NoUrl: "с момента установки" lost "since you installed it" (rule 4)
- StaleLoader_Sentence_WithUrl: same (rule 4)
- StateStrip_LaunchOptionDetail: dropped "set before"; reworded to "until the launch option is set, no mod loads" (rule 4)
- StateStrip_VortexManagedDetail: "управляются через" read as "via", not "managed by" (rule 1)
- Ue4ssLua_ModExists: "first" dropped (rule 4)
- Ue4ss_Desc_Keybinds: "привязки клавиш" vs decided Keybinds = горячие клавиши (rule 6)

### Chunk 18

Pass 1 (Opus fix): 11 items changed.
- BaseGameFiles_RemoveRefused: «его» guessed the gender of {0}; now «этот файл» (rule 5)
- BaseGameFiles_TurnOffRefused: same gender guess on {0}; now «этот файл» (rule 5)
- LibraryCheck_UndoMovedRefused: dialog named «Настройка игры», real title is «Конфигурация» (controller ruling); «вернуть игру на прежнее место» read as moving the game, now «указать игре прежнее расположение» (rules 1, 3)
- RestorePoint_InterruptedNewerAcknowledge: calque «Уходит»; tenses now future (rule 5)
- RestorePoint_Journal_Acknowledge: same calque; «ничего не будет восстановлено за вас» (rule 5)
- RestorePoint_Restore_NotBackOn_one/few/many: «снова не включено» read as "failed again"; now «не включено/не включены обратно» (rule 1)
- RestorePoint_Restore_Recovered: «мод остановился на полпути» unnatural; now «выключение «{1}» было прервано на полпути» (rule 5)
- SafeClear_StillActive: «активен» guessed the gender of {1}; dash form «— по-прежнему активно» (rule 5)
- SafeClear_StillHeld: «сохраняйте эту папку» clashes with "save"; now «не удаляйте эту папку», same strength (rules 1, 6)
Confirmed: NotBackOn/NotPutBack and Prune_* reorders change no claim; all tokens present; plural forms agree.

### `_one` forms pass

Pass 1 (Opus fix): 16 items changed. Check: every `_one` text read at 21 as well as 1; call sites in `src` read where {0}'s role was unclear.

- AddGame_BatchPromptCopied_one: ok: "его" refers to запрос, not the counted game.
- FrameworkInstall_OverwriteWarning_one: fixed: "а его копия" pointed at the counted file (wrong at 21); now "с сохранением резервной копии" (rule 4).
- Library_UpdateBadgeTip_one: fixed: "есть обновление … посмотреть его" was singular for 21 mods; now "{0} мод можно обновить … посмотреть подробнее" (rule 4).
- MainVm_LuaManual_one: fixed: {1} is a list of luaNeedsManual.Count names, so "— Lua-мод … его" broke at 21; now a list label "Lua-моды для UE4SS: {1}" and "положите файлы" (rule 4).
- MainVm_SetAside_one: fixed: "до его обновления. Включить его" pointed at the counted mod (done can be 21); now "до выхода обновления. Снова включить можно" (rule 4).
- Main_BatchAdded_one: fixed: "для нее" pointed at the counted game (BatchApproved.Count can be 21); now "откройте игру и выберите «Еще» → …" (rule 4).
- Main_PutBackSavesHeldMods_one: ok: "Ее" refers to "эта игра", not the counted file.
- Main_PutBackSavesHeldSaves_one: ok: "Ее" refers to "эта игра", not the counted file.
- Saves_ModsNotInstalled_one: fixed: "этот мод" pointed at the counted mod (missing.Count); now "пока вы не добавите недостающее". "его части" refers to сохранение, ok (rule 4).
- Tools_RemoveBody_one: ok: "он"/"его" refer to {1} (the tool); "{0} файл, добавленный" agrees at 21.
- UpdatesView_EmptyUnchecked_one: ok: "ее" refers to the game you open ("откройте игру"), matching the English "open one … include it".
- DirectInject_DisableFailedStranded_one: fixed: "он хранится … показан как выключенный" agreed with {3}, a list of stranded.Count names; now "хранение — в {4}, состояние — «выключено»" (rule 4).
- DirectInject_EnableFailedStranded_one: fixed: "он остался" agreed with {3}, a list of stranded.Count names; now "сейчас — в папке игры" (rule 4).
- DirectInject_TakenInGameFolder_one: ok: "ее" refers to "эту копию"; "{2} уже есть" is count-neutral.
- Identify_DroppedNameMatches_one: fixed: "этот мод" pointed at the counted matches' mod (n can be 21); now "мод уже получил название" (rule 4).
- LibraryCheck_MovedData_one: ok: "нее/ней" refer to the game, not the counted file.
- ModListing_LibraryInUse_one: ok: "ней/ее" refer to the library {1}; "загрузка прекратится" is count-neutral; "{0} включенный мод нуждается" agrees at 21.
- ModUninstall_HeldTrees_one: ok: "ее" refers to "часть"; no pronoun for a counted noun.
- Palworld_NameTooLong_one: ok: "{0} байт" is correct at 1 and 21; no pronoun. Concern only: "не более {1} байт" reads wrong when {1} ends in 2-4 (all forms share it, so left for the family).
- SafeClear_FilesStayed_one: fixed: "он остался" pointed at the counted file; now "{0} файл … остался на месте (переместить не удалось)" (rule 4).
- Scanner_DisableFailedStuckBothManyExtras_one: fixed: "{4} хранится" agreed singular with {4}, a list of stranded.Count names; now "{4} — на хранении в {5}". "{6} хранятся" unchanged (rule 4).
- Scanner_DisableFailedStuckBothOneExtra_one: fixed: same "{4} хранится" defect; "{6} хранится" kept, since {6} is one extra by construction (strandedExtras.Count == 1) (rule 4).
- Scanner_DisableFailedStuckExtra_one: fixed: "{4} хранится" agreed singular with {4}, a list of strandedExtras.Count names; now "{4} — на хранении в {5}" (rule 4).
- Shape_AllDisabled_one: fixed: "он выключен … включить его, его файлы" pointed at the counted mod (modCount can be 21); now "выключен и отложен … при включении файлы мода вернутся" (rule 4).
- Sheet_Moved_Body_one: fixed: "он вернется" pointed at the counted file (RemainderMoved can be 21); now "Восстановление вернет перемещенное на место" (rule 4).
- Sheet_TurnedOff_CopiedAll_one: fixed: singular "Копия" for inData mods (can be 21); now "Это также скопировано в вашу точку возврата" (rule 4).

### outside activation, 2026-12-29

Pass 1 (Opus fix): 2 items changed.

- DesktopIconsIntro.Text: «626 показывается, только когда нужен вам» reversed the English ("when it needs you", not "when you need it"); now «626 появляется, только когда вы ему нужны.» (rules 1, 4)
- MainVm_GameRunningNothingMoved: «{0} запущена» guessed the gender of {0}, the game name; now «Игра «{0}» запущена. Ничего не изменилось. Закройте игру и повторите попытку.», as LibraryCheck_GameRunning has it (rules 5, 6)
Confirmed: DesktopIcons_Made forms agree at 1/21 (Создан … ярлык), 2-4/22 (Создано … ярлыка), 5-20/0 (Создано … ярлыков); both file-name labels keep {0} first, are short and hold no illegal character; «с модами» and «ванилла» follow the glossary; «меню запуска» kept: no control is labelled "Launch" in either table (the split button reads «Играть …»), so the English names it by description and the Russian does the same. Minor, not changed: DesktopIconsVanilla.Content is 1.8 times the English on a checkbox, for L7 (rule 2).
Pass 2 (English revised, Activation_UnknownGame re-translated and Opus-reviewed): Этот ярлык указывает на игру, которой 626 больше не управляет. Откройте игру в 626 и создайте новый ярлык в меню кнопки «Играть».
Pass 3 (final review fix, 2 keys added, translated and Opus-reviewed): 0 items changed. MainVm_GameChangedNothingMoved names {0} as «игра «{0}»», as MainVm_GameRunningNothingMoved does, so no gender is guessed; 626 stays masculine («задал»), as in Activation_UnreadableLink («не смог»). Activation_FinishWhatIsOpen keeps «ярлык» and «ничего не изменил».
