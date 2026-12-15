using ModManager.Core.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Services;
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Transport;
using Windows.Storage.Pickers;

namespace ModManager.App;

/// <summary>A snapshot row prepared for display (title + "time · size").</summary>
public sealed record SaveRow(SaveSnapshot Snap, string Title, string Detail, bool Restorable = true)
{
    // Restore writes into the save folder; a game whose saves are not the launcher's to write
    // (SaveWritePolicy) keeps its snapshots but loses the buttons that would put one back.
    public Visibility RestoreVisibility => Restorable ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>One "clone to" choice for a save file: the target type's label + extension.</summary>
public sealed record SaveCloneTarget(string TypeLabel, string Ext);

/// <summary>One world in the saves panel. The folder name is a GUID, so the row leads with the name
/// the GAME has for this world - read straight out of its own save - and puts the identifying facts
/// underneath: when it was last played, how many files, and what it costs on disk. A world with no
/// readable name falls back to the user's label and then to an ordinal.
/// See docs/superpowers/specs/2026-08-19-the-world-name-is-readable-design.md.</summary>
/// <param name="NameBudgetBytes">How many BYTES a rename may occupy, 0 when the save has no name to
/// change. Not characters.</param>
public sealed record SaveWorldRow(string Id, string Title, string Kind, string Detail, string Size,
                                  int BackupCount, int NameBudgetBytes, bool HasOwnSave,
                                  bool CanShare = false)
{
    /// <summary>Share-a-world exists only where the manifest curates this game's world/character
    /// seam. Absent otherwise - a control whose only job is to explain why it does nothing is the
    /// NEEDS ___ chip again. See the transport plan.</summary>
    public Visibility ShareVisibility => CanShare ? Visibility.Visible : Visibility.Collapsed;

    public string ShareAutomationId => $"SaveUnitShare.{Id}"; // not-prose: automation id
    public string ShareAutomationName => Loc.Format("Saves_ShareWorldName", Id);

    public Visibility HasBackupsVisibility => BackupCount > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether a rename can reach the save, or only our own label.</summary>
    public bool CanRenameInGame => NameBudgetBytes > 0;

    /// <summary>
    /// Why a rename cannot reach the save - the two reasons need different sentences.
    ///
    /// <para><b>No save of its own:</b> a world somebody else hosts keeps only LocalData.sav. There has
    /// never been a name in it.</para>
    ///
    /// <para><b>A save we can no longer read the name out of:</b> Palworld re-saved the world and the
    /// codec compressed a padded name into a back-reference. The world still shows the right name
    /// in-game - we just cannot change it from here any more.</para>
    /// </summary>
    public string WhyNotInGame => HasOwnSave
        ? Loc.Get("Saves_WhyNotInGameOwnSave")
        : Loc.Get("Saves_WhyNotInGameHosted");

    // FROZEN IDENTITY, per .claude/rules/automation-ids.md. Bound off the world's folder id, which is
    // the one thing here that never changes - not the title (the user renames it at will) and not the
    // noun. "World" is PALWORLD's word; a game that keeps a folder per save calls it a save, and when
    // this panel serves more than one game that noun has to come from the game. A harness pinned to
    // the Name would go red the day that happens, for no behavioural reason at all.
    // No row-level id: the row template's outer element is a Grid, which is not a control-view
    // element and would never reach the tree an agent walks - the same trap as putting one on a
    // Border. The three action buttons carry per-row identity instead, and a walk confirms they
    // surface. Verified: 6 SaveUnit* ids for two worlds.
    public string RenameAutomationId    => $"SaveUnitRename.{Id}"; // not-prose: automation id
    public string DuplicateAutomationId => $"SaveUnitDuplicate.{Id}"; // not-prose: automation id
    public string BackupAutomationId    => $"SaveUnitBackup.{Id}"; // not-prose: automation id
    public string RestoreAutomationId   => $"SaveUnitRestore.{Id}"; // not-prose: automation id

    // And the accessibility labels, which are what a screen reader announces and ARE allowed to
    // follow the copy. Different job from the ids above - both belong.
    public string RenameAutomationName    => Loc.Format("Saves_RenameWorldName", Id);
    public string DuplicateAutomationName => Loc.Format("Saves_DuplicateWorldName", Id);
    public string BackupAutomationName    => Loc.Format("Saves_BackUpWorldName", Id);
    public string RestoreAutomationName   => Loc.Format("Saves_RestoreWorldName", Id);
}

/// <summary>A save-file row: its name + type, and the other types it can be cloned to.</summary>
public sealed record SaveFileRow(string Name, string TypeLabel, IReadOnlyList<SaveCloneTarget> Targets)
{
    public string CloneAutomationName => Loc.Format("Saves_CloneName", Name); // per-item UIA name (F-065)

    // No targets means nothing to clone to (a named EA save, or writes refused): no button that can
    // only open a menu saying so.
    public Visibility CloneVisibility => Targets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>One installed-save-mod row: friendly title + when/source detail.</summary>
public sealed record SaveModRow(SaveModEntry Entry, string Title, string Detail, string? WorldTag = null)
{
    // Row identity for an agent (automation-ids rule): a stable key off the world's id, never the display name.
    public string RowAutomationId => $"SaveModRow.{Entry.Guid}"; // not-prose: automation id
    // Two worlds can share a title (both installed from a World.zip). Then the names carry the short
    // world id too, so pressing "Reset <title>" can never reach the other world.
    public string ResetAutomationName => Loc.Format("Saves_ResetName", ButtonSubject);
    public string RemoveAutomationName => Loc.Format("Saves_RemoveName", ButtonSubject);
    private string ButtonSubject => WorldTag is null ? Title : Loc.Format("Saves_SaveModSubjectWorld", Title, WorldTag);

    // The list item's UIA name falls back to this, and the record's own would be the whole kept-zip path.
    public override string ToString() => Title;
}

/// <summary>One character-row for the editor. Bridges the Core CharacterSlot to the
/// data-template's two-line display.</summary>
/// <summary>One character row. <c>Slot</c> is present only for formats we can WRITE - reading is the
/// common case and editing is the rare one, which is the distinction this row exists to keep.</summary>
public sealed record CharacterRow(
    string Id, string Headline, string Detail,
    string? SavePath = null,
    ModManager.Core.SaveEditor.FromSoft.CharacterSlot? Slot = null,
    bool? MadeWithMods = null)
{
    /// <summary>Edit is offered only where a writer exists. Cyberpunk's sav.dat is chunked LZ4 and we
    /// have no business writing it, so the button is ABSENT rather than present-and-failing.</summary>
    public Visibility EditVisibility => Slot is not null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Only when the GAME said so. Null means it does not record the fact, which is not the
    /// same as "no mods" and must never be shown as one.</summary>
    public Visibility ModsVisibility => MadeWithMods == true ? Visibility.Visible : Visibility.Collapsed;

    // Frozen identity off the character's own key, never the display line - see
    // .claude/rules/automation-ids.md.
    public string EditAutomationId => $"CharacterEdit.{Id}"; // not-prose: automation id
    public string EditAutomationName => Loc.Format("Saves_EditName", Headline);
}

public sealed partial class SavesDialog : ContentDialog
{
    private readonly LauncherService _svc;
    private readonly IntPtr _hwnd;
    private readonly string _gameId;
    private readonly GameEntry _game;   // for the running-game gate on anything that writes a save

