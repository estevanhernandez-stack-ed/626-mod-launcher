# The surface table for scripts/walk-surface-text.ps1. One entry per XAML file under src/ModManager.App.
#
# Kind says how the walk reaches the surface from a launched app, and every kind presses at most one control:
#   settings : SettingsButton opens the Settings dialog; the walk reads it, then presses Close.
#   dialog   : Opener (an AutomationId) opens a ContentDialog whose title matches TitleLike; Close presses CloseName.
#   overlay  : Opener opens an in-window view; Ready is its anchor; CloseId (its Back button) closes it.
#   window   : nothing is pressed. The surface is on screen as the app stands; Ready must be present. The walk reads
#              the whole app window, so a surface's before and after compare as a whole window.
#   none     : cannot be opened read-only. Reason says why. The walk refuses it and exits 2.
#   shell    : not a surface (no UI of its own). Reason says why. Refused, exit 2.
# Needs says what the app must already show (library, or game-view: a game's mod view, since Profiles opens only for an
# active game). The walk does not check it; a missing Opener, Ready or dialog is a failure, never a guess.
#
# Two fields only scripts/measure-layout.ps1 reads (the text walk ignores them):
#   LayoutOpen  : on a none entry that opens and closes safely when nothing inside is pressed. Opener is the
#                 AutomationId that opens a ContentDialog; Needs is library or game-view. The harness closes it through
#                 the layout probe's close action (Hide()), with no keystroke. Each one is checked by hand: opening it
#                 writes nothing and starts no picker or network call.
#   LayoutNeeds : where the layout harness measures a window surface, when that differs from Needs.
@{
    'SettingsDialog'  = @{ File = 'SettingsDialog.xaml'; Kind = 'settings'; Needs = 'library' }
    'LibraryView'     = @{ File = 'LibraryView.xaml'; Kind = 'window'; Needs = 'library'; Ready = 'LibrarySearchBox' }
    'UpdatesView'     = @{ File = 'UpdatesView.xaml'; Kind = 'overlay'; Needs = 'library'; Opener = 'LibraryUpdatesEntry'; Ready = 'UpdatesBackButton'; CloseId = 'UpdatesBackButton' }
    'MainWindow'      = @{ File = 'MainWindow.xaml'; Kind = 'window'; Needs = 'library'; Ready = 'SettingsButton'; LayoutNeeds = 'game-view' }
    'ProfilesDialog'  = @{ File = 'ProfilesDialog.xaml'; Kind = 'dialog'; Needs = 'game-view'; Opener = 'ProfilesButton'; TitleLike = 'Profiles*'; CloseName = 'Close' }

    'HintBar'         = @{ File = 'HintBar.xaml'; Kind = 'none'; Reason = 'Shows only while a hint is unseen, and its dismiss button writes hintsSeen to app-settings.json. Its text is walked inside the LibraryView and MainWindow walks whenever a hint is up.' }
    'AddGameDialog'   = @{ File = 'AddGameDialog.xaml'; Kind = 'none'; Reason = 'Opening it starts the add-game flow (a file picker and a registry write on accept); the Steam picker reads the library.'; LayoutOpen = @{ Opener = 'AddGameButton'; Needs = 'library' } }
    'CharacterEditDialog' = @{ File = 'CharacterEditDialog.xaml'; Kind = 'none'; Reason = 'Opens only from a save slot in SavesDialog and exists to write a save edit.' }
    'DiscoveryReviewDialog' = @{ File = 'DiscoveryReviewDialog.xaml'; Kind = 'none'; Reason = 'Opens only after Identify mods finds proposals; its accept writes games and mod metadata.' }
    'FrameworkInstallDialog' = @{ File = 'Frameworks/FrameworkInstallDialog.xaml'; Kind = 'none'; Reason = 'Opens only during a framework intake (a dropped archive), which installs into the game folder.' }
    'FrameworkUnrecognizedNudgeDialog' = @{ File = 'Frameworks/FrameworkUnrecognizedNudgeDialog.xaml'; Kind = 'none'; Reason = 'Opens only during an intake of an unrecognized archive; no way to raise it without dropping a file.' }
    'GameSetupDialog' = @{ File = 'GameSetupDialog.xaml'; Kind = 'none'; Reason = 'Opens from Check setup or a repair; its save rewrites the game entry in games.json.' }
    'IdentifyReviewDialog' = @{ File = 'IdentifyReviewDialog.xaml'; Kind = 'none'; Reason = 'Opens only after the Identify mods sweep; accept writes metadata.' }
    'IniEditorDialog' = @{ File = 'IniEdit/IniEditorDialog.xaml'; Kind = 'none'; Reason = 'Opens from a mod row on a config file; it exists to write the INI.' }
    'LibraryCheckDialog' = @{ File = 'LibraryCheckDialog.xaml'; Kind = 'none'; Reason = 'Check my library writes library-check.json (lastRunUtc) before the dialog opens, and its buttons fix the registry.' }
    'ManualMatchDialog' = @{ File = 'ManualMatchDialog.xaml'; Kind = 'none'; Reason = 'Opens from a mod row context action; accept writes the mod metadata.' }
    'NewThemeDialog'  = @{ File = 'NewThemeDialog.xaml'; Kind = 'none'; Reason = 'Opens from the theme picker; accept writes a theme file.' }
    'NexusCatalogDialog' = @{ File = 'NexusCatalogDialog.xaml'; Kind = 'none'; Reason = 'Opened from the mod toolbar Nexus entry, which reaches the network; its rows install mods.' }
    'NexusCatalogView' = @{ File = 'NexusCatalogView.xaml'; Kind = 'none'; Reason = 'Opened from the mod toolbar Nexus entry, which reaches the network; its cards install mods.' }
    'NexusModDetailDialog' = @{ File = 'NexusModDetailDialog.xaml'; Kind = 'none'; Reason = 'Opens only from a Nexus catalog card, itself not read-only; its buttons download and install.' }
    'PatchDayDialog'  = @{ File = 'PatchDayDialog.xaml'; Kind = 'none'; Reason = 'Opens only when a Patch Day chip fires on a game update; its buttons launch the game or snooze the record.' }
    'SafeClearDialog' = @{ File = 'SafeClearDialog.xaml'; Kind = 'none'; Reason = 'Safe Clear is never opened by a walk: it is a write flow over the game folder (decision D3).' }
    'SaveOfferDialog' = @{ File = 'SaveOfferDialog.xaml'; Kind = 'none'; Reason = 'Opens only at a modded launch when a save-type offer applies; its buttons copy saves and launch the game.' }
    'SavesDialog'     = @{ File = 'SavesDialog.xaml'; Kind = 'none'; Reason = 'Its buttons restore, reset and remove saves, and opening it reads the save tree for the active game.' }
    'ToolConfigureDialog' = @{ File = 'Tools/ToolConfigureDialog.xaml'; Kind = 'none'; Reason = 'Opens from a tool chip in ToolsPanel; it edits the tool configuration on accept.' }
    'ToolsPanel'      = @{ File = 'Tools/ToolsPanel.xaml'; Kind = 'none'; Reason = 'Lives inside Settings only when a tool is detected and its chips run installs and launches; Settings walks cover its static text.' }
    'UpdateModsDialog' = @{ File = 'UpdateModsDialog.xaml'; Kind = 'none'; Reason = 'Opens from the Update mods plan, which is built from a Nexus check; accept downloads and replaces mods.' }
    'VortexTakeoverDialog' = @{ File = 'Vortex/VortexTakeoverDialog.xaml'; Kind = 'none'; Reason = 'Opens only when 626 offers to take over a Vortex-managed game; accept moves the mod files.' }

    'App'             = @{ File = 'App.xaml'; Kind = 'shell'; Reason = 'Application resources and the theme brushes; holds no element a person reads.' }
    'SquaredControls' = @{ File = 'Styles/SquaredControls.xaml'; Kind = 'shell'; Reason = 'A resource dictionary of control styles; holds no surface.' }
}
