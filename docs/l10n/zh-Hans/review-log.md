# zh-Hans review log

## Glossary

Address form: no pronoun where the sentence reads well without one, otherwise `你`, never `您`, per `voice.md`. Each term below is used the same way in every Simplified Chinese sentence.

| Term | Simplified Chinese | Reason |
|---|---|---|
| Safe Clear | 安全移出模组 | Says what it does: every mod moves out of the game, safely. Avoids 清除/清空, which read as deleting, and 卸载, which this app uses for Uninstall (a real delete). 移出 means "move out", which is what happens. |
| Patch Day | 补丁日 | 补丁 is the normal Chinese gaming word for a patch; the phrase reads as a feature name. |
| restore point | 回退点 | Not 还原点: Chinese Windows uses that for System Restore, and reusing it would suggest 626 makes a Windows restore point. 回退 means "go back to". |
| load order | 加载顺序 | The established term in Chinese Bethesda modding communities. |
| library check | 游戏库检查 | 库/游戏库 is what Chinese Steam and Xbox call a game library. |
| loadout | 模组组合 | A saved set of mods. 配置 alone would collide with settings and the Setup dialog. |
| mod | 模组 | The standard Mainland term. Never MOD in a sentence, so the product nouns stay the only Latin words. |
| loader | 加载器 | What Chinese modders say (MOD加载器, 脚本加载器). |
| plugin | 插件 | Standard, and what Chinese Bethesda modders call .esp/.esm files. |
| framework | 框架 | Standard term for UE4SS, BepInEx and the like. |
| game folder | 游戏文件夹 | Matches the Windows Explorer word 文件夹. |
| holding folder | 暂存文件夹 | Where 626 keeps turned-off mods. 暂存 means "kept for now" and does not suggest deletion. Avoid 回收站 (the Recycle Bin) and 剪贴板 (the clipboard). |
| ban risk | 封号风险 | 封号 is the everyday Chinese gamer word for an account ban; short enough for the chip. |
| vanilla | 原版 | What Chinese modding communities call the unmodded game. |
| modded | 带模组 | Natural ("带模组启动", play with mods). |

## Surfaces

Route: opus. 2,201 fields (App 1,450 = 1,369 plain plus 81 `_other`; Core 751 = 658 plain plus 93 `_other`). Chinese has one plural form, so each family is a single `_other` sentence that must read right for every count, 1 included. Sonnet translated chunks 01 to 15; Opus translated chunk 16, the safety-critical Core set. An Opus fix pass edited every chunk (log below), then an independent Opus reviewer wrote verdicts, applied with `apply --write`. The cross-chunk sweeps ran before the verdicts, so no final round was needed: the export after apply wrote 0 fields.

| Chunk | Catalog | Translator | Pass 1 changes | Pass 1 lines tagged rule 1 | Verdicts (approve + revise) |
|---|---|---|---|---|---|
| 01 | app | Sonnet | 6 | 3 | 146 + 4 |
| 02 | app | Sonnet | 8 | 0 | 150 + 0 |
| 03 | app | Sonnet | 14 | 1 | 150 + 0 |
| 04 | app | Sonnet | 22 | 3 | 150 + 0 |
| 05 | app | Sonnet | 11 | 1 | 150 + 0 |
| 06 | app | Sonnet | 5 | 0 | 147 + 3 |
| 07 | app | Sonnet | 8 | 1 | 148 + 2 |
| 08 | app | Sonnet | 16 | 2 | 149 + 1 |
| 09 | app | Sonnet | 14 | 8 | 149 + 1 |
| 10 | app | Sonnet | 17 | 4 | 100 + 0 |
| 11 | core | Sonnet | 21 | 2 | 150 + 0 |
| 12 | core | Sonnet | 14 | 1 | 150 + 0 |
| 13 | core | Sonnet | 25 | 4 | 150 + 0 |
| 14 | core | Sonnet | 47 | 2 | 150 + 0 |
| 15 | core | Sonnet | 10 | 0 | 88 + 0 |
| 16 | core | Opus | 4 | 3 | 63 + 0 |