    /// <summary>The mods this game has installed, supplied by the caller rather than rescanned. A
    /// bundle carries them so the machine at the other end can say what it is missing - the part no
    /// general-purpose save tool can produce.</summary>
    private readonly IReadOnlyList<BundleMod> _mods;
    private readonly string _savesDir;
    private readonly string _dataDir;
    private readonly IReadOnlyList<SaveType> _saveTypes;
    private readonly IReadOnlyList<SaveFileKind> _saveKinds;   // named kinds (EA football): listing only
    private readonly string? _writeRefusal;                    // non-null: nothing writes into this save folder
    private readonly string? _saveModPath;
    private readonly IReadOnlyList<string>? _saveModForbidden;
    private string? _saveDir;
    private bool _loaded; // suppress persist during initial control setup

    public SavesDialog(GameContext ctx, LauncherService svc, IntPtr hwnd,
                      IReadOnlyList<BundleMod>? mods = null)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        ModManager.App.Services.A11y.WireLiveRegion(StatusText); // vibe-glow wave 5: announce status writes
        _svc = svc;
        _hwnd = hwnd;
        _gameId = ctx.Game.Id;
        _game = ctx.Game;
        _mods = mods ?? Array.Empty<BundleMod>();
        _savesDir = ctx.SavesDir;
        _dataDir = ctx.DataDir;
        _saveDir = ctx.SaveDir; // detection (Ludusavi-first) is done by the caller before opening
        _saveTypes = GameSaveTypesCatalog.Resolve(_game).SaveTypes;
        _saveKinds = SaveFileKindsCatalog.For(_game);
        _writeRefusal = SaveWritePolicy.Refusal(_game);
        _saveModPath = ctx.Game.SaveModPath;
        _saveModForbidden = ctx.Game.SaveModForbidden;
        AutoBackupCheck.IsChecked = ctx.Game.AutoBackupOnLaunch;
        KeepBox.Value = ctx.Game.SaveAutoKeep ?? 25;
        if (!string.IsNullOrEmpty(_saveDir)) StatusText.Text = Loc.Get("Saves_SaveFolderReady");
        if (_writeRefusal is not null)
        {
            ReadOnlyNotice.Text = SaveWritePolicy.EaNotice;
            ReadOnlyNotice.Visibility = Visibility.Visible;
        }
        FolderBox.Text = _saveDir ?? "";
        RefreshSaveOfferDismissed();
        Refresh();
        RefreshSaveFiles();
        RefreshWorlds();
        RefreshSaveMods();
        RefreshCharacters();
        _loaded = true;
    }

    private void Refresh()
    {
        var rows = SaveManager.ListSnapshots(_savesDir)
            .Select(s => new SaveRow(s,
                SnapshotTitle(s),
                Loc.Format("Saves_SnapshotDetail", s.TakenUtc.ToLocalTime(), Human(s.SizeBytes)),
                Restorable: _writeRefusal is null))
            .ToList();
        SnapshotList.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BackupButton.IsEnabled = !string.IsNullOrEmpty(_saveDir);
    }

    private static string SnapshotTitle(SaveSnapshot s)
    {
        var label = s.Label.Length > 0 ? s.Label : Loc.Get("Saves_Unlabeled");
        return s.IsAuto ? Loc.Format("Saves_SnapshotAuto", label) : label;
    }

    // "Don't ask for this game" from the save-type offer at Play, shown with a way back.
    private void RefreshSaveOfferDismissed()
    {
        var dismissed = _game.SaveOfferDismissed ?? Array.Empty<string>();
        if (dismissed.Count == 0) { SaveOfferDismissedPanel.Visibility = Visibility.Collapsed; return; }
        var labels = dismissed.Select(ext => _saveTypes.FirstOrDefault(t => string.Equals(t.Extension, ext, StringComparison.OrdinalIgnoreCase))?.Label ?? ext);
        SaveOfferDismissedText.Text = Loc.Format("Saves_SaveOfferDismissed",
            CoreText.List(labels, ListKind.Or));
        SaveOfferDismissedPanel.Visibility = Visibility.Visible;
    }