The verdict reviewers found 0 blockers; their 11 revisions are minor consistency fixes (设置 to 配置 for "Set up", 机器/设备 to 电脑, 统计 to 数据).

Cross-chunk rulings: Remove that deletes files = 删除, never 移除 (移除 only takes an item off a list); restore = 还原, 恢复 only for a game save; multiplayer = 多人, 联机 only for online play and 联机合作 for co-op; menu and Settings paths keep the English arrow →, quoted; Set up = 配置 (设置 is the Settings window); profile = 方案; readme = 自述文件; machine = 电脑; STR/VIG stay Latin; "Find existing mods" names the real item 识别我的模组…. Controller fixes: StateStrip_MpRiskLabel 联机风险 to 多人风险; StateStrip_MissingMasterTurnedOff and WillTurnOff carried a duplicated `{1}` from pass 1 and were rephrased (需要的 {1}) to pass the token fence.

### Chunk 01 (AddGame*, AddMods*, AgentTool_*, Ai*, Apply*, Archive*, Auto*, Backdrop*, Batch*, Character*, Discovery*, Framework*, GameDef_*, Game*)

Pass 1 (Opus fix): 6 items changed.
- AgentTool_CmdCannotStart: ambiguous parse ("folder named that way" read as the program's folder clause); reworded to 从这样命名的文件夹中启动程序 (rule 5)
- AgentTool_LauncherUnwritable: bare 它 unclear (626 vs path); named 626 (rule 5)
- AgentTool_Removed: 它仍会列出 read as the agent tool listing, not Claude; stilted 你于; now Claude 仍会列出 {0}，直到你在 Claude 中将其移除 (rule 1/5)
- AgentTool_RemovedOneHeld: same Claude-lists fix as AgentTool_Removed (rule 1/5)
- ArchiveIncludeHistoryCheck tooltip: "by far" dropped from "largest part by far" (rule 1/4)
- AutoCheckModUpdatesCheck tooltip: quoted 刷新 Nexus 统计 as a label no control carries; chunk 07 (RefreshButton) says 刷新 Nexus 数据; unquoted and aligned (rule 3/6)

### Chunk 02 (GameSetup, GameStateStrip, GroupMode, HintBar, Home, IdentifyReview, IniEditor, InstallTool, IntBox, KeepCount, KeepNexus, LaunchSplit, LaunchVerify, Leftovers, Library*)
Pass 1 (Opus fix): 8 items changed.
- GameSetup_LocationAdded: 并非声明 misread "not declared"; now 未声明, matching GameSetup_NoneDeclared (rule 4)
- GameSetup_LocationAddedMissing: same 并非声明 fix (rule 4)
- GameSetup_ModPathLabelMany: bare measure word 有 {0} 个 with no noun; added 模组文件夹 (rule 5)
- GameSetup_MoveData_other: {1} source moved out of the count parenthetical into 从 {1} 移动 (rule 5)
- LibraryCheck_CannotMoveHere: “配置” quoted the dialog title as if a control; English names "Game setup", now 游戏配置 as chunk 16 (rule 6)
- LibraryCheck_NewFolderGone: word order 在 {1} 已找不到 unnatural; now 已无法在 {1} 找到 (rule 5)
- LibraryPlayUnmanaged tooltip: 通过其商店 calque; now 通过游戏所属的商店 (rule 5)
- LeftoversEmptyText.Text: 剩余 drifted from the decided 遗留 (Folders left behind) (rule 6)

### Chunk 03 (Library_*, Loadout*, Main*, MainVm_*)

Pass 1 (Opus fix): 14 items changed.
- Library_PlayName: "开始游戏 {0}" read as a broken phrase; now "开始游戏：{0}" (rule 5)
- Library_TierCuratedTip: "engine profile" as 配置文件 (a file) is a calque; 引擎配置 (rule 5)
- Library_TierNexusTip: same term as TierCuratedTip (rule 6)
- MainActiveVariantChip HelpText: "family" as 同系列; decided term is 变体组, now 同组中的另一个变体 (rule 6)
- MainActiveVariantOf ToolTip: same fix (rule 6)
- MainLoaderChip HelpText: setup as 环境; decided 配置, and on/off as 停用/启用 (rule 6)
- MainTheModLoader ToolTip: same fix (rule 6)
- MainMatchToA.Text: decided label is 匹配到模组, dropped 某个 (rule 6)
- MainPointTheLauncher ToolTip: trailing English-order condition; condition moved first (rule 5)
- MainRemovedFromNexus.Text: 已从 Nexus 移除 read as 626 removing it; now 已从 Nexus 下架 (rule 1)
- MainVm_BackToSetup: "你 {0} 的配置" ({0} is a date) unnatural; now "{0} 时的配置" (rule 5)
- MainVm_DetailsRateLimited: "对我们限流" pronoun and English order; reworded (rule 5)
- MainVm_DetailsStopped: "在 {1} 个中的 {0} 个之后" calque; reworded (rule 5)
- MainVm_LauncherMissing: "安装到游戏旁边" calque; now 游戏所在的文件夹 (rule 5)

### Chunk 04 (MainVm_M* to MainVm_V*, MainWhatDoThe, Main_A* to Main_ChipBothExplain)
Pass 1 (Opus fix): 22 items changed.
- MainVm_ModsBack, MainVm_ModsBackNothingLaunched: dropped needless 你的 (voice)
- MainVm_MpWarning_other: "不适合" softened "may not be co-op-safe"; now 可能不安全 (rule 1)
- MainVm_NexusConnectFirst, MainVm_NexusNotConnected: path quoted with English arrow, stray space before 设置, dropped 你的 (rule 3/5)
- MainVm_NoIdentifiedToRefresh: backfill used 补全, decided term is 回填 (rule 6)
- MainVm_NoModsYet: set up = 配置, avoids reading as Settings 设置 (rule 6)
- MainVm_NoMpSpSet, MainVm_SecMultiplayer, MainVm_SecWorksInMpSp, Main_ChipBothExplain, Main_AntiCheatOnline: MP/multiplayer = 多人, not 联机 (rule 6)
- MainVm_PartialBack_other: {3} is a list of mod names, not a count; {2} is a date, "你的 {2} 配置" misread (rule 4)
- MainVm_ReorderHint: "Apply" names the Apply order button, 应用顺序 (rule 3)
- MainVm_SaveCopied: "untouched" now 未被改动 (rule 1)
- MainVm_SaveCopyFailed: dropped "of the folder" from the snapshot claim (rule 1)
- MainVm_SetAsideRefused: {1} is a list of names, not a count; {0} is a mod count (rule 4)
- MainVm_SetAside_other: casual 等它们更新后再说 and 你 removed; "until they are updated" kept (rule 5)
- MainVm_ToolSnapshotting: 正在启动 {0} 之前 read as "launching now" (rule 4)
- Main_AnotherTool: 另一款工具 to 其他工具 (rule 5)
- Main_AntiCheatOffline: Play label quoted, “开始游戏” (rule 3)
- Main_BatchAdded_other: "Find existing mods" names the More menu item 识别我的模组… per controller ruling; path quoted (rule 3)

### Chunk 05 (Main_Chip* to ManualMatchApply)
Pass 1 (Opus fix): 11 items changed.
- Main_ChipLevelExplain: "family" was 系列; decided 变体组 (Main_UninstallFamilyTitle) (rule 6)
- Main_ChipMpExplain: "loadout" dropped the glossary term 模组组合 (rule 6)
- Main_ChipSpExplain: same, 模组组合 (rule 6)
- Main_ChipMpUnknownExplain: 徽标 means logo; badge = 徽章 (rule 5)
- Main_ChipPluginExplain: "loose" now the decided 松散 (rule 6)
- Main_ChipReadme: chip label matches MainReadmeLabel 自述 (rule 6)
- Main_ChipUninstallExplain: files are deleted, so 删除, not 移除 (rule 1)
- Main_SteamOptionsHow: Steam's Chinese Properties tab is 通用, not 常规 (rule 3)
- Main_UninstallFamilyBody_other: 全部 {0} 个 read wrong for count 1; reworded (rule 4)
- Main_EnableModsOn: 在 {0} 上启用 calque; 要为 {0} 启用模组吗？ (rule 5)
- Main_DownloadsFolderTitle: 也检查一个 calque; 还要检查下载文件夹吗？ (rule 5)

### Chunk 06 (ManualMatch, Menu*, Mod*, ModRow_*, NewTheme*, Nexus*)

Pass 1 (Opus fix): 5 items changed.
- ModRow_Endorsements: 个认可 is the wrong measure word for endorsements; now 次认可 (rule 5)
- ModRow_NoReadme: readme was 说明文件; chunks 03 and 05 use 自述文件 for the same control (rule 6)
- ModRow_ReadmeName: same readme term fix, 自述文件 (rule 6)
- NewTheme_PromptCopied: 把 JSON 带回这里 was a calque; now 把返回的 JSON 粘贴回这里 (rule 5)
- NexusModDetailEndorseToggle tooltip: 在你的 Nexus 账号上认可 was a calque; now 用你的 Nexus 账号认可 (rule 5)

Concern, not changed: NexusCatalogView_Updated keeps {0:MMM d, yyyy}; under zh-CN it renders as "12月 15, 2026". Fence 4 needs the token unchanged, so a fix belongs in the English or the code.

### Chunk 07 (NexusModDetail, NexusOAuth, Nexus*, Open*, PatchDay*, PluginFeed, Profiles, SafeClear*, SaveOffer*, SaveWriteRisk, Saves*)
Pass 1 (Opus fix): 8 items changed.
- PatchDayNotNow.Content: "Not now" was 暂不; decided label is 以后再说 (rule 6)
- PatchDayNotNow.AutomationProperties.Name: same, 以后再说 (rule 6)
- SafeClearYourModsAre.Text: "you can return to" read as a step between archive and reset; reordered so the restore point is what you return to (rule 1)
- SaveBundleImportButton tooltip: restoring a game save is 恢复, not 还原 (rule 6, controller ruling)
- SaveOffer_DetailMany: missing space between {1} and 会 (decided spacing)
- SaveOffer_DetailOne: missing space between {1} and 会 (decided spacing)
- RefreshButton tooltip: "Nexus stats" is 刷新 Nexus 统计 as named in AutoCheckModUpdatesCheck, not Nexus 数据 (rule 6)
- PluginsTxt_Redirected: 落到了 is unnatural; 写入了 (rule 5)

### Chunk 08 (SavesDialog, Saves_*, Settings* part)
Pass 1 (Opus fix): 16 items changed.
- SavesEdit tooltip: runes 符文, decided label is 卢恩 (rule 6)
- Saves_CharacterDetail_other: 个符文 to 卢恩, matches RunesBox.Header (rule 6)
- Saves_BudgetOver_other: calque 对存档来说太长 (rule 5)
- Saves_DeleteConfirmBody: "only copy the launcher keeps" reworded to say snapshot is the only copy (rule 1)
- Saves_DuplicateBlurb: 误删存档 narrowed "delete the wrong thing"; now 删错东西 (rule 1)
- Saves_EditorCredit: path used >, English uses → (rule 3)
- Saves_EmptySaveFolder: stray 一个 inside the composed sentence (rule 5)
- Saves_GameHoldsWorld: 持有 unnatural (rule 5)
- Saves_ModsAllInstalled / Saves_ModsBuiltWith: "Built with" read as 使用了, now 制作时使用了 (rule 4)
- Saves_ModsNotInstalled_other: {0} is a count, text read it as a name; measure word added (rule 4)
- Saves_NameLength: 编辑没有被应用 passive calque (rule 5)
- Saves_OfferAgain: missing condition 如果 (rule 4)
- Saves_SaveOfferDismissed: invented quoted label “不再询问” (rule 3)
- Saves_Unlabeled: 未命名 means unnamed, it is a snapshot label (rule 4)
- SettingsAgentToolSetUp.Content: 设置 collides with Settings; Set up = 配置 (rule 6)

### Chunk 09 (Settings*, Setup*, SnapshotLabelBox*)
Pass 1 (Opus fix): 14 items changed.
- SettingsLeftoverRemove.Content: 移除 for a permanent delete; controller ruling is 删除 (rule 1)
- Settings_LeftoverRemoveButton: 移除 -> 删除, same ruling (rule 1)
- Settings_LeftoverBusyRemoving: 移除 -> 删除 (rule 1, rule 6)
- Settings_LeftoverRemoveFailed: 移除 -> 删除 (rule 1, rule 6)
- Settings_LeftoverRemoveHead: 移除 -> 删除 (rule 1)
- Settings_LeftoverRemovePermanently: 永久移除 -> 永久删除 (rule 1)
- Settings_LeftoverRemoved: 移除 -> 删除 (rule 1, rule 6)
- Settings_LeftoverRemoving: 移除 -> 删除 (rule 1, rule 6)
- Settings_RemoveFolderAutomationName: 移除 -> 删除, matches the button (rule 6)
- Settings_LeftoverNotLeftOver: "nothing was removed" now 没有删除任何内容 (rule 6)
- SettingsLeftoversIntro.Text: profiles = 方案, not 配置文件; dropped the calque 你在这里已不再拥有 (rule 6, rule 5)
- Settings_LeftoverDeletes_other: profiles = 方案 (rule 6)
- Settings_ArchiveFileType: profile = 方案 (626 方案归档) (rule 6)
- Settings_ArchiveBackedUp_other: Latin hyphen as separator -> full-width colon (rule 5)

### Chunk 10 (SnapshotList..WorldList: Steam*, Theme*, ToolConfigure*, Tools*, TrayIcon_*, UpdateMods*, Updates*, VortexTakeover*)
Pass 1 (Opus fix): 17 items changed.
- StrBox.Header: 力量 against the controller ruling, STR stays Latin (rule 6)
- VigBox.Header: 生命力 against the controller ruling, VIG stays Latin (rule 6)
- Tools_RemoveIt: 移除 for an action that deletes files, now 删除 per controller ruling (rule 1)
- Tools_RemoveTitle: 移除 -> 删除, matches its button (rule 1/6)
- ToolsRemoveThisFramework tooltip: 移除 -> 删除, same action (rule 1/6)
- Tools_RemoveBody_other: removes the files = 删除; "anything it replaced" was narrowed to 文件, now 所有内容 (rule 1)
- ToolsCatalogMetadataOnly.Text: 随附 unnatural for "bundled", now 捆绑; dash kept (rule 5)
- UpdatesBackButton tooltip: dropped needless 你 (voice)
- UpdatesView_EmptyUnchecked_other: 纳入 is reserved for Adopt, now 计入; "打开其中一款" reads wrong at 1, now 打开游戏 (rule 6, plural)
- UpdatesView_Unchecked_other: 打开其中一款 reads wrong at 1, now 打开游戏 (plural)
- UpdatesView_InstalledEquivalent: 更新的文件 ambiguous (updated vs newer), now 较新的文件 (rule 5)
- UpdatesView_InstalledNewer: same, 较新的文件 (rule 5)
- UpdatesView_NexusFlag: same, 较新的文件 (rule 5)
- UpdatesView_InstalledListed: 列出 {1} calque, now 显示 {1} (rule 5)
- VortexTakeover_Body: 曾部署的文件夹 misread as "folder Vortex deployed", now 曾用于部署的文件夹 (rule 4)
- VortexTakeoverTakeOverFolder AutomationName: 管理着 awkward, now 此文件夹由 Vortex 管理 (rule 5)
- VortexTakeoverVortexManagesThis.Text: same as above (rule 5/6)

### Chunk 11 (Adoption, AntiCheat, ArchiveReader, BepInEx, Bnd4, BrokenMods, BulkSnapshot, CoreText, CurseForge, Cyberpunk, DamagedFiles, DataDirMove*, Detail, DirectInject, DropRouter, EditedGameFile, EldenRing, Engine*, ErrorRemedy, Framework*, GameDefinition)
Pass 1 (Opus fix): 21 items changed.
- FrameworkDeps_Note_EldenModLoader: "Seamless Co-op and ReShade do" (bring their own proxy) read as "they need it"; reversed meaning (rule 1/4)
- DamagedFiles_SetAside: "set it aside as" rendered 另存为 (save a copy), and "It starts fresh" given the program as subject (rule 1)
- DirectInject_NotHoldingEntry: args misread ({1} is the entry held for {0}) (rule 4)
- DirectInject_DisableFailedStranded_other: held = 暂存, not 保存 (rule 6)
- DirectInject_EarlierCopyHeld: ungrammatical 已经处于停用并被暂存 (rule 5)
- DirectInject_NoOriginalForVersion: tangled word order around {0} (rule 5)
- DirectInject_OriginalCantReturn: 游戏原版的 reads as "vanilla"; now 游戏原有的 (rule 6)
- EldenRing_VerifyReReadFailed: calque 没有干净地写入 (rule 5)
- Engine_UncopyableName: said "only Windows can access it"; English means Windows reaches it only by exact path (rule 4)
- BulkSnapshot_Saved: restoring a setup is 还原 per controller ruling; dropped 你 (rule 6)
- Engine_Reason_CopyDamaged, Engine_Reason_CopyMissing, Engine_Reason_CouldntPutBack, Engine_Reason_PathOutsideDataFolder, Engine_Reason_PluginsTxtNoAdd, Engine_Reason_SomeFilesDidntComeBack, Engine_Replay_ChecksumMismatch, Engine_Replay_EscapesGameFolder, Engine_Replay_FrameworkEscapesRoot, Engine_Replay_FrameworkVerifyFailed, Engine_Replay_VerifyFailed: restore-point restore 恢复 to 还原, per controller ruling (rule 6)

### Chunk 12 (GameDefinition_ to ModTrees_, core)
Pass 1 (Opus fix): 14 items changed.
- ModToggle_GameFileInTheWay: "remove it by hand" (deleting the held copy) was 移除; now 删除 per the controller ruling (rule 1, 6)
- KnownGood_RemovedCantReturn_other: 它们 read wrong for count 1; now 其 (plural rule)
- ModListing_LibraryInUse_other: 这些模组全部 read wrong for count 1; now 上述模组都 (plural rule)
- ModList_NoGame: 注册 for a game in 626's list; now 添加, matching MainVm_NoGameAdd (rule 6)
- ModListing_LibraryInUseSingle / _LibraryInUse_other / _LibraryUnknown: "有一次不带模组游玩" unnatural for "for a session"; now 如果想某次不带模组游玩 (rule 5)
- KnownGood_GameUpdated / KnownGood_Removed: clauses joined into KnownGood_Since mixed 已/了; now 游戏更新了, 移除了 {0}, parallel with 停用了 (rule 5)
- Identify_FilesNotMoved: passive 被 calque; now 没有移动你的文件。 (rule 5)
- Identify_Downloads_Capped_other: "指向更小的文件夹" and dangling 其余的; now 指定一个更小的文件夹，以检查其余压缩包 (rule 5)
- LibraryCheck_MovedFix: bare 指向 {0}; now 将它指向 {0} (rule 5)
- MissingGameFile_BackAlready: 已经回来了 colloquial; now 已经回到原位 (rule 5)
- MissingGameFile_PutBack: 之后启用它的方式照常 awkward; now 之后照常可以启用它 (rule 5)
- LaunchOptions_Ac8_Detail: 带着反作弊启动 calque; now 启动游戏（启用反作弊） (rule 5)

### Chunk 13 (ModTrees, ModUninstall, NameSearch, OffBoarding, Overlay, Palworld, PatchDay, PendingRestore, PersonalData, PluginOrder, PluginsTxt, ProfileReport, ProfileRestore, ProxyLoader, RegistrationChange, RegistrationRepair, RegistryStore, Remainder)
Pass 1 (Opus fix): 25 items changed.
- ModTrees_OwnedAll_other: 这些文件夹 wrong for count 1; now 相关文件夹 (rule 4)
- ModTrees_OwnedSome_other: same plural fix (rule 4)
- ModUninstall_HeldFiles_other: 为它们 wrong for count 1; now 所卸载模组 (rule 4)
- ModUninstall_HeldTrees_other: same plural fix (rule 4)
- ModUninstall_HeldUnreadable_other: same plural fix (rule 4)
- ModUninstall_Left_other: 为它们 / 这些文件夹 wrong for count 1; 为其 / 相应文件夹 (rule 4)
- ModUninstall_LooseFiles: 手动移除 reads as list removal (decided 移除); now 手动移走 (rule 6)
- NameSearch_Stopped: awkward word order (rule 5)
- OffBoarding_WhatHappened_Tail: heading quote did not match Sheet_StillInPlace_Heading 仍留在原处 (rule 3)
- OffBoarding_WhatHappened_Unknown_other: still in place term aligned to 仍留在原处 (rule 6)
- Palworld_NoNameFound: comma made "nothing was written" read as Palworld's act; split sentence (rule 1)
- PersonalData_SteamAccountId: machine = 这台电脑/电脑 across chunks, not 设备 (rule 6)
- PluginOrder_GroupRefusal: "above" rendered 之前; now 上方 (rule 4)
- PluginOrder_MasterRefusal: same (rule 4)
- ProfileReport_AllHere: unnatural 它们你都已经有了 (rule 5)
- ProfileReport_NoneHere: machine term 这台电脑 (rule 6)
- ProfileRestore_Relocated_other: machine term 这台电脑 (rule 6)
- RegistrationChange_GameRootNote: Re-detect quote now names the menu label 重新检测启动器和框架 (rule 3)
- RegistrationChange_IdCannotChange: profiles = 方案 not 配置文件; registered = 登记 (rule 6)
- RegistrationRepair_Clobbered_MovedSourceRemains: old folder is deleted, so 删除 not 移除 (rule 1)
- RegistrationRepair_SaveFailedSourceSurvived: remove = delete, 删除 (rule 1)
- RegistrationRepair_SavedOldFolderRemains: same, 删除 (rule 1)
- Remainder_CantTellFolderAny: still in place = 仍留在原处 (rule 6)
- Remainder_CantTellFolder_other: same (rule 6)
- Remainder_ChangedWhileMoving: left in place = 留在了原处 (rule 6)

### Chunk 14 (Remainder_, SafeExtract_, SafeMove_, SaveBundle_, SaveModFlow_, SaveModInstaller_, SaveWrite_, Saves_, Scanner_, Sentence_, Shape_, Sheet_)
Pass 1 (Opus fix): 47 items changed.
- Remainder_SystemFolder_* and Remainder_LeftAlone_SystemFolder_* (20 keys): removed the trailing 。; the English fragments are spliced, and their siblings have no period (rule 6)
- Remainder_DriveNoFolder: "当前所在的任意文件夹" misread "whatever folder is current" (rule 5)
- Remainder_Reason_KeptForBanRisk: 恢复 -> 还原 for a restore point (rule 6)
- Remainder_Reason_NotModFolder: "now" was moved onto "was left"; it belongs to "626 knows" (rule 4)
- Remainder_UnprovenGameFile: "模组副本" read as a copy of a mod; the English means a modded copy of the game file (rule 1)
- SaveModFlow_AlreadyInstalled: a stray 先 on "Reset it" (rule 4)
- SaveModFlow_AlreadyPresentNotOurs: named 626 as the subject of "won't write over it" (rule 5)
- SaveModInstaller_MultipleProfiles, _NoSaveProfile: 存档配置 -> 存档档案; 配置 is reserved for Setup (rule 6)
- Saves_SnapshotOfAncestor: "多解压一层" was unclear for "unpack it one level too deep" (rule 5)
- Scanner_DisableFailedStranded/StuckBothManyExtras/StuckBothOneExtra/StuckExtra_other, Scanner_EarlierCopyHeld, Scanner_LegacyCopyHeld, Scanner_EarlierTreeCopyHeld: held 保存 -> 暂存 (rule 6)
- Scanner_EarlierCopyHeld, Scanner_LegacyCopyHeld, Scanner_EarlierTreeCopyHeld, Scanner_EnableFilesRemain: a hand "remove" of files is 删除, not 移除 (the decided table says 移除 deletes nothing) (rule 1)
- Scanner_EnableTreeFileInTheWay: the clause order was garbled (rule 5)
- Scanner_HoldingFolderShadowed: "626 holds for {2}" now says 626 holds {2} there (rule 4)
- Shape_AllDisabled_other: "held aside" 存放 -> 暂存, switched off -> 停用 (rule 6)
- Shape_Drift_LooseRoot_other, Sheet_Moved_Body_other: loose 散放 -> 松散 (rule 6)
- Shape_MissingDeclaredCorrected: the sentence was left unfinished (rule 5)
- Sheet_Group_LeftAlone: unnatural doubled wording (rule 5)
- Sheet_Group_TurnedOff, Sheet_Moved_Body_other, Sheet_Restore_Heading: 恢复 -> 还原 for a restore point or setup (rule 6)
- Sheet_Restore_How: 还原之前的配置 (setup ruling), path 设置 → 回退点 as in chunk 16 (rules 3, 6); the label stays faithful to the English and is not mapped to a real control

### Chunk 15 (Sheet_, Size_, StaleLoader_, StateStrip_, Themes_, ToolRegistry_, Transport_, TreeHolding_, Ue4ss*, Vanilla*)
Pass 1 (Opus fix): 10 items changed.
- Sheet_TurnedOff_CopiedAll_other: restore verb 恢复, decided term is 还原; "each of them" phrased to read right for 1 (rule 6)
- Sheet_TurnedOff_CopiedNone: 恢复 -> 还原; "直到恢复" word order unnatural (rules 6, 5)
- Sheet_TurnedOff_CopiedSome: 恢复 -> 还原 (rule 6)
- Sheet_TurnedOff_InData: "held" was 存放, decided term is 暂存 (rule 6)
- Sheet_TurnedOff_Restoring_other: 恢复 -> 还原; 只会 dropped "exactly those" (all of them, no others) (rules 6, 4)
- StateStrip_LaunchOptionDetail: "任何模组才会加载" ungrammatical; now 否则任何模组都不会加载 (rule 5)
- StateStrip_MissingMasterTurnedOff: 它 ambiguous between {0} and {1}; names {1} (rule 4)
- StateStrip_MissingMasterWillTurnOff: same ambiguity as above (rule 4)
- Ue4ss_Desc_BpModLoader: Blueprint / 蓝图 mixed in one string; Blueprint kept for both (rule 6)
- Ue4ssLua_ArchiveMissing: 压缩包缺失 calque; now 找不到压缩包 (rule 5)

### Chunk 16 (BaseGameFiles_, LibraryCheck_UndoMovedRefused, LoadOrder_, RestorePoint_, SafeClear_)
Pass 1 (Opus fix): 4 items changed.
- BaseGameFiles_RemoveRefused: 移除 means "off 626's list only", but this is the uninstall refusal (ModUninstall, Scanner remove: true), which deletes files; now 删除 (rule 1).
- RestorePoint_ArchiveDirPopulated: 存档文件夹 is the decided word for a game save folder; the restore point's archive folder is now 归档文件夹 (rule 6, wrong meaning).
- RestorePoint_Prune_Removed_other: pruning deletes the undo snapshots (TryDeleteUnsealedFirst); 已移除 -> 已删除 (rule 1).
- RestorePoint_Prune_Stuck_other: same deletion; 无法完全移除 -> 无法完全删除 (rule 1).

### outside activation, 2026-12-29
Pass 1 (Opus fix): 0 items changed.
Pass 2 (English revised, Activation_UnknownGame re-translated and Opus-reviewed): 这个图标指向的游戏已不在 626 的管理之下。请在 626 中打开该游戏，然后从它的“开始游戏”按钮上的菜单制作新图标。
Pass 3 (final review fix, 2 keys added, translated and Opus-reviewed): 0 items changed. Both keep 图标 and 未做任何更改 as Activation_UnreadableLink and MainVm_GameRunningNothingMoved have them, use no pronoun, and keep both {0} in MainVm_GameChangedNothingMoved.