    private void OnSaveOfferAskAgain(object sender, RoutedEventArgs e)
    {
        try
        {
            _svc.ClearSaveOfferDismissals(_gameId);
            _game.SaveOfferDismissed = null;   // the same entry the main window probes at Play
            RefreshSaveOfferDismissed();
            StatusText.Text = Loc.Get("Saves_OfferAgain");
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    // Save files in the folder, each with a "Clone to…" menu of the game's other declared save types.
    private void RefreshSaveFiles()
    {
        // Clone is a write, and only means something between typed formats of one save, so a named
        // file (and any file when writes are refused) gets no clone targets.
        var typed = (string.IsNullOrEmpty(_saveDir) ? Array.Empty<SaveFile>() : SaveManager.ListSaveFiles(_saveDir, _saveTypes))
            .Select(f => new SaveFileRow(f.Name, f.TypeLabel,
                _writeRefusal is not null
                    ? new List<SaveCloneTarget>()
                    : _saveTypes.Where(t => !string.Equals(t.Extension, f.Extension, StringComparison.OrdinalIgnoreCase))
                          .Select(t => new SaveCloneTarget(t.Label, t.Extension)).ToList()));
        var named = (string.IsNullOrEmpty(_saveDir) ? Array.Empty<SaveFile>() : SaveManager.ListNamedSaveFiles(_saveDir, _saveKinds))
            .Select(f => new SaveFileRow(f.Name, f.TypeLabel, new List<SaveCloneTarget>()));
        var rows = typed.Concat(named).ToList();
        SaveFileList.ItemsSource = rows;
        // Which of the two empty states this is - the app not knowing the game's layout, or the
        // folder being wrong - decides what the user should do next, so the rule lives in Core.
        SaveFilesEmpty.Text = SaveListingEmptyState.MessageFor(
            folderSet: !string.IsNullOrEmpty(_saveDir), declaresTypes: _saveTypes.Count > 0 || _saveKinds.Count > 0);
        SaveFilesEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // Worlds, for a game that keeps a folder per world. Hidden entirely otherwise - an empty "Worlds"
    // heading on Elden Ring would be a new way of saying nothing, which is what this panel was just
    // fixed for.
    private void RefreshWorlds()
    {
        var isWorlds = SaveLayoutCatalog.For(_game) == SaveLayout.Worlds;
        if (!isWorlds || string.IsNullOrEmpty(_saveDir))
        {
            WorldsHeading.Visibility = Visibility.Collapsed;
            WorldList.Visibility = Visibility.Collapsed;
            SaveFilesHeading.Visibility = Visibility.Visible;
            SaveFileList.Visibility = Visibility.Visible;
            return;
        }

        var labels = WorldLabels.Load(_dataDir);
        var canShare = SaveSeamCatalog.CanShareFor(_game);   // one answer for the game, not per row
        var rows = SaveManager.ListWorlds(_saveDir).Select((w, i) => new SaveWorldRow(
            w.Name,
            labels.Display(w.Name, i + 1, w.GameName),
            w.RoleLabel,
            Loc.Format("Saves_WorldDetail", w.LastWriteUtc.ToLocalTime(), Loc.Plural("Saves_FileCount", w.FileCount), w.Name)
                + (w.RoleCaveat.Length > 0 ? $"{Environment.NewLine}{w.RoleCaveat}" : ""), // not-prose: separator and Core text
            Human(w.Bytes),
            SaveManager.ListWorldSnapshots(_savesDir, w.Name).Count,
            w.NameBudgetBytes,
            w.HasOwnSave,
            canShare)).ToList();

        WorldList.ItemsSource = rows;
        WorldsHeading.Visibility = Visibility.Visible;
        WorldList.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // The file list has nothing to say for this shape, so it does not get to say it - and neither
        // does its heading. Leaving "Save files" standing over nothing is the empty-heading problem
        // this panel was just fixed for, reintroduced one section up.
        SaveFilesEmpty.Visibility = Visibility.Collapsed;
        SaveFilesHeading.Visibility = Visibility.Collapsed;
        SaveFileList.Visibility = Visibility.Collapsed;
    }

    /// <summary>True when this game's saves are not the launcher's to write (<see cref="SaveWritePolicy"/>),
    /// having said so on the status line. The first line of every handler that writes into the save
    /// folder, so a control that slipped through the template still changes nothing.</summary>
    private bool WritesRefused()
    {
        if (_writeRefusal is null) return false;
        StatusText.Text = _writeRefusal;
        return true;
    }

    private void OnCloneMenuOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menu || menu.Target?.DataContext is not SaveFileRow row) return;
        menu.Items.Clear();
        var baseName = System.IO.Path.GetFileNameWithoutExtension(row.Name);
        foreach (var t in row.Targets)
        {
            // If the target type already exists, the action becomes a gated "Replace" that snapshots
            // first — clearly labeled, reversible. Otherwise it's a plain clone.
            var exists = !string.IsNullOrEmpty(_saveDir) && File.Exists(System.IO.Path.Combine(_saveDir, baseName + t.Ext));
            var item = new MenuFlyoutItem
            {
                Text = exists ? Loc.Format("Saves_CloneReplace", t.TypeLabel) : Loc.Format("Saves_CloneTo", t.TypeLabel),
                Tag = (row.Name, t.Ext, exists),
            };
            item.Click += OnCloneTo;
            menu.Items.Add(item);
        }
        if (menu.Items.Count == 0) menu.Items.Add(new MenuFlyoutItem { Text = Loc.Get("Saves_NoOtherTypes"), IsEnabled = false });
    }

    private void OnCloneTo(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not MenuFlyoutItem { Tag: ValueTuple<string, string, bool> t }) return;
        var (name, ext, replace) = t;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            if (replace)
            {
                SaveManager.Backup(_saveDir, _savesDir, SaveOfferCopy.SnapshotLabel, auto: false); // reversible; a user snapshot so retention never prunes the only undo
                var created = SaveManager.CloneToType(_saveDir, name, ext, overwrite: true);
                StatusText.Text = Loc.Format("Saves_SnapshottedReplaced", created);
                Refresh();
            }
            else
            {
                var created = SaveManager.CloneToType(_saveDir, name, ext);
                StatusText.Text = Loc.Format("Saves_Cloned", name, created);
            }
            RefreshSaveFiles();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void RefreshSaveMods()
    {
        var entries = SaveModStore.Load(_dataDir);
        var sharedTitles = entries.GroupBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = entries
            .Select(e => new SaveModRow(e, e.Name,
                Loc.Format("Saves_SaveModDetail", e.InstalledUtc.ToLocalTime(), Short(e.Guid), System.IO.Path.GetFileName(e.SourceZip)),
                sharedTitles.Contains(e.Name) ? Short(e.Guid) : null))
            .OrderByDescending(r => r.Entry.InstalledUtc)
            .ToList();
        SaveModList.ItemsSource = rows;
        SaveModEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshCharacters()
    {
        var rows = new List<CharacterRow>();
        int filesScanned = 0;
        string? firstReadError = null;

        // Games we can describe but would never write. Listing is not editing, and treating them as
        // the same job is why this section used to tell Cyberpunk players their 93 saves "aren't
        // itemized yet".
        // A READER is compiled code and cannot live in the manifest; CyberpunkCharacters.AppliesTo says
        // which games it reads, by store identity rather than engine.
        if (!string.IsNullOrEmpty(_saveDir) && ModManager.Core.Characters.CyberpunkCharacters.AppliesTo(_game))
        {
            foreach (var c in ModManager.Core.Characters.CyberpunkCharacters.ReadCharacters(_saveDir!))
                rows.Add(new CharacterRow(c.Id, c.Headline, c.Detail, MadeWithMods: c.MadeWithMods));

            CharacterList.ItemsSource = rows;
            CharactersEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (rows.Count == 0)
                CharactersEmpty.Text = Loc.Get("Saves_NoCharacters");
            EditorCredit.Text = Loc.Get("Saves_ReadFromMetadata");
            return;
        }

        if (!string.IsNullOrEmpty(_saveDir))
        {
            var svc = App.AppHost.Services
                .GetRequiredService<ModManager.App.Services.SaveEditorService>();
            // Scan every save-type extension this game declares. For ER that's .sl2 (Vanilla),
            // .co2 (Seamless Co-op), .err (Reforged). Same BND4 internal shape across all three;
            // SaveType.Label flows into the Character row so the user can tell at a glance which
            // file the character lives in (Seamless players write to .co2, never .sl2).
            foreach (var st in _saveTypes)
            {
                foreach (var savePath in System.IO.Directory.GetFiles(_saveDir, "*" + st.Extension))
                {
                    filesScanned++;
                    IReadOnlyList<ModManager.Core.SaveEditor.FromSoft.CharacterSlot> slots;
                    try { slots = svc.ReadCharacters(savePath); }
                    catch (FileNotFoundException) { continue; } // file removed mid-scan — race, not an error worth surfacing
                    catch (Exception ex)
                    {
                        // Capture first failure so the empty-state surfaces a real reason instead of "no characters detected".
                        // Log every failure to Debug for dev-build visibility; keep iterating so partial reads still populate.
                        var fileName = System.IO.Path.GetFileName(savePath);
                        // Debug keeps the CLR type for root-causing; the user-facing copy doesn't (F-063).
                        System.Diagnostics.Debug.WriteLine($"[SavesDialog] ReadCharacters failed: {fileName}: {ModManager.Core.Text.CoreTextLog.Describe(ex)}"); // not-prose: debug log
                        firstReadError ??= Loc.Format("Saves_ReadFailed", fileName, ModManager.Core.Text.CoreTextArg.MessageOf(ex));
                        continue;
                    }
                    foreach (var slot in slots)
                    {
                        rows.Add(new CharacterRow(
                            Id: $"{System.IO.Path.GetFileName(savePath)}#{slot.SlotIndex}", // not-prose: row identity
                            Headline: Loc.Format("Saves_CharacterHeadline", slot.Name, st.Label),
                            Detail: Loc.Plural("Saves_CharacterDetail", slot.Runes, slot.Level, string.IsNullOrEmpty(slot.Class) ? "—" : slot.Class),
                            SavePath: savePath,
                            Slot: slot));
                    }
                }
            }
        }
        CharacterList.ItemsSource = rows;
        if (rows.Count == 0)
        {
            // Differentiate the three empty-state causes so the next smoke immediately shows the real failure:
            //  (a) no save folder picked → original message stands
            //  (b) folder picked, files found, every read threw → name the first exception
            //  (c) folder picked, files found, none threw but all slots skipped → "scanned N, no editable slots"
            if (firstReadError is not null)
            {
                CharactersEmpty.Text = Loc.Format("Saves_ReadNone", firstReadError);
            }
            else if (filesScanned > 0)
            {
                CharactersEmpty.Text = Loc.Plural("Saves_ScannedNoSlots", filesScanned);
            }
            else
            {
                CharactersEmpty.Text = Loc.Get("Saves_CharactersNotItemized");
            }
            CharactersEmpty.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        }
        else
        {
            CharactersEmpty.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        }
        // Mirror the first read error into StatusText too — the dialog's main status line is the spot the user reads.
        if (firstReadError is not null) StatusText.Text = Loc.Format("Saves_ReadError", firstReadError);
        EditorCredit.Text = Loc.Get("Saves_EditorCredit");
    }

    /// <summary>Whether a save write needs to ask first: this game is high-risk and the write-saves
    /// acknowledgment hasn't been ticked. One check, shared by every gated save-write path so they
    /// cannot drift on which risk level or which ack file they consult.</summary>
    private bool SaveWriteNeedsPrompt()
        => SaveWritePolicy.NeedsAcknowledgment(_game, _dataDir);

    /// <summary>Show the shared save-write risk prompt and act on the answer: record the ack when
    /// ticked, status-line the outcome on cancel or failure. Never hides or re-shows SavesDialog -
    /// callers own that, because where the dialog needs to be hidden differs by caller (already hidden
    /// before the form opens for the character editor; hidden here, at confirm time, for bundle
    /// import).</summary>
    private async Task<bool> PromptSaveWriteAsync(XamlRoot root)
    {
        bool proceed;
        bool dontAsk;
        try
        {
            (proceed, dontAsk) = await ModManager.App.Services.SaveWriteRiskPrompt.ShowAsync(root, _game.GameName);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SavesDialog] anti-cheat prompt failed: {ex.GetType().Name}: {ex.Message}"); // not-prose: debug log
            StatusText.Text = Loc.Format("Saves_PromptFailed", ModManager.Core.Text.CoreTextArg.MessageOf(ex));
            return false;
        }
        if (!proceed)
        {
            StatusText.Text = Loc.Get("Saves_NothingWritten");
            return false;
        }
        if (dontAsk) BanRiskAckStore.Ack(_dataDir, _game.Id, BanRiskAck.WriteSaves);
        return true;
    }

    private async void OnEditCharacter(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not Microsoft.UI.Xaml.FrameworkElement fe || fe.DataContext is not CharacterRow row) return;

        // WinUI 3 only allows one ContentDialog at a time per XamlRoot. SavesDialog is itself a
        // ContentDialog, so opening CharacterEditDialog directly on top throws
        // InvalidOperationException("Only one ContentDialog can be open at a time."). The pattern:
        // hide this dialog → open the editor → re-show this dialog with refreshed lists. Hide()
        // makes the outer ShowAsync return None; MainWindow.OnSaves doesn't act on the result.
        var xamlRoot = this.XamlRoot;
        // Only rows with a writer carry these, and the Edit button is hidden without one - but the
        // handler must not depend on a Visibility binding for its safety.
        if (row.Slot is not { } slot || row.SavePath is not { } savePath) return;
        this.Hide();

        // A character edit puts a new change into a save. On a high-risk game, ask BEFORE the form
        // opens: a prompt that refuses finished input teaches people to click through prompts.
        // Asks every time until "don't ask again" is ticked for this game's saves. The prompt opens
        // while this dialog is hidden (one ContentDialog per XamlRoot).
        if (SaveWriteNeedsPrompt() && !await PromptSaveWriteAsync(xamlRoot))
        {
            try { await this.ShowAsync(); }
            catch { /* re-show race — the user can re-open Saves from the More menu */ }
            return;
        }

        var dialog = new CharacterEditDialog(slot) { XamlRoot = xamlRoot };
        Microsoft.UI.Xaml.Controls.ContentDialogResult result;
        string? statusAfter = null;
        try { result = await dialog.ShowAsync(); }
        catch (Exception ex)
        {
            // Debug keeps the CLR type for chasing non-nested-dialog causes; user copy doesn't (F-063).
            System.Diagnostics.Debug.WriteLine($"[SavesDialog] editor open failed: {ex.GetType().Name}: {ex.Message}"); // not-prose: debug log
            statusAfter = Loc.Format("Saves_EditorOpenFailed", ModManager.Core.Text.CoreTextArg.MessageOf(ex));
            result = Microsoft.UI.Xaml.Controls.ContentDialogResult.None;
        }

        if (statusAfter is null && result == Microsoft.UI.Xaml.Controls.ContentDialogResult.Primary)
        {
            if (!dialog.IsValid())
            {
                statusAfter = Loc.Get("Saves_NameLength");
            }
            else
            {
                var edit = dialog.GetEdit();
                var svc = App.AppHost.Services.GetRequiredService<ModManager.App.Services.SaveEditorService>();
                try
                {
                    var snap = svc.EditCharacter(
                        saveDir: _saveDir!, snapshotsDir: _savesDir, savePath: savePath,
                        slotIndex: slot.SlotIndex, beforeEdit: slot, edit: edit);
                    statusAfter = Loc.Format("Saves_Edited", slot.Name, edit.Name, snap.Label);
                }
                catch (Exception ex) { statusAfter = ModManager.Core.ErrorRemedy.Describe(ex); }
            }
        }

        // Re-show SavesDialog with the new snapshot / character state and the status message.
        Refresh();
        RefreshCharacters();
        if (statusAfter is not null) StatusText.Text = statusAfter;
        try { await this.ShowAsync(); }
        catch { /* re-show race — the user can re-open Saves from the More menu */ }
    }

    private void OnSaveModReset(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not FrameworkElement fe || fe.DataContext is not SaveModRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        // The kept copy, or an older build's copy that still holds this world (Core decides, as for the agent).
        if (SaveModStore.KeptZip(_dataDir, row.Entry) is not { } keptZip)
        {
            StatusText.Text = Loc.Format("Saves_ZipGone", row.Entry.Name);
            return;
        }
        try
        {
            SaveModInstaller.ResetWorld(_saveDir, _savesDir, keptZip,
                row.Entry.Guid, _saveModPath, _saveModForbidden);
            StatusText.Text = CoreText.Sentences(Loc.Format("Saves_SaveModReset", row.Entry.Name, SaveModSnapshotNote(row.Entry.Guid)),
                GameCopyNote(row.Entry.Guid));
            Refresh();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void OnSaveModRemove(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not FrameworkElement fe || fe.DataContext is not SaveModRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            SaveModInstaller.RemoveWorld(_saveDir, _savesDir, row.Entry.Guid,
                _saveModPath, _saveModForbidden);
            SaveModStore.Forget(_dataDir, row.Entry.Guid);   // unlisted, and its kept zip with it
            StatusText.Text = Loc.Format("Saves_SaveModRemoved", row.Entry.Name, SaveModSnapshotNote(row.Entry.Guid));
            Refresh();
            RefreshSaveMods();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    // Where a save-mod reset or remove put its snapshot, and how to undo from it. A world outside the registered
    // save folder (Windrose's worlds, beside its RocksDB_v2) is snapshotted on its own, kept apart so it can never
    // be restored into this folder, and Saves doesn't list it. Core words that (the agent says the same sentence);
    // when Saves lists the snapshot, it is just said to exist.
    private string SaveModSnapshotNote(string worldGuid)
    {
        try
        {
            return SaveModSnapshots.UndoNoteFor(_saveDir!, _savesDir, _saveModPath, _saveModForbidden, worldGuid)
                   ?? Loc.Get("Saves_SnapshottedFirst");
        }
        catch { return Loc.Get("Saves_SnapshottedFirst"); }
    }

    // The game imports a world into its own store and plays it there (Windrose: RocksDB_v2). Reset replaces only the
    // copy 626 installed, so say when the game holds its own. Core decides; this only says it.
    private string GameCopyNote(string worldGuid)
    {
        try
        {
            return SaveModInstallerQueries.WorldInGameSave(_saveDir!, _saveModPath, worldGuid) is { } held
                ? Loc.Format("Saves_GameHoldsWorld", held)
                : "";
        }
        catch { return ""; }
    }

    private static string Short(string g) => g.Length <= 8 ? g : g[..8] + "…";

    private void OnRestoreTypeOpening(object sender, object e)
    {
        if (sender is not MenuFlyout menu || menu.Target?.DataContext is not SaveRow row) return;
        menu.Items.Clear();
        if (_writeRefusal is not null)
        {
            menu.Items.Add(new MenuFlyoutItem { Text = Loc.Get("Saves_RestoringOff"), IsEnabled = false });
            return;
        }
        foreach (var t in SaveManager.TypesInSnapshot(row.Snap.Path, _saveTypes))
        {
            var item = new MenuFlyoutItem { Text = Loc.Format("Saves_RestoreOnly", t.Label), Tag = (row.Snap.Path, t.Extension) };
            item.Click += OnRestoreType;
            menu.Items.Add(item);
        }
        if (menu.Items.Count == 0) menu.Items.Add(new MenuFlyoutItem { Text = Loc.Get("Saves_NoTypedSaves"), IsEnabled = false });
    }

    private void OnRestoreType(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not MenuFlyoutItem { Tag: ValueTuple<string, string> pair }) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            SaveManager.RestoreType(pair.Item1, _saveDir, _savesDir, pair.Item2);
            StatusText.Text = Loc.Get("Saves_RestoredType");
            Refresh();
            RefreshSaveFiles();
            RefreshWorlds();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void OnAutoBackupChanged(object sender, RoutedEventArgs e) => PersistAutoBackup();
    private void OnKeepChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => PersistAutoBackup();

    private void PersistAutoBackup()
    {
        if (!_loaded) return;
        var keep = double.IsNaN(KeepBox.Value) ? 25 : (int)Math.Clamp(KeepBox.Value, 1, 999);
        _svc.SetAutoBackup(_gameId, AutoBackupCheck.IsChecked == true, keep);
    }

    // Open the save folder in Explorer. Quiet glyph next to Change… — Este asked for "go to save
    // folder right near where they link the save folder." Errors are swallowed: missing path /
    // shell failure isn't worth a toast (the user can re-set via Change…).
    private void OnOpenSaveFolder(object sender, RoutedEventArgs e)
    {
        var path = FolderBox.Text;
        if (string.IsNullOrEmpty(path)) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* path gone / shell unavailable — silent */ }
    }

    private async void OnChangeFolder(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;
        _saveDir = folder.Path;
        FolderBox.Text = _saveDir;
        _svc.SetSaveDir(_gameId, _saveDir, userChosen: true);   // a choice: no curated folder replaces it
        Refresh();
        RefreshSaveFiles();
        RefreshWorlds();
    }

    private void OnBackup(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            var snap = SaveManager.Backup(_saveDir, _savesDir, LabelBox.Text);
            LabelBox.Text = "";
            StatusText.Text = Loc.Format("Saves_SnapshotSaved", snap.FileName);
            Refresh();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void OnRestore(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not FrameworkElement fe || fe.DataContext is not SaveRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }

        // Reversible, but it replaces EVERYTHING - and the undo is only useful to someone who knows
        // before-restore exists. This is where they find that out.
        ShowConfirm(fe,
            Loc.Get("Saves_RestoreConfirmTitle"),
            Loc.Format("Saves_RestoreConfirmHead", DescribeSaveFolder()) + "\n\n" + Loc.Get("Saves_RestoreConfirmBody"),
            Loc.Get("Saves_Replace"), "ConfirmRestoreButton", () => DoRestore(row)); // not-prose: automation id
    }

    private void DoRestore(SaveRow row)
    {
        if (WritesRefused()) return;   // the write itself, reached from a confirm flyout
        try
        {
            SaveManager.Restore(row.Snap.Path, _saveDir!, _savesDir);
            StatusText.Text = Loc.Get("Saves_Restored");
            Refresh();
            RefreshSaveFiles();
            RefreshWorlds();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    /// <summary>
    /// A confirmation that works INSIDE this dialog.
    ///
    /// <para>SavesDialog is itself a ContentDialog, and one cannot be shown inside another — which is
    /// why Settings hands its confirms back to MainWindow to run after it closes. That is correct and
    /// heavy: it would close this panel and lose the reader's place in the list they are standing in.
    /// A Flyout is a popup rather than a dialog, so it composes here, and it opens at the pixel the
    /// user aimed at — which is also where the misclick happens.</para>
    /// </summary>
    private void ShowConfirm(FrameworkElement anchor, string title, string body, string confirmLabel,
                             string confirmId, Action act)
    {
        var panel = new StackPanel { Spacing = 10, MaxWidth = 340 };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap });

        var confirm = new Button { Content = confirmLabel };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(confirm, confirmId);
        var cancel = new Button { Content = Loc.Get("Saves_Cancel") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(cancel, "ConfirmCancelButton"); // not-prose: automation id

        // Filled danger, and it has to survive the visual states. A Style that only sets Background
        // wins at rest and loses the moment the pointer arrives, because the stock template
        // re-resolves ButtonBackgroundPointerOver via ThemeResource - the button would read danger
        // until you reached for it, which is exactly backwards. Element-scope the state keys onto the
        // button using the SAME live brush instances ThemeService.Apply mutates, never new ones.
        // See .claude/rules/vsm-danger-buttons.md.
        var res = Application.Current.Resources;
        confirm.Background = (Microsoft.UI.Xaml.Media.Brush)res["ThemeDanger"]; // not-prose: theme brush key
        confirm.Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeBg"]; // not-prose: theme brush key
        confirm.Resources["ButtonBackgroundPointerOver"] = res["ThemeDanger"]; // not-prose: theme brush key
        confirm.Resources["ButtonBackgroundPressed"] = res["ThemeDanger"]; // not-prose: resource key
        confirm.Resources["ButtonForegroundPointerOver"] = res["ThemeBg"]; // not-prose: theme brush key
        confirm.Resources["ButtonForegroundPressed"] = res["ThemeBg"]; // not-prose: resource key

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(confirm);
        row.Children.Add(cancel);
        panel.Children.Add(row);

        var flyout = new Flyout { Content = panel };
        confirm.Click += (_, _) => { flyout.Hide(); act(); };
        cancel.Click += (_, _) => flyout.Hide();
        flyout.ShowAt(anchor);
    }

    /// <summary>What the save folder holds right now, for a confirm to say out loud. The counts are
    /// gathered here (I/O) and phrased by <see cref="SaveFolderSummary"/> (pure, tested) — a confirm
    /// that misreports what it is about to replace is worse than one that says nothing.</summary>
    private string DescribeSaveFolder()
    {
        if (string.IsNullOrEmpty(_saveDir) || !System.IO.Directory.Exists(_saveDir))
            return Loc.Get("Saves_EmptySaveFolder");
        long bytes = 0;
        var files = 0;
        try
        {
            foreach (var f in System.IO.Directory.EnumerateFiles(_saveDir, "*", System.IO.SearchOption.AllDirectories))
            {
                bytes += new System.IO.FileInfo(f).Length;
                files++;
            }
        }
        catch { /* an unreadable folder still gets a sentence rather than a crash */ }
        return SaveFolderSummary.Describe(SaveManager.ListWorlds(_saveDir).Count, files, bytes);
    }

    /// <summary>
    /// Pack this save into one file that can move to another machine.
    ///
    /// <para>Reads only — the save is never modified, which is what makes this safe to sit beside the
    /// destructive operations in the same panel. Secrets are left out by construction: an artifact
    /// meant to leave the machine cannot carry an account token. See
    /// <see cref="ModManager.Core.Transport.CredentialScan"/>.</para>
    /// </summary>
    private async void OnExportBundle(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeChoices.Add(Loc.Get("Saves_BundleTypeName"), new List<string> { SaveBundle.Extension });
            picker.SuggestedFileName = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{_game.Id}-save-{DateTime.Now:yyyyMMdd-HHmm}"); // not-prose: file name
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            StatusText.Text = Loc.Get("Saves_Packing");
            var manifest = await Task.Run(() => SaveBundle.Create(
                _saveDir!, file.Path,
                new BundleGame(_game.Id, _game.SteamAppId, _game.GameName),
                DateTime.UtcNow, BundleScope.Portable, _mods));

            var left = manifest.Excluded.Count == 0
                ? ""
                : Loc.Plural("Saves_SignInLeftOut", manifest.Excluded.Count);

            // What it CARRIES about you, as opposed to what was kept out. Different category, and it
            // needs saying: a user who does not know what is in a file cannot decide who to give it to.
            var carries = PersonalDataScan.MessageFor(manifest.Notices);

            StatusText.Text = CoreText.Sentences(
                Loc.Format("Saves_Packed", Loc.Plural("Saves_FileCount", manifest.FileCount), Human(manifest.Bytes),
                           Loc.Plural("Saves_ModCount", _mods.Count)),
                left,
                carries);
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    /// <summary>
    /// Bring in a save packed on another machine.
    ///
    /// <para>The manifest is read and shown BEFORE anything is touched — including which of its mods
    /// are missing here, which is the whole reason a mod manager is the right place for this. Nothing
    /// is installed automatically; the list is a statement, not an action.</para>
    /// </summary>
    private async void OnImportBundle(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeFilter.Add(SaveBundle.Extension);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            var manifest = SaveBundle.ReadManifest(file.Path);
            if (manifest is null)
            {
                StatusText.Text = Loc.Get("Saves_NotABundle");
                return;
            }
            ShowImportConfirm(sender as FrameworkElement ?? ImportBundleButton, file.Path, manifest);
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void ShowImportConfirm(FrameworkElement anchor, string bundlePath, SaveBundleManifest manifest)
    {
        if (WritesRefused()) return;   // the write itself, reached from a confirm flyout
        var res = Application.Current.Resources;
        var panel = new StackPanel { Spacing = 8, MaxWidth = 400 };

        panel.Children.Add(new TextBlock
        {
            Text = Loc.Get("Saves_ImportTitle"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });

        DateTime.TryParse(manifest.CreatedUtc, null,
            System.Globalization.DateTimeStyles.RoundtripKind, out var made);
        panel.Children.Add(new TextBlock
        {
            Text = made == default
                ? Loc.Format("Saves_ImportDetail", Loc.Plural("Saves_FileCount", manifest.FileCount), Human(manifest.Bytes))
                : Loc.Format("Saves_ImportDetailPacked", Loc.Plural("Saves_FileCount", manifest.FileCount), Human(manifest.Bytes), made.ToLocalTime()),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme brush key
        });

        // The reason a mod manager is the right place for this. A save built on mods you do not have
        // will not behave, and nothing else in the chain knows WHICH they are.
        AddMissingModsSection(panel, manifest, res);

        var go = new Button
        {
            Content = Loc.Get("Saves_ReplaceMySaves"),
            Background = (Microsoft.UI.Xaml.Media.Brush)res["ThemeDanger"], // not-prose: theme brush key
            Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeBg"], // not-prose: theme brush key
        };
        // Filled danger has to survive the visual states - see .claude/rules/vsm-danger-buttons.md.
        go.Resources["ButtonBackgroundPointerOver"] = res["ThemeDanger"]; // not-prose: theme brush key
        go.Resources["ButtonBackgroundPressed"] = res["ThemeDanger"]; // not-prose: resource key
        go.Resources["ButtonForegroundPointerOver"] = res["ThemeBg"]; // not-prose: theme brush key
        go.Resources["ButtonForegroundPressed"] = res["ThemeBg"]; // not-prose: resource key
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(go, "SaveBundleImportConfirmButton"); // not-prose: automation id
        panel.Children.Add(go);

        var flyout = new Flyout { Content = panel };
        go.Click += async (_, _) =>
        {
            flyout.Hide();
            if (GameIsRunning())
            {
                StatusText.Text = Loc.Format("Saves_CloseFirstOverwrite", _game.GameName);
                return;
            }

            // Bringing a save in puts save content from somewhere else into the save - gated the same
            // way as a character edit: same prompt, same acknowledgment, same every-time-until-ticked
            // behaviour. SavesDialog is itself a ContentDialog, so the prompt needs it hidden first.
            var needsPrompt = SaveWriteNeedsPrompt();
            if (needsPrompt)
            {
                var root = this.XamlRoot;
                this.Hide();
                if (!await PromptSaveWriteAsync(root))
                {
                    try { await this.ShowAsync(); }
                    catch { /* re-show race — the user can re-open Saves from the More menu */ }
                    return;
                }
            }

            try
            {
                SaveBundle.Restore(bundlePath, _saveDir!, _savesDir, _game.Id);
                StatusText.Text = Loc.Get("Saves_BroughtIn");
                Refresh();
                RefreshSaveFiles();
                RefreshWorlds();
            }
            catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }

            // ShowAsync awaits until the dialog closes, so it has to be the final statement here - and
            // it's only needed when the prompt above is what hid this dialog in the first place.
            if (needsPrompt)
            {
                try { await this.ShowAsync(); }
                catch { /* re-show race — the user can re-open Saves from the More menu */ }
            }
        };
        flyout.ShowAt(anchor);
    }

    /// <summary>
    /// Say which of a bundle's mods are missing here, and offer somewhere to get them.
    ///
    /// <para><b>Naming them is not enough.</b> A list of names the user then has to go and search for
    /// one by one is the same dead end the NEEDS ___ chip used to be: it states a problem and offers
    /// nothing. Each mod the bundle recorded an id for becomes a link.</para>
    ///
    /// <para><b>The link is built here, never taken from the bundle.</b> A bundle arrives from another
    /// person and is untrusted input; a URL inside it is a destination somebody else chose, and a
    /// phishing page under a real mod's name - rendered by an app the user trusts, right next to that
    /// mod's name - is the obvious attack. <see cref="SaveBundle.NexusUrlFor"/> builds it from the
    /// numeric id and the domain WE resolve for this game, so a stranger can name a mod but can never
    /// choose where the user is sent.</para>
    ///
    /// <para>Nothing installs itself. This is a statement with a door beside it, not an action.</para>
    /// </summary>
    private void AddMissingModsSection(StackPanel panel, SaveBundleManifest manifest, ResourceDictionary res)
    {
        if (manifest.Mods.Count == 0) return;

        var missing = SaveBundle.MissingMods(manifest, _mods.Select(m => m.Name).ToList());
        var total = manifest.Mods.Count;

        if (missing.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = Loc.Format("Saves_ModsAllInstalled", Loc.Plural("Saves_ModCount", total)),
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme brush key
            });
            return;
        }

        var heading = new TextBlock
        {
            Text = CoreText.Sentences(Loc.Format("Saves_ModsBuiltWith", Loc.Plural("Saves_ModCount", total)),
                 Loc.Plural("Saves_ModsNotInstalled", missing.Count)),
            TextWrapping = TextWrapping.Wrap,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(heading, "SaveBundleMissingMods"); // not-prose: automation id
        panel.Children.Add(heading);

        var domain = NexusDomains.Effective(_game);
        var list = new StackPanel { Spacing = 2, Margin = new Thickness(0, 2, 0, 0) };

        // Capped, because a bundle from a 194-mod Cyberpunk save would otherwise be a wall inside a
        // flyout. The count above is always the whole truth.
        const int Shown = 8;
        foreach (var mod in missing.Take(Shown))
        {
            var url = SaveBundle.NexusUrlFor(mod, domain);
            var label = mod.Name + (string.IsNullOrWhiteSpace(mod.Version) ? "" : $"  ({mod.Version})"); // not-prose: mod name and version

            if (url is not null && SafeUrl.IsHttpUrl(url))
            {
                var link = new HyperlinkButton
                {
                    Content = label,
                    NavigateUri = new Uri(url),
                    Padding = new Thickness(0),
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(link, $"MissingMod.{mod.Name}"); // not-prose: automation id
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(link, Loc.Format("Saves_GetOnNexus", mod.Name));
                list.Children.Add(link);
            }
            else
            {
                // No id recorded, or this game has no Nexus domain. Name it without inventing a
                // destination - a link that goes somewhere plausible-but-wrong is worse than none.
                var tb = new TextBlock
                {
                    Text = label,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkSoft"], // not-prose: theme brush key
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tb, $"MissingMod.{mod.Name}"); // not-prose: automation id
                list.Children.Add(tb);
            }
        }

        if (missing.Count > Shown)
            list.Children.Add(new TextBlock
            {
                Text = Loc.Format("Saves_AndMore", missing.Count - Shown),
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme brush key
            });

        panel.Children.Add(list);
    }

    /// <summary>
    /// Pack one world WITHOUT your character, so it can go to somebody else.
    ///
    /// <para>Same folder as a portable bundle, different cut. The cut is curated per game in the
    /// signed manifest, because it is a fact about how a studio arranged a save folder and there is no
    /// way to derive it — Palworld keeps you in <c>Players/</c> and <c>LocalData.sav</c>, and the game
    /// confirms it: a world you JOINED keeps only <c>LocalData.sav</c> locally.</para>
    ///
    /// <para>Reads only. The world on disk is never touched.</para>
    /// </summary>
    private async void OnShareWorld(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not SaveWorldRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }

        var seam = SaveSeamCatalog.For(_game);
        if (seam.Count == 0) return;      // the button should not exist; belt and braces

        try
        {
            var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeChoices.Add(Loc.Get("Saves_BundleTypeName"), new List<string> { SaveBundle.Extension });
            picker.SuggestedFileName = $"{Slug(row.Title)}-world"; // not-prose: file name
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            StatusText.Text = Loc.Get("Saves_Packing");
            var worldDir = System.IO.Path.Combine(_saveDir!, row.Id);
            var manifest = await Task.Run(() => SaveBundle.Create(
                worldDir, file.Path,
                new BundleGame(_game.Id, _game.SteamAppId, _game.GameName),
                DateTime.UtcNow, BundleScope.Shareable, _mods, seam));

            var dropped = manifest.Excluded.Count;
            StatusText.Text = Loc.Format("Saves_SharePacked", row.Title, Loc.Plural("Saves_FileCount", manifest.FileCount),
                Human(manifest.Bytes), Loc.Plural("Saves_FileCount", dropped));
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    /// <summary>A filename-safe stand-in for a world's display name.</summary>
    private static string Slug(string s)
    {
        var chars = s.Trim().Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-').ToArray();
        var slug = new string(chars).Trim('-');
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Length == 0 ? "world" : slug; // not-prose: file name
    }

    /// <summary>
    /// Refuse anything that writes a save while the game is running.
    ///
    /// <para>Found the hard way: a world folder deleted while Palworld was open <b>came back on
    /// exit</b> - the game holds a loaded world in memory and flushes it. An operation that silently
    /// undoes itself is worse than one that refuses, because the user reports "it didn't work" and
    /// there is nothing in the logs to see.</para>
    ///
    /// <para>Fails CLOSED: if the probe cannot enumerate processes it throws, and we treat that as
    /// running rather than assume the coast is clear.</para>
    /// </summary>
    private bool GameIsRunning()
    {
        try { return new GameProcessProbe().AnyRunning(_game); }
        catch { return true; }
    }

    /// <summary>Live byte counter shared by the rename and duplicate flyouts. Counts BYTES because
    /// that is what the save measures - a five-character accented name costs ten.</summary>
    private static void WireBudget(TextBox box, TextBlock counter, Button action, int budgetBytes)
    {
        var res = Application.Current.Resources;
        void Recount()
        {
            var typed = box.Text.Trim();
            if (budgetBytes <= 0) { counter.Text = ""; action.IsEnabled = typed.Length > 0; return; }
            var used = PalworldWorldName.ByteLength(typed);
            var over = used > budgetBytes;
            counter.Text = over ? Loc.Plural("Saves_BudgetOver", budgetBytes, used) : Loc.Plural("Saves_BudgetUsed", budgetBytes, used);
            counter.Foreground = (Microsoft.UI.Xaml.Media.Brush)res[over ? "ThemeDanger" : "ThemeInkDim"]; // not-prose: theme brush key
            action.IsEnabled = !over && typed.Length > 0;
        }
        box.TextChanged += (_, _) => Recount();
        Recount();
    }

    /// <summary>
    /// Rename a world - the name Palworld itself shows, when the save has room for it.
    ///
    /// <para>A Flyout rather than a dialog for the same reason the confirms are: this panel IS a
    /// ContentDialog and cannot host another one.</para>
    ///
    /// <para>The budget is stated before anything is typed. Discovering a limit by being refused is
    /// the failure this app keeps designing away from.</para>
    /// </summary>
    private void OnRenameWorld(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not SaveWorldRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }

        var res = Application.Current.Resources;
        var box = new TextBox { PlaceholderText = Loc.Get("Saves_RenamePlaceholder"), Text = row.Title, MinWidth = 260 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, "WorldNameBox"); // not-prose: automation id

        var counter = new TextBlock { FontSize = 12 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(counter, "WorldNameBudget"); // not-prose: automation id

        var save = new Button { Content = Loc.Get("Saves_Save") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(save, "WorldNameSaveButton"); // not-prose: automation id

        var panel = new StackPanel { Spacing = 8, MaxWidth = 320 };
        panel.Children.Add(new TextBlock { Text = Loc.Get("Saves_NameThisWorld"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(new TextBlock
        {
            Text = row.CanRenameInGame ? Loc.Get("Saves_RenameBlurb") : row.WhyNotInGame,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme brush key
        });
        panel.Children.Add(box);
        panel.Children.Add(counter);
        panel.Children.Add(save);

        var flyout = new Flyout { Content = panel };
        save.Click += (_, _) =>
        {
            var name = box.Text.Trim();
            flyout.Hide();
            try
            {
                // Only the in-game rename writes the save; a label lives in the launcher's own folder.
                if (row.CanRenameInGame && WritesRefused()) return;
                if (row.CanRenameInGame)
                {
                    if (GameIsRunning())
                    {
                        StatusText.Text = Loc.Get("Saves_ClosePalworldRename");
                        return;
                    }
                    PalworldWorldName.Write(System.IO.Path.Combine(_saveDir!, row.Id), name,
                                            SaveManager.WorldSnapshotsDir(_savesDir, row.Id));
                    // The label is written too, NOT cleared. A name that does not fill its budget can
                    // stop being readable the next time Palworld saves - the codec compresses the
                    // padding away - and the panel must not lose the name at that point. The label is
                    // the durable record; the bytes in the save are what Palworld reads.
                    WorldLabels.Save(_dataDir, WorldLabels.Load(_dataDir).With(row.Id, name));
                    StatusText.Text = Loc.Format("Saves_Renamed", name);
                }
                else
                {
                    WorldLabels.Save(_dataDir, WorldLabels.Load(_dataDir).With(row.Id, name));
                    StatusText.Text = Loc.Format("Saves_Named", name);
                }
                RefreshWorlds();
            }
            catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
        };
        WireBudget(box, counter, save, row.NameBudgetBytes);
        flyout.ShowAt(fe);
    }

    /// <summary>
    /// Copy a world so there is somewhere safe to experiment.
    ///
    /// <para>Not confirmed - it creates, and destroys nothing. It does insist on a name, because a
    /// copy that cannot be told apart from its original is the exact reason this feature was built
    /// once, tested on the real game, and thrown away.</para>
    /// </summary>
    private void OnDuplicateWorld(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not FrameworkElement fe || fe.Tag is not SaveWorldRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }

        var res = Application.Current.Resources;
        var suggested = row.CanRenameInGame
            ? TruncateToBytes(Loc.Format("Saves_CopyOf", row.Title), row.NameBudgetBytes)
            : Loc.Format("Saves_CopyOf", row.Title);

        var box = new TextBox { Text = suggested, MinWidth = 260 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, "DuplicateWorldNameBox"); // not-prose: automation id

        var counter = new TextBlock { FontSize = 12 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(counter, "DuplicateWorldBudget"); // not-prose: automation id

        var go = new Button { Content = Loc.Get("Saves_Duplicate") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(go, "DuplicateWorldConfirmButton"); // not-prose: automation id

        var panel = new StackPanel { Spacing = 8, MaxWidth = 340 };
        panel.Children.Add(new TextBlock
        {
            Text = Loc.Format("Saves_DuplicateTitle", row.Title),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = row.CanRenameInGame
                ? Loc.Get("Saves_DuplicateBlurb")
                : Loc.Format("Saves_DuplicateBlurbHosted", row.WhyNotInGame),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme brush key
        });
        panel.Children.Add(box);
        panel.Children.Add(counter);
        panel.Children.Add(go);

        var flyout = new Flyout { Content = panel };
        go.Click += (_, _) =>
        {
            var name = box.Text.Trim();
            flyout.Hide();
            if (GameIsRunning())
            {
                StatusText.Text = Loc.Get("Saves_ClosePalworldDuplicate");
                return;
            }
            try
            {
                var id = SaveManager.DuplicateWorld(_saveDir!, row.Id, row.CanRenameInGame ? name : null);
                // The label goes in either way, for the same reason a rename writes one: a name that
                // does not fill its budget can stop being readable the next time Palworld saves, and
                // the copy must not lose the name that is the entire point of making it.
                if (name.Length > 0)
                    WorldLabels.Save(_dataDir, WorldLabels.Load(_dataDir).With(id, name));
                StatusText.Text = Loc.Format("Saves_Duplicated", name, row.Title);
                RefreshWorlds();
            }
            catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
        };
        WireBudget(box, counter, go, row.NameBudgetBytes);
        flyout.ShowAt(fe);
    }

    /// <summary>Trim a suggested name to a BYTE budget without splitting a character in half.</summary>
    private static string TruncateToBytes(string s, int budgetBytes)
    {
        while (s.Length > 0 && PalworldWorldName.ByteLength(s) > budgetBytes) s = s[..^1];
        return s.TrimEnd();
    }

    // Back up one world. Not confirmed: it creates a snapshot and destroys nothing, which is the same
    // reason Back up now is not confirmed.
    private void OnBackupWorld(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not SaveWorldRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }
        try
        {
            var snap = SaveManager.BackupWorld(_saveDir, row.Id, _savesDir, row.Title);
            StatusText.Text = Loc.Format("Saves_BackedUp", row.Title, Human(snap.SizeBytes));
            RefreshWorlds();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    /// <summary>
    /// Restore one world, from that world's own snapshots.
    ///
    /// <para>The flyout IS the confirmation. It states the consequence once at the top, then lists
    /// this world's snapshots as danger-filled buttons — picking a specific dated snapshot out of a
    /// labelled list is already a deliberate act, and a second confirm on top would be the
    /// click-through training the confirming spec warns about.</para>
    /// </summary>
    private void OnRestoreWorld(object sender, RoutedEventArgs e)
    {
        if (WritesRefused()) return;   // EA cloud-synced saves: see SaveWritePolicy
        if (sender is not FrameworkElement fe || fe.Tag is not SaveWorldRow row) return;
        if (string.IsNullOrEmpty(_saveDir)) { StatusText.Text = Loc.Get("Saves_SetFolderFirst"); return; }

        var snaps = SaveManager.ListWorldSnapshots(_savesDir, row.Id);
        var panel = new StackPanel { Spacing = 8, MaxWidth = 380 };
        panel.Children.Add(new TextBlock
        {
            Text = Loc.Format("Saves_ReplaceWorldTitle", row.Title),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = Loc.Get("Saves_ReplaceWorldBody"),
            TextWrapping = TextWrapping.Wrap,
        });

        var flyout = new Flyout { Content = panel };
        var res = Application.Current.Resources;
        foreach (var snap in snaps)
        {
            var b = new Button
            {
                Content = snap.Label.Length > 0
                    ? Loc.Format("Saves_WorldSnapshotLabeled", snap.TakenUtc.ToLocalTime(), snap.Label, Human(snap.SizeBytes))
                    : Loc.Format("Saves_WorldSnapshot", snap.TakenUtc.ToLocalTime(), Human(snap.SizeBytes)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = (Microsoft.UI.Xaml.Media.Brush)res["ThemeDanger"], // not-prose: theme brush key
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeBg"], // not-prose: theme brush key
            };
            // Filled danger has to survive the visual states - see .claude/rules/vsm-danger-buttons.md.
            b.Resources["ButtonBackgroundPointerOver"] = res["ThemeDanger"]; // not-prose: theme brush key
            b.Resources["ButtonBackgroundPressed"] = res["ThemeDanger"]; // not-prose: resource key
            b.Resources["ButtonForegroundPointerOver"] = res["ThemeBg"]; // not-prose: theme brush key
            b.Resources["ButtonForegroundPressed"] = res["ThemeBg"]; // not-prose: resource key
            var chosen = snap;
            b.Click += (_, _) => { flyout.Hide(); DoRestoreWorld(row, chosen); };
            panel.Children.Add(b);
        }
        flyout.ShowAt(fe);
    }

    private void DoRestoreWorld(SaveWorldRow row, ModManager.Core.SaveSnapshot snap)
    {
        if (WritesRefused()) return;   // the write itself, reached from a confirm flyout
        try
        {
            SaveManager.RestoreWorld(snap.Path, _saveDir!, row.Id, _savesDir);
            StatusText.Text = Loc.Format("Saves_WorldRestored", row.Title);
            RefreshWorlds();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not SaveRow row) return;

        // The only irreversible action in this panel, and it destroys the thing that makes the others
        // safe. SaveManager.Delete is File.Delete - no recycle bin, no holding folder. It also sits on
        // the same row as Restore, so the misclick is "I meant to go back to my last good save and
        // instead permanently destroyed it".
        ShowConfirm(fe,
            Loc.Get("Saves_DeleteConfirmTitle"),
            Loc.Format("Saves_DeleteConfirmHead", row.Title, row.Detail) + "\n\n" + Loc.Get("Saves_DeleteConfirmBody"),
            Loc.Get("Saves_DeleteIt"), "ConfirmDeleteButton", () => DoDelete(row)); // not-prose: automation id
    }

    private void DoDelete(SaveRow row)
    {
        SaveManager.Delete(row.Snap.Path);
        StatusText.Text = Loc.Format("Saves_Deleted", row.Snap.FileName);
        Refresh();
    }

    // One formatter, in Core, shared with the confirm copy. This panel briefly had two and they
    // disagreed above a gigabyte.
    private static string Human(long b) => SaveFolderSummary.Human(b);
}
