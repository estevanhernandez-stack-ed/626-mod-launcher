using ModManager.Core.Text;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using ModManager.Core.Transport;
using Windows.Storage.Pickers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using ModManager.App.Services;
using ModManager.App.Text;
using ModManager.App.ViewModels;
using ModManager.Core;
using ModManager.Core.Catalog;
using ModManager.Core.Frameworks;
using ModManager.Core.Plugins;
using ModManager.Core.Tools;
using Windows.UI;

namespace ModManager.App;



/// <summary>One row in the Settings → Restore points list. Detail pre-formats the game names
/// and total size so the XAML template binds a plain string, no converter needed.</summary>
public sealed record RestorePointRow(string Timestamp, string Detail, string Id)
{
    public string RowAutomationId => $"RestorePoint.{Id}"; // not-prose: AutomationId
    public string RestoreAutomationName => Loc.Format("Settings_RestoreAutomationName", Timestamp);
    public string DeleteAutomationName => Loc.Format("Settings_DeleteAutomationName", Timestamp);
}


/// <summary>One row in Settings → Folders left behind. Detail pre-formats the count, size and what
/// is actually inside, so the template binds plain strings. Names come off the FOLDER NAME, which is
/// a stable key, never off display copy.</summary>
public sealed record LeftoverRow(string Path, string FolderName, string Detail)
{
    public string RowAutomationId => $"Leftover.{FolderName}"; // not-prose: AutomationId
    public string ShowAutomationName => Loc.Format("Settings_ShowFilesAutomationName", FolderName);
    public string CopyAutomationName => Loc.Format("Settings_CopyFolderAutomationName", FolderName);
    public string RemoveAutomationName => Loc.Format("Settings_RemoveFolderAutomationName", FolderName);
}


/// <summary>
/// The settings hub. Identity (avatar / derived theme / window transparency) and Nexus Mods
/// account in one place. The Apply button commits the avatar + derived theme changes (gated by
/// the checkboxes); the transparency dropdown applies immediately; the Nexus Connect/Disconnect
/// buttons are also inline so the toolbar dot updates the moment you act here.
/// </summary>
public sealed partial class SettingsDialog : ContentDialog
{
    private readonly IntPtr _hwnd;
    private readonly AvatarService _avatars;
    private readonly ThemeService _themes;
    private readonly AppSettingsService _appSettings;
    private readonly MainViewModel _vm;
    private readonly RestorePointService _rp;
    private bool _suppressBackdropChange = true; // ignore the initial SelectionChanged from seeding
    private bool _suppressLanguageChange = true; // ignore the SelectionChanged that seeding raises
    private IReadOnlyList<string> _languages = [];

    /// <summary>Set when a pick needs the window rebuilt. MainWindow reads it after Hide() (L8a hand-off).</summary>
    public bool LanguageChangeRequested { get; private set; }
    /// <summary>The picked setting: a tag, or null for Follow Windows.</summary>
    public string? RequestedLanguage { get; private set; }
    /// <summary>The setting before the pick, so a switch refused at the hand-off can put it back.</summary>
    public string? LanguageBefore { get; private set; }

    private string? _pickedSourcePath;
    private IReadOnlyList<PaletteColor> _palette = Array.Empty<PaletteColor>();

    /// <summary>Set while a leftover-folder copy or removal is in flight, and checked by every
    /// leftover action before it starts. Without it, Remove can be confirmed on the folder a copy is
    /// still reading: <c>Directory.Delete</c> races <c>File.Copy</c> and the user ends up with a
    /// partial copy AND a deleted source — the one way this section can lose data outright, sitting
    /// right on the "save a copy, then remove" flow it invites.</summary>
    /// <para>STATIC, and that is the point. As an instance field the guard died with the dialog: close
    /// Settings mid-copy, reopen it, and a fresh instance starts at false, so Remove on the folder
    /// still being copied passed every check — Directory.Exists true, StillLeftoverAsync true — and
    /// raced it anyway. That path was MORE reachable than the one the flag was added for, because the
    /// "Copying…" line went with the closed dialog, so the reopened Settings gave no signal at all.
    /// One Settings dialog exists at a time in a single-window app, so static is the right scope.</para>
    private static bool _leftoverBusy;

    /// <summary>What <see cref="_leftoverBusy"/> is busy with, so the refusal names it instead of
    /// guessing. Static for the same reason the flag is.</summary>
    private static LeftoverWork _leftoverBusyWhat;

    private enum LeftoverWork { Copying, Removing }

    /// <summary>The refusal while a copy or a remove runs: one whole sentence for each kind of work.</summary>
    private static string LeftoverBusyText() => _leftoverBusyWhat switch
    {
        LeftoverWork.Copying => Loc.Get("Settings_LeftoverBusyCopying"),
        _ => Loc.Get("Settings_LeftoverBusyRemoving"),
    };

    /// <summary>True when the user applied a change that needs to flow back to the main shell
    /// (avatar swap → icon refresh, theme add → dropdown refresh). Nexus + backdrop changes flow
    /// through their own notification paths and don't need this flag.</summary>
    public bool Changed { get; private set; }

    /// <summary>True when the user clicked "Reset launcher…". MainWindow.OnSettings checks this
    /// after ShowAsync() returns and opens SafeClearDialog if set — avoids nesting two
    /// ContentDialogs simultaneously, which is fragile in WinUI 3.</summary>
    public bool OpenSafeClearRequested { get; private set; }

    /// <summary>True when a profile restore actually wrote something. Separate from
    /// <see cref="Changed"/> because that one refreshes the theme list and the title-bar icon, and a
    /// restore needs the MOD LIST re-read instead — the files under it just changed.</summary>
    public bool RestoreHappened { get; private set; }

    /// <summary>Set when the user clicks "Restore" on a restore-point row. MainWindow.OnSettings
    /// reads this after ShowAsync() returns and shows the confirm + performs the restore — same
    /// flag-then-hide pattern used by OpenSafeClearRequested, no nested ContentDialog.</summary>
    public string? RestoreRequestedTimestamp { get; private set; }

    /// <summary>Set when the user clicks "Delete" on a restore-point row. MainWindow.OnSettings
    /// reads this after ShowAsync() returns and shows the confirm + deletes — same pattern.</summary>
    public string? DeleteRequestedTimestamp { get; private set; }

    /// <summary>Set when the user clicks "Connect Nexus account". The OAuth flow opens a browser and (on a
    /// first-ever connect) shows the consent dialog — neither can be nested under this ContentDialog, so we
    /// hand off: MainWindow.OnSettings runs <c>ViewModel.ConnectNexusAsync()</c> after this dialog closes.</summary>
    public bool ConnectNexusRequested { get; private set; }

    /// <summary>
    /// Write one file holding every game's mods, saves and settings.
    ///
    /// <para><b>Reads only.</b> Nothing on this machine is touched, which is what lets this ship
    /// before any restore path exists — and keeps the half that can hurt you out of the first
    /// release.</para>
    ///
    /// <para>Snapshot history is opt-in. On a real 12-game profile it was 446 MB of a 482 MB launcher
    /// data total: backups of backups, and rarely what anyone needs on a new machine.</para>
    /// </summary>
    private async void OnCreateProfileArchive(object sender, RoutedEventArgs e)
    {
        var builder = App.AppHost.Services.GetRequiredService<Services.ProfileArchiveBuilder>();
        try
        {
            var picker = new FileSavePicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeChoices.Add(Loc.Get("Settings_ArchiveFileType"), new List<string> { ProfileArchive.Extension });
            picker.SuggestedFileName = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"626-profile-{DateTime.Now:yyyyMMdd}"); // not-prose: file name
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            var withHistory = ArchiveIncludeHistoryCheck.IsChecked == true;
            ArchiveCreateButton.IsEnabled = false;
            ArchiveStatusText.Text = Loc.Get("Settings_ArchiveLooking");

            // Gathering walks every game's mods and the write copies gigabytes. Both belong off the
            // UI thread, and the per-game callback is what stops a four-minute operation looking hung.
            var progress = new Progress<string>(name => ArchiveStatusText.Text = Loc.Format("Settings_ArchivePacking", name));
            var version = System.Reflection.Assembly.GetExecutingAssembly()
                                .GetName().Version?.ToString() ?? "0.0.0";

            var manifest = await Task.Run(() =>
            {
                var sources = builder.Gather(n => ((IProgress<string>)progress).Report(n));
                return ProfileArchive.Create(sources, file.Path, DateTime.UtcNow, version, withHistory);
            });

            // Whole sentences, joined with a space. The file count is its own counted phrase (an L6 carry).
            var sentences = new List<string>
            {
                Loc.Plural("Settings_ArchiveBackedUp", manifest.Games.Count,
                    Loc.Plural("Settings_FileCount", manifest.TotalFiles), Human(manifest.TotalBytes)),
            };
            if (!withHistory) sentences.Add(Loc.Get("Settings_ArchiveHistoryLeftOut"));
            if (manifest.Excluded.Count > 0)
                sentences.Add(Loc.Plural("Settings_ArchiveSignInLeftOut", manifest.Excluded.Count));
            var carries = ModManager.Core.Transport.PersonalDataScan.MessageFor(manifest.Notices);
            if (carries.Length > 0) sentences.Add(carries);

            ArchiveStatusText.Text = CoreText.Sentences([.. sentences]);
        }
        catch (Exception ex) { ArchiveStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
        finally { ArchiveCreateButton.IsEnabled = true; }
    }

    /// <summary>
    /// Open a backup, say what is in it, and — once you have read that — put chosen parts of it back.
    ///
    /// <para>The reading came first and shipped on its own, which is why the acting hangs off it here
    /// rather than sitting behind a button of its own. Nothing is written until parts are ticked and
    /// the confirm is pressed; the report is still the whole screen until then.</para>
    ///
    /// <para>A Flyout rather than a dialog for the reason the saves panel found: Settings IS a
    /// ContentDialog and WinUI allows only one at a time per XamlRoot.</para>
    /// </summary>
    private async void OnInspectProfileArchive(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.Desktop };
            picker.FileTypeFilter.Add(ProfileArchive.Extension);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            ArchiveStatusText.Text = Loc.Get("Settings_ArchiveReading");
            var manifest = await Task.Run(() => ProfileArchive.ReadManifest(file.Path));
            if (manifest is null)
            {
                ArchiveStatusText.Text = Loc.Get("Settings_ArchiveNotBackup");
                return;
            }

            var svc = App.AppHost.Services.GetRequiredService<LauncherService>();
            var installed = await Task.Run(() => InstalledModsByGame(svc));
            var report = ProfileInspector.Inspect(manifest, installed);

            ArchiveStatusText.Text = report.Headline;
            ShowArchiveReport(sender as FrameworkElement ?? ArchiveInspectButton, report, file.Path);
        }
        catch (Exception ex) { ArchiveStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    /// <summary>What this machine has, per game. A game ABSENT from the map is not registered here;
    /// present-with-nothing means registered with no mods. The report needs both.</summary>
    private static Dictionary<string, IReadOnlyCollection<string>> InstalledModsByGame(LauncherService svc)
    {
        var map = new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in svc.LoadRegistry().Games)
        {
            var names = new List<string>();
            try { names.AddRange(ModManager.Core.Scanner.ListClassified(ModManager.Core.Scanner.GameContext(g)).Select(m => m.Name)); }
            catch { /* an unreadable game is still REGISTERED, which is the fact that matters here */ }
            map[g.Id] = names;
        }
        return map;
    }

    private void ShowArchiveReport(FrameworkElement anchor, ProfileReport report, string archivePath)
    {
        var res = Application.Current.Resources;
        var panel = new StackPanel { Spacing = 10, MaxWidth = 460 };

        panel.Children.Add(new TextBlock
        {
            Text = Loc.Get("Settings_ArchiveReportTitle"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        var head = new TextBlock { Text = report.Headline, TextWrapping = TextWrapping.Wrap };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(head, "ArchiveReportHeadline"); // not-prose: AutomationId
        panel.Children.Add(head);

        // Ticked per game, per part. Only games this machine actually has get boxes - there is
        // nowhere to put a game's files until the game itself is registered here.
        var picks = new List<(string GameId, RestoreParts Part, CheckBox Box)>();

        // Games whose saves the launcher may not write (EA cloud sync, SaveWritePolicy) are offered no
        // Saves box: a ticked box would read as a promise the restore then quietly breaks.
        var registered = App.AppHost.Services.GetRequiredService<LauncherService>().LoadRegistry().Games
            .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        // Games this machine does not have yet. Nothing can be restored for them - but their contents
        // can be KEPT, so the backup file itself does not have to stay findable for a week while Steam
        // downloads. Nothing is resolved now; a game can come back on a different drive.
        var holds = new List<(string GameId, CheckBox Box)>();

        void Section(string title, IReadOnlyList<ModManager.Core.Transport.ProfileGameReport> games, string id,
                     bool offerRestore = false, bool offerHold = false)
        {
            if (games.Count == 0) return;
            var heading = new TextBlock
            {
                Text = title,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 6, 0, 0),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(heading, id);
            panel.Children.Add(heading);

            // The ids go on the TEXT, never on the panels holding it. A StackPanel is not a
            // control-view element and never reaches the tree an agent walks - the same trap as
            // putting an id on a Border, which .claude/rules/automation-ids.md names explicitly. The
            // first cut of this put them on the rows and a UIA walk found zero of them.
            var list = new StackPanel { Spacing = 4 };
            foreach (var g in games)
            {
                var row = new StackPanel { Spacing = 1 };

                var gameName = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(g.Game.Game.Name) ? g.Game.Game.Id : g.Game.Game.Name!,
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(gameName, $"ArchiveGame.{g.Game.Game.Id}"); // not-prose: AutomationId
                row.Children.Add(gameName);

                var detail = new TextBlock
                {
                    Text = ProfileReportText.DetailFor(g),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme resource key
                    FontSize = 12,
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(detail, $"ArchiveGameDetail.{g.Game.Game.Id}"); // not-prose: AutomationId
                row.Children.Add(detail);

                if (offerRestore)
                {
                    var parts = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 12,
                        Margin = new Thickness(0, 2, 0, 4),
                    };

                    // A part is only offered when the backup HOLDS it. A ticked box for something the
                    // file does not carry reads as a promise, and the run would quietly do nothing.
                    void Part(string label, Func<string, string> name, RestoreParts part, bool present)
                    {
                        if (!present) return;
                        var box = new CheckBox { Content = label, IsChecked = true, MinWidth = 0 };
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(
                            box, $"ArchiveRestorePart.{g.Game.Game.Id}.{part.ToString().ToLowerInvariant()}"); // not-prose: AutomationId
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                            box, name(g.Game.Game.Name ?? g.Game.Game.Id));
                        parts.Children.Add(box);
                        picks.Add((g.Game.Game.Id, part, box));
                    }

                    var savesRefused = g.Game.SaveIncluded
                        && registered.TryGetValue(g.Game.Game.Id, out var local)
                        && SaveWritePolicy.Refusal(local) is not null;
                    Part(Loc.Get("Settings_ArchivePartSaves"), n => Loc.Format("Settings_ArchivePartSavesFor", n), RestoreParts.Saves, g.Game.SaveIncluded && !savesRefused);
                    Part(Loc.Get("Settings_ArchivePartMods"), n => Loc.Format("Settings_ArchivePartModsFor", n), RestoreParts.Mods, g.Game.ModFileCount > 0);
                    Part(Loc.Get("Settings_ArchivePartSettings"), n => Loc.Format("Settings_ArchivePartSettingsFor", n), RestoreParts.Settings, g.Game.DataFileCount > 0);

                    if (parts.Children.Count > 0) row.Children.Add(parts);
                    if (savesRefused)
                    {
                        var kept = new TextBlock
                        {
                            Text = Loc.Get("Settings_ArchiveSavesKept"),
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme resource key
                            FontSize = 12,
                        };
                        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(kept, $"ArchiveSavesKept.{g.Game.Game.Id}"); // not-prose: AutomationId
                        row.Children.Add(kept);
                    }
                }
                else if (offerHold)
                {
                    var box = new CheckBox
                    {
                        Content = Loc.Get("Settings_ArchiveHoldBox"),
                        IsChecked = false,
                        MinWidth = 0,
                        Margin = new Thickness(0, 2, 0, 4),
                    };
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(
                        box, $"ArchiveHold.{g.Game.Game.Id}"); // not-prose: AutomationId
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                        box, Loc.Format("Settings_ArchiveHoldBoxName", g.Game.Game.Name ?? g.Game.Game.Id));
                    row.Children.Add(box);
                    holds.Add((g.Game.Game.Id, box));
                }

                list.Children.Add(row);
            }
            panel.Children.Add(list);
        }

        Section(Loc.Get("Settings_ArchiveSectionHere"), report.Here, "ArchiveGamesHere", offerRestore: true); // not-prose: AutomationId
        Section(Loc.Get("Settings_ArchiveSectionNotHere"), report.NotHere, "ArchiveGamesNotHere", offerHold: true); // not-prose: AutomationId

        // What was deliberately left out, and what it carries about its owner. Both were decided when
        // the archive was written; this is where somebody finally reads them.
        var left = report.ExcludedByReason;
        if (left.Count > 0)
        {
            var bits = new List<string>();
            // One counted-phrase key per item, joined with ", " below (the join is an L6 carry).
            if (left.TryGetValue("credential", out var c)) // not-prose: exclusion reason key
                bits.Add(Loc.Plural("Settings_ArchiveLeftCredential", c));
            if (left.TryGetValue("character", out var ch)) // not-prose: exclusion reason key
                bits.Add(Loc.Plural("Settings_ArchiveLeftCharacter", ch));
            if (left.TryGetValue("personal", out var p)) // not-prose: exclusion reason key
                bits.Add(Loc.Plural("Settings_ArchiveLeftPersonal", p));
            if (bits.Count > 0)
            {
                var tb = new TextBlock
                {
                    Text = Loc.Format("Settings_ArchiveLeftOut", CoreText.List(bits, ListKind.Plain)),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme resource key
                    Margin = new Thickness(0, 6, 0, 0),
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(tb, "ArchiveReportExcluded"); // not-prose: AutomationId
                panel.Children.Add(tb);
            }
        }

        var carries = ModManager.Core.Transport.PersonalDataScan.MessageFor(report.Manifest.Notices);
        if (carries.Length > 0)
            panel.Children.Add(new TextBlock
            {
                Text = carries,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme resource key
            });

        // ---- putting it back -------------------------------------------------------------------
        // Below everything the file says about itself, because reading comes before acting and the
        // order on the screen is the order of the decision.
        if (picks.Count > 0)
        {
            panel.Children.Add(new Border
            {
                Height = 1,
                Background = (Microsoft.UI.Xaml.Media.Brush)res["ThemeBorder"], // not-prose: theme resource key
                Margin = new Thickness(0, 10, 0, 4),
            });

            panel.Children.Add(new TextBlock
            {
                Text = Loc.Get("Settings_ArchiveNothingDeletes"),
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeInkDim"], // not-prose: theme resource key
                FontSize = 12,
            });

            var status = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 2, 0, 0),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(status, "ArchiveRestoreStatus"); // not-prose: AutomationId

            // Outlined danger at the entry, per .claude/rules/vsm-danger-buttons.md - filled danger is
            // sanctioned only inside a confirm, and Settings IS a ContentDialog so a second one cannot
            // open over it. The confirm is therefore the button's own second press: it names the count
            // it is about to act on, so an accidental first click cannot become an overwrite.
            var restore = new Button
            {
                Content = Loc.Get("Settings_ArchivePutBack"),
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)res["ThemeDanger"], // not-prose: theme resource key
                Foreground = (Microsoft.UI.Xaml.Media.Brush)res["ThemeDanger"], // not-prose: theme resource key
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 6, 0, 0),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(restore, "ArchiveRestoreButton"); // not-prose: AutomationId
            // Outlined danger loses its foreground and border to the PointerOver state unless the
            // state keys are element-scoped with the live brushes. Same helper the leftovers row uses.
            Services.DialogTheming.KeepDangerOutlined(restore);

            var armed = false;
            restore.Click += async (_, _) =>
            {
                var chosen = picks.Where(p => p.Box.IsChecked == true).ToList();
                if (chosen.Count == 0)
                {
                    armed = false;
                    restore.Content = Loc.Get("Settings_ArchivePutBack");
                    status.Visibility = Visibility.Visible;
                    status.Text = Loc.Get("Settings_ArchiveNothingTicked");
                    return;
                }

                if (!armed)
                {
                    armed = true;
                    var n = chosen.Select(c => c.GameId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                    restore.Content = Loc.Plural("Settings_ArchiveConfirmOverwrite", n);
                    return;
                }

                armed = false;
                restore.Content = Loc.Get("Settings_ArchivePutBack");
                await PutBackAsync(archivePath, chosen, status, restore);
            };

            // Changing what is ticked disarms it. Otherwise a confirm could act on a different set
            // than the one it named.
            foreach (var (_, _, box) in picks)
            {
                void Disarm(object _, RoutedEventArgs __)
                {
                    if (!armed) return;
                    armed = false;
                    restore.Content = Loc.Get("Settings_ArchivePutBack");
                }
                box.Checked += Disarm;
                box.Unchecked += Disarm;
            }

            panel.Children.Add(restore);
            panel.Children.Add(status);
        }
        else
        {
            panel.Children.Add(new TextBlock
            {
                Text = Loc.Get("Settings_ArchiveNoGamesHere"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 0),
            });
        }

        // ---- holding, for the games that are not here yet -----------------------------------------
        // Separate verb, separate button. Restoring writes into a game folder; holding writes only
        // into the launcher's own, and needs no confirm because nothing on the machine changes.
        if (holds.Count > 0)
        {
            var holdStatus = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 2, 0, 0),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(holdStatus, "ArchiveHoldStatus"); // not-prose: AutomationId

            var hold = new Button { Content = Loc.Get("Settings_ArchiveHoldButton"), Margin = new Thickness(0, 6, 0, 0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(hold, "ArchiveHoldButton"); // not-prose: AutomationId
            hold.Click += async (_, _) =>
            {
                var chosen = holds.Where(h => h.Box.IsChecked == true).Select(h => h.GameId).ToList();
                holdStatus.Visibility = Visibility.Visible;
                if (chosen.Count == 0)
                {
                    holdStatus.Text = Loc.Get("Settings_ArchiveNothingHeld");
                    return;
                }

                hold.IsEnabled = false;
                holdStatus.Text = Loc.Get("Settings_ArchiveKeeping");
                try
                {
                    var svc = App.AppHost.Services.GetRequiredService<HeldBackupsService>();
                    var kept = 0;
                    long bytes = 0;
                    await Task.Run(() =>
                    {
                        foreach (var id in chosen)
                        {
                            // One failure must not cost the other eleven. A game that cannot be held
                            // is named in the count, not thrown out of the loop.
                            try { bytes += new System.IO.FileInfo(svc.Hold(archivePath, id)).Length; kept++; }
                            catch { }
                        }
                    });

                    holdStatus.Text = kept == 0
                        ? Loc.Get("Settings_ArchiveNothingKept")
                        : CoreText.Sentences(
                            Loc.Plural("Settings_ArchiveKept", kept, ProfileReportText.Human(bytes)),
                            Loc.Get("Settings_ArchiveKeptNext"),
                            Loc.Get("Settings_ArchiveKeptClose"));
                }
                catch (Exception ex) { holdStatus.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
                finally { hold.IsEnabled = true; }
            };

            panel.Children.Add(hold);
            panel.Children.Add(holdStatus);
        }

        var scroller = new ScrollViewer { Content = panel, MaxHeight = 420, Padding = new Thickness(0, 0, 12, 0) };
        // Same popup gap as the leftovers confirm: a Flyout roots its own tree, so the brushes merged
        // into this dialog never reach the controls inside it.
        Services.DialogTheming.Apply(scroller);
        new Flyout { Content = scroller }.ShowAt(anchor);
    }

    /// <summary>
    /// Run the restore for what was ticked.
    ///
    /// <para><b>Every path is resolved HERE, from the registry, now.</b> The archive records what a
    /// game HAD, never where it lived — a fresh install has a different Steam library, a different
    /// drive and different folders, and reusing the recorded path is how a restore writes into
    /// somebody else's machine layout.</para>
    ///
    /// <para>Mod locations are passed by NAME so each mod goes back to the folder it came from. A game
    /// can keep mods in more than one place, and the primary is not always the right answer.</para>
    /// </summary>
    private async Task PutBackAsync(
        string archivePath,
        IReadOnlyList<(string GameId, RestoreParts Part, CheckBox Box)> chosen,
        TextBlock status,
        Button button)
    {
        var wanted = new Dictionary<string, RestoreParts>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, part, _) in chosen)
            wanted[id] = wanted.TryGetValue(id, out var have) ? have | part : part;

        var svc = App.AppHost.Services.GetRequiredService<LauncherService>();
        var games = svc.LoadRegistry().Games.ToDictionary(g => g.Id, StringComparer.OrdinalIgnoreCase);

        var requests = new List<RestoreRequest>();
        var unresolved = new List<string>();
        foreach (var (id, parts) in wanted)
        {
            if (!games.TryGetValue(id, out var game)) { unresolved.Add(id); continue; }

            ModManager.Core.GameContext ctx;
            try { ctx = ModManager.Core.Scanner.GameContext(game); }
            catch { unresolved.Add(id); continue; }

            requests.Add(new RestoreRequest(
                id,
                SaveWritePolicy.Permitted(game, parts),   // never saves the launcher may not write (EA cloud sync)
                SaveDir: string.IsNullOrEmpty(game.SaveDir) ? null : game.SaveDir,
                ModDir: ctx.Locations.Count > 0 ? ctx.Locations[0].Abs : null,
                DataDir: ctx.DataDir,
                SnapshotsDir: ctx.SavesDir)
            {
                ModDirsByLocation = ctx.Locations.ToDictionary(
                    l => l.Name, l => l.Abs, StringComparer.OrdinalIgnoreCase),
            });
        }

        button.IsEnabled = false;
        status.Visibility = Visibility.Visible;
        status.Text = Loc.Get("Settings_ArchivePuttingBack");
        try
        {
            var probe = new GameProcessProbe();

            // Fails CLOSED both ways: a game the registry no longer knows counts as running, and the
            // probe's own enumeration failure propagates for Core to catch as the same answer. A
            // folder changed under a live game is silently undone on exit.
            var result = await Task.Run(() => ProfileRestore.Restore(
                archivePath, requests,
                gameId => !games.TryGetValue(gameId, out var g) || probe.AnyRunning(g)));

            var text = result.Summary;
            if (unresolved.Count > 0)
                text = CoreText.Sentences(text, Loc.Format("Settings_ArchiveUnresolved", unresolved.Count, CoreText.List(unresolved, ListKind.Plain)));
            status.Text = text;

            if (result.TotalFiles > 0) RestoreHappened = true;
        }
        catch (Exception ex) { status.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
        finally { button.IsEnabled = true; }
    }

    private static string Human(long bytes)
    {
        double v = bytes;
        var i = 0;
        while (v >= 1024 && i < 4) { v /= 1024; i++; }
        // A whole-value key per unit, so a language can put the unit where it belongs.
        return i switch
        {
            0 => Loc.Format("Settings_SizeB", v),
            1 => Loc.Format("Settings_SizeKB", v),
            2 => Loc.Format("Settings_SizeMB", v),
            3 => Loc.Format("Settings_SizeGB", v),
            _ => Loc.Format("Settings_SizeTB", v),
        };
    }

    // ============ Agent tool ============
    // Set up copies the packaged server out where Claude can run it; the launcher file existing IS the
    // set-up state (Core AgentToolInstall). Remove has no confirm: this is a ContentDialog already, and it
    // only deletes 626's own binaries.

    private void ShowAgentToolState()
    {
        var setUp = AgentToolService.IsSetUp;
        AgentToolSetUpButton.Visibility = setUp ? Visibility.Collapsed : Visibility.Visible;
        AgentToolSetUpButton.IsEnabled = AgentToolService.IsBundled;
        AgentToolReadyPanel.Visibility = setUp ? Visibility.Visible : Visibility.Collapsed;
        if (setUp)
        {
            AgentToolCommandBox.Text = ModManager.Core.AgentTool.AgentToolInstall.ClaudeCodeCommand(AgentToolService.LauncherPath);
            AgentToolJsonBox.Text = ModManager.Core.AgentTool.AgentToolInstall.ClaudeDesktopJson(AgentToolService.LauncherPath);
        }
        else if (!AgentToolService.IsBundled)
        {
            AgentToolStatusText.Text = Loc.Get("Settings_AgentToolNotBundled");
        }
    }

    private async void OnAgentToolSetUp(object sender, RoutedEventArgs e)
    {
        AgentToolSetUpButton.IsEnabled = false;
        AgentToolStatusText.Text = Loc.Get("Settings_AgentToolSettingUp");
        var r = await Task.Run(AgentToolService.SetUp);
        AgentToolStatusText.Text = r.Message;
        ShowAgentToolState();
    }

    private async void OnAgentToolRemove(object sender, RoutedEventArgs e)
    {
        if (sender is Control c) c.IsEnabled = false;
        AgentToolStatusText.Text = Loc.Get("Settings_AgentToolRemoving");
        var r = await Task.Run(AgentToolService.Remove);
        if (sender is Control c2) c2.IsEnabled = true;
        AgentToolStatusText.Text = r.Message;
        ShowAgentToolState();
    }

    private void OnAgentToolCopyCommand(object sender, RoutedEventArgs e) => CopyAgentToolText(AgentToolCommandBox.Text, Loc.Get("Settings_AgentToolCommandCopied"));
    private void OnAgentToolCopyJson(object sender, RoutedEventArgs e) => CopyAgentToolText(AgentToolJsonBox.Text, Loc.Get("Settings_AgentToolJsonCopied"));

    private void CopyAgentToolText(string text, string done)
    {
        var pkg = new Windows.ApplicationModel.DataTransfer.DataPackage();
        pkg.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pkg);
        AgentToolStatusText.Text = done;
    }

    /// <summary>The About credits are one sentence with a hole for each repository, so a translation can order
    /// them as its language needs. The names are not prose: each hole becomes a Hyperlink to its repository, in the
    /// order the holes appear in the sentence.</summary>
    private static readonly (string Name, string Url)[] CreditRepos =
    [
        ("BenGrn/EldenRingSaveCopier", "https://github.com/BenGrn/EldenRingSaveCopier"), // not-prose: repository name
        ("ClayAmore/ER-Save-Editor", "https://github.com/ClayAmore/ER-Save-Editor"), // not-prose: repository name
        ("alfizari/Elden-Ring-Save-Editor", "https://github.com/alfizari/Elden-Ring-Save-Editor"), // not-prose: repository name
    ];

    private static readonly Regex CreditHole = new(@"\{([0-2])\}", RegexOptions.Compiled);

    private void BuildCredits()
    {
        var text = Loc.Get("Settings_Credits");
        var pos = 0;
        foreach (Match hole in CreditHole.Matches(text))
        {
            if (hole.Index > pos) CreditsText.Inlines.Add(new Run { Text = text[pos..hole.Index] });
            var (name, url) = CreditRepos[int.Parse(hole.Groups[1].Value)];
            var link = new Hyperlink { NavigateUri = new Uri(url) };
            link.Inlines.Add(new Run { Text = name });
            CreditsText.Inlines.Add(link);
            pos = hole.Index + hole.Length;
        }
        if (pos < text.Length) CreditsText.Inlines.Add(new Run { Text = text[pos..] });
    }

    public SettingsDialog(IntPtr hwnd, AvatarService avatars, ThemeService themes, AppSettingsService appSettings, MainViewModel vm,
        bool focusLanguage = false)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        _hwnd = hwnd;
        _avatars = avatars;
        _themes = themes;
        _appSettings = appSettings;
        _vm = vm;
        _rp = App.AppHost.Services.GetRequiredService<RestorePointService>();

        BuildCredits();

        ShowAgentToolState();

        DeriveThemeCheck.Checked   += (_, _) => ThemeNameBox.Visibility = Visibility.Visible;
        DeriveThemeCheck.Unchecked += (_, _) => ThemeNameBox.Visibility = Visibility.Collapsed;

        // Seed the preview. With an avatar set it shows theirs; without one it shows the launcher's
        // OWN icon, because an empty square next to "Pick image…" does not say what the control does.
        // MainViewModel.AppIconSource already answers "user's, else bundled" for the title bar - reuse
        // it rather than writing a second rule that can drift from it.
        if (_avatars.HasAvatar)
        {
            PreviewImage.Source = new BitmapImage(new Uri(_avatars.AvatarPngPath));
            FileLabel.Text = Loc.Get("Settings_AvatarCurrent");
            RemoveButton.Visibility = Visibility.Visible;
        }
        else
        {
            try { PreviewImage.Source = new BitmapImage(new Uri(vm.AppIconSource)); }
            catch { /* a missing bundled icon leaves the box empty, exactly as before */ }
            FileLabel.Text = Loc.Get("Settings_AvatarLauncherIcon");
        }

        // Seed the backdrop dropdown to the currently-saved value. The flag suppresses the initial
        // SelectionChanged firing as a "user action" — we only apply on actual user changes.
        BackdropBox.SelectedIndex = _appSettings.Backdrop switch
        {
            WindowBackdropKind.Mica    => 1,
            WindowBackdropKind.Acrylic => 2,
            _                          => 0,
        };
        _suppressBackdropChange = false;

        SeedLanguage(focusLanguage);

        // Seed the auto-check-for-mod-updates toggle from the saved setting (default on).
        AutoCheckModUpdatesCheck.IsChecked = _appSettings.AutoCheckModUpdates;

        // Seed the close-to-tray toggle (default off).
        CloseToTrayCheck.IsChecked = _appSettings.CloseToTray;

        // Seed the keep-plugins-updated toggle.

        // Seed the Nexus section. Re-validate the stored key first (offline-safe) so the account
        // name + premium tag are current before we render the banner.
        _ = InitializeNexusSectionAsync();

        // Seed the About → Installed tools list. Pure file-read, fast — fine on the UI thread.
        RefreshRestorePoints();

        // The leftovers list is NOT that: it walks every holding folder's whole tree. Fire and let it
        // land, so Settings opens at the speed of the dialog rather than the speed of the disk.
        _ = LoadLeftoversAsync();
    }



    private static string GetUrlForFramework(string frameworkId)
        => KnownFramework.Catalog.FirstOrDefault(f => f.FrameworkId == frameworkId)?.GetUrl ?? "";





    private void OnShowTipsAgain(object sender, RoutedEventArgs e)
        => App.AppHost.Services.GetRequiredService<Services.HintsService>().Reset();

    private void SeedLanguage(bool focus)
    {
        _languages = LanguageApply.Available();
        if (_languages.Count < 2) { LanguagePanel.Visibility = Visibility.Collapsed; return; }
        LanguageBefore = _appSettings.Language;

        var follow = new ComboBoxItem { Content = Loc.Get("Settings_LanguageFollowWindows"), Tag = "" };
        AutomationProperties.SetAutomationId(follow, "SettingsLanguageItem.follow-windows"); // not-prose: automation id
        SettingsLanguage.Items.Add(follow);
        foreach (var tag in _languages)
        {
            // Named in its own language, and marked as that language for a screen reader.
            var item = new ComboBoxItem { Content = UiLanguage.NativeName(tag), Tag = tag, Language = tag };
            AutomationProperties.SetAutomationId(item, "SettingsLanguageItem." + tag); // not-prose: automation id
            SettingsLanguage.Items.Add(item);
        }
        SelectLanguageItem(LanguageChange.PickerSelection(LanguageBefore, _languages));
        _suppressLanguageChange = false;

        ShowLanguageBusy();
        _vm.PropertyChanged += OnVmBusyChanged;
        Closed += (_, _) => _vm.PropertyChanged -= OnVmBusyChanged;
        if (focus)
            Opened += (_, _) =>
            {
                LanguagePanel.StartBringIntoView();
                SettingsLanguage.Focus(FocusState.Programmatic);
            };
    }

    private void OnVmBusyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsBusy)) DispatcherQueue.TryEnqueue(ShowLanguageBusy);
    }

    private void SelectLanguageItem(string tag)
    {
        _suppressLanguageChange = true;
        SettingsLanguage.SelectedItem = SettingsLanguage.Items.OfType<ComboBoxItem>()
            .First(i => string.Equals((string)i.Tag, tag, StringComparison.Ordinal));
        _suppressLanguageChange = false;
    }

    // A dialog or an operation awaiting a delegate holds this window's XamlRoot, so a swap mid-operation would strand
    // it. The picker waits, and says why.
    private void ShowLanguageBusy()
    {
        var busy = _vm.IsBusy;
        SettingsLanguage.IsEnabled = !busy;
        SettingsLanguageBusy.Text = busy ? Loc.Get("Settings_LanguageBusy") : "";
        SettingsLanguageBusy.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageChange) return;
        if (SettingsLanguage.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        string? setting = tag.Length == 0 ? null : tag;
        var decision = LanguageChange.Decide(setting, CultureInfo.CurrentUICulture.Name, _vm.IsBusy,
            LanguageApply.WindowsLanguages(), _languages);
        switch (decision.Kind)
        {
            case LanguageChangeKind.Busy:
                SelectLanguageItem(LanguageChange.PickerSelection(LanguageBefore, _languages));
                ShowLanguageBusy();
                return;
            case LanguageChangeKind.WriteOnly:
                _appSettings.SetLanguage(setting);
                LanguageBefore = setting;
                return;
            default:
                _appSettings.SetLanguage(setting);
                RequestedLanguage = setting;
                LanguageChangeRequested = true;
                Hide();
                return;
        }
    }

    private void OnBackdropChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressBackdropChange) return;
        if (BackdropBox.SelectedItem is not ComboBoxItem item || item.Tag is not string tag) return;
        var kind = tag switch
        {
            "mica"    => WindowBackdropKind.Mica, // not-prose: backdrop id
            "acrylic" => WindowBackdropKind.Acrylic, // not-prose: backdrop id
            _         => WindowBackdropKind.Solid,
        };
        _appSettings.SetBackdrop(kind);
        // The MainWindow listens to AppSettingsService.BackdropChanged and re-applies the backdrop.
    }

    private async Task InitializeNexusSectionAsync()
    {
        if (_vm.NexusConnected) await _vm.RefreshNexusAsync();
        RefreshNexusUi();
    }

    /// <summary>Render the Nexus section based on the current connection + configuration state. Called on
    /// dialog open and after every Connect/Disconnect action. Secure OAuth sign-in — no key to paste. In
    /// the dark window (client_id not delivered yet) the Connect button is disabled with a "finalizing" note.</summary>
    private void RefreshNexusUi()
    {
        if (_vm.NexusConnected)
        {
            NexusConnectedBanner.Visibility = Visibility.Visible;
            NexusConnectedText.Text = Loc.Format("Settings_NexusConnectedAs", _vm.NexusAccountLine);
            NexusExplainer.Text = Loc.Get("Settings_NexusExplainerConnected");
            NexusConnectButton.Content = Loc.Get("Settings_NexusSwitchAccount");
            NexusDisconnectButton.Visibility = Visibility.Visible;
        }
        else
        {
            NexusConnectedBanner.Visibility = Visibility.Collapsed;
            NexusExplainer.Text = Loc.Get("Settings_NexusExplainerSignedOut");
            NexusConnectButton.Content = Loc.Get("Settings_NexusConnectAccount");
            NexusDisconnectButton.Visibility = Visibility.Collapsed;
        }

        // Dark window: the OAuth client_id hasn't been delivered yet — connecting isn't possible, so disable
        // the button and explain instead of letting the user hit a dead end.
        var configured = _vm.NexusSignInConfigured;
        NexusConnectButton.IsEnabled = configured;
        NexusConnectSublabel.Text = Loc.Get("Settings_NexusFinalizing");
        NexusConnectSublabel.Visibility = configured ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>"Connect Nexus account" — hands off to the shell. The OAuth flow opens a browser and (on a
    /// first-ever connect) shows the consent dialog; neither can nest under this ContentDialog, so we flag +
    /// close and MainWindow.OnSettings runs <c>ViewModel.ConnectNexusAsync()</c> once this dialog is closed.</summary>
    private void OnNexusConnect(object sender, RoutedEventArgs e)
    {
        ConnectNexusRequested = true;
        Hide();
    }

    private void OnNexusDisconnect(object sender, RoutedEventArgs e)
    {
        _vm.DisconnectNexus();
        StatusText.Text = Loc.Get("Settings_NexusDisconnected");
        RefreshNexusUi();
    }

    /// <summary>Persist the auto-check-for-mod-updates preference immediately on toggle (no Apply
    /// needed — it mirrors the backdrop dropdown's apply-on-change behavior).</summary>
    private void OnAutoCheckModUpdatesToggled(object sender, RoutedEventArgs e)
        => _appSettings.SetAutoCheckModUpdates(AutoCheckModUpdatesCheck.IsChecked == true);

    private void OnCloseToTrayToggled(object sender, RoutedEventArgs e)
        => _appSettings.SetCloseToTray(CloseToTrayCheck.IsChecked == true);

    private async void OnPickImage(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        picker.FileTypeFilter.Add(".png"); // not-prose: file extension
        picker.FileTypeFilter.Add(".jpg"); // not-prose: file extension
        picker.FileTypeFilter.Add(".jpeg"); // not-prose: file extension
        picker.FileTypeFilter.Add(".bmp"); // not-prose: file extension
        picker.FileTypeFilter.Add(".gif"); // not-prose: file extension
        picker.FileTypeFilter.Add(".webp"); // not-prose: file extension
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        _pickedSourcePath = file.Path;
        FileLabel.Text = System.IO.Path.GetFileName(file.Path);

        try
        {
            // Decode + sample at 64×64 for palette extraction (fast, plenty of signal).
            var (_, rgba64) = await AvatarService.ResizeToSquareAsync(file.Path, 64);
            _palette = PaletteExtractor.Extract(rgba64, 64, 64, k: 5);
            PreviewImage.Source = new BitmapImage(new Uri(file.Path));
            RenderPaletteStrip();
            StatusText.Text = "";
        }
        catch (Exception ex)
        {
            StatusText.Text = Loc.Format("Settings_ImageReadFailed", ex.Message);
        }
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        _avatars.Delete();
        Changed = true;
        Hide();
    }

    private async void OnApply(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var hasPick    = !string.IsNullOrEmpty(_pickedSourcePath);
        var wantsIcon  = UseAsIconCheck.IsChecked == true;
        var wantsTheme = DeriveThemeCheck.IsChecked == true && _palette.Count > 0;

        // Nothing semantically requested: no new pick, no existing avatar to clear, no theme to save.
        if (!hasPick && !wantsTheme && (!_avatars.HasAvatar || wantsIcon)) return;

        var deferral = args.GetDeferral();
        try
        {
            // Icon flow. "Use this image as the launcher's icon" is the END STATE the user wants:
            //   - Checked + new image picked → set the avatar to the picked image.
            //   - Unchecked + avatar exists  → revert to the bundled icon (delete the saved avatar).
            //   - Unchecked + no avatar      → no-op.
            //   - Checked + no new pick      → keep whatever's already set (no-op).
            if (wantsIcon && hasPick)
                await _avatars.ImportAsync(_pickedSourcePath!);
            else if (!wantsIcon && _avatars.HasAvatar)
                _avatars.Delete();

            if (wantsTheme)
            {
                var name = string.IsNullOrWhiteSpace(ThemeNameBox.Text) ? Loc.Get("Settings_ThemeFromAvatar") : ThemeNameBox.Text.Trim();
                var raw = PaletteToTheme.Derive(_palette, name);
                var json = SerializeRawTheme(raw);
                _themes.ImportUserTheme(json);
            }

            Changed = true;
        }
        catch (Exception ex)
        {
            // Cause framing, not bare exception text (F-062) — the user needs to know WHAT failed.
            StatusText.Text = Loc.Format("Settings_ApplyFailed", ex.Message);
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void RenderPaletteStrip()
    {
        PaletteStrip.Children.Clear();
        foreach (var p in _palette)
        {
            // Color-only information gets a VISIBLE text alternative (F-045): Rectangle has no
            // automation peer, so a UIA name on it announces nothing — the hex caption is the
            // honest fix (readable, keyboard-independent, and picked up by OCR-based AT too).
            var hex = $"#{p.R:X2}{p.G:X2}{p.B:X2}"; // not-prose: hex colour format
            var swatch = new Rectangle
            {
                Width = 48, Height = 32,
                RadiusX = 0, RadiusY = 0,
                Fill = new SolidColorBrush(Color.FromArgb(255, p.R, p.G, p.B)),
            };
            ToolTipService.SetToolTip(swatch, hex);
            var caption = new TextBlock
            {
                Text = hex,
                FontSize = 10,
                FontFamily = (FontFamily)Application.Current.Resources["MonoFontFamily"], // not-prose: resource key
                Foreground = (SolidColorBrush)Application.Current.Resources["ThemeInkDim"], // not-prose: resource key
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            PaletteStrip.Children.Add(new StackPanel { Spacing = 2, Children = { swatch, caption } });
        }
        PaletteEmpty.Visibility = _palette.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string SerializeRawTheme(RawTheme raw)
    {
        var pairs = raw.Tokens.Select(kv => $"\"{kv.Key}\":\"{kv.Value}\""); // not-prose: JSON on disk
        var bloom = raw.AccentBloom is null
            ? ""
            : $",\"accent_bloom\":{{\"blur\":{raw.AccentBloom.Blur},\"alpha\":{raw.AccentBloom.Alpha}}}"; // not-prose: JSON on disk
        return "{" + string.Join(",", pairs) + bloom + "}";
    }

    /// <summary>Populate the Settings → Restore points list from the service.</summary>
    private void RefreshRestorePoints()
    {
        var pts = _rp.ListRestorePoints();
        RestorePointsList.ItemsSource = pts
            .Select(p => new RestorePointRow(
                Timestamp: p.Timestamp,
                Detail: Loc.Format("Settings_RestorePointDetail", KindLabel(p.Kind), CoreText.List(p.GameNames, ListKind.Plain), FormatSize(p.TotalBytes)),
                Id: p.Timestamp))
            .ToList();
        NoRestorePointsText.Visibility = pts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>What made the restore point, in the player's words. Patch Day snapshots and the undo
    /// snapshot a restore takes first sit in the same list as Safe Clear points; without this they read
    /// identically. An unknown kind from a newer build still says something true.</summary>
    private static string KindLabel(string? kind) => kind switch
    {
        null => Loc.Get("Settings_KindSafeClear"),
        ModManager.Core.RestorePoints.RestorePointKinds.PatchDay => Loc.Get("Settings_KindPatchDay"),
        ModManager.Core.RestorePoints.RestorePointKinds.BeforeRestore => Loc.Get("Settings_KindBeforeRestore"),
        _ => Loc.Get("Settings_KindSnapshot"),
    };

    private static string FormatSize(long bytes)
    {
        const long GiB = 1L << 30;
        const long MiB = 1L << 20;
        return bytes >= GiB
            ? Loc.Format("Settings_SizeGBOneDecimal", bytes / (double)GiB)
            : Loc.Format("Settings_SizeMBWhole", bytes / (double)MiB);
    }

    /// <summary>Populate Settings → Folders left behind. The registry is read the same way every
    /// other loader in this file reads it — through LauncherService, never a cached field, so the
    /// list reflects what is registered right now.</summary>
    private async Task LoadLeftoversAsync()
    {
        List<LeftoverRow> rows;
        try
        {
            var svc = App.AppHost.Services.GetRequiredService<LauncherService>();
            var found = await Task.Run(() => LeftoverHoldings.Find(svc.LoadRegistry().Games));
            rows = found.Select(h => new LeftoverRow(h.Path, h.FolderName, DescribeLeftover(h))).ToList();
        }
        catch (Exception ex)
        {
            // "Nothing left over." and "couldn't look" are different answers, and only one of them is
            // something this code knows. Say which, and leave the empty state hidden rather than
            // asserting the folders are gone when the truth is that we could not check.
            LeftoverStatusText.Text = ModManager.Core.ErrorRemedy.Describe(
                ex, Loc.Get("Settings_LeftoverCheckFailed"));
            LeftoversList.ItemsSource = new List<LeftoverRow>();
            NoLeftoversText.Visibility = Visibility.Collapsed;
            return;
        }

        LeftoversList.ItemsSource = rows;
        NoLeftoversText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Is this path STILL a folder no registered game owns — asked now, off the same
    /// function that built the list?
    ///
    /// <para>Two things at once. The list can be minutes old, so between listing and confirming the
    /// user may have added the very game that owns this folder. And this is the first code in the app
    /// that permanently deletes something off <c>Find</c>'s output, so "this path came from a list we
    /// built earlier" is not a good enough reason to delete: re-establish the fact at the moment it
    /// matters.</para></summary>
    private static async Task<bool> StillLeftoverAsync(string path)
    {
        var svc = App.AppHost.Services.GetRequiredService<LauncherService>();
        return await Task.Run(() =>
        {
            var want = System.IO.Path.GetFullPath(path).TrimEnd(System.IO.Path.DirectorySeparatorChar);
            return LeftoverHoldings.Find(svc.LoadRegistry().Games).Any(h => string.Equals(
                System.IO.Path.GetFullPath(h.Path).TrimEnd(System.IO.Path.DirectorySeparatorChar),
                want, StringComparison.OrdinalIgnoreCase));
        });
    }

    /// <summary>Keep the row's outlined Remove button reading as danger through hover and press. The
    /// button is inside a DataTemplate, so there is no field to reach — Loaded is the hook. See
    /// <see cref="Services.DialogTheming.KeepDangerOutlined"/>.</summary>
    private void OnLeftoverRemoveLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) Services.DialogTheming.KeepDangerOutlined(b);
    }

    /// <summary>Names what is actually in there. A bare file count invites "it's only two files" on a
    /// folder whose two files are a profile and a mod somebody spent an evening on.</summary>
    private static string DescribeLeftover(LeftoverHolding h)
    {
        var names = CoreText.List(h.TopLevelNames.Take(4), ListKind.Plain);
        var what = h.TopLevelNames.Count == 0
            ? Loc.Get("Settings_LeftoverEmpty")
            : h.TopLevelNames.Count > 4
                ? Loc.Plural("Settings_LeftoverNamesAndMore", h.TopLevelNames.Count - 4, names)
                : names;
        return Loc.Plural("Settings_LeftoverDetail", h.FileCount, Human(h.Bytes), what);
    }

    /// <summary>Open the folder in Explorer. Looking costs nothing and answers the question the other
    /// two buttons ask you to answer — so it is first, and it is the only one that needs no confirm.</summary>
    private async void OnShowLeftover(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string path) return;
        var name = System.IO.Path.GetFileName(path);
        LeftoverStatusText.Text = "";

        if (!Directory.Exists(path))
        {
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverGone", name);
            await LoadLeftoversAsync();
            return;
        }

        try
        {
            // The Exists guard above is what makes this a folder-open. UseShellExecute on a path opens
            // Explorer only while the path IS a folder — if that name now belongs to a file, this runs
            // it instead.
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            LeftoverStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex, Loc.Format("Settings_LeftoverOpenFailed", name));
        }
    }

    /// <summary>
    /// Copy the folder somewhere the user picks.
    ///
    /// <para><b>The WHOLE folder, never a filtered subset.</b> Deciding for someone which parts of
    /// their own data are worth keeping is exactly the judgment this section exists to stop making —
    /// these folders hold profiles and settings as well as disabled mods.</para>
    /// </summary>
    private async void OnCopyLeftover(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string path) return;
        var name = System.IO.Path.GetFileName(path);
        LeftoverStatusText.Text = "";
        if (_leftoverBusy)
        {
            LeftoverStatusText.Text = LeftoverBusyText();
            return;
        }

        if (!Directory.Exists(path))
        {
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverGone", name);
            await LoadLeftoversAsync();
            return;
        }

        var picker = new FolderPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        picker.FileTypeFilter.Add("*");
        var dest = await picker.PickSingleFolderAsync();
        if (dest is null) return;

        var target = System.IO.Path.Combine(dest.Path, name);

        // Merging into an existing folder is not what "save a copy" was asked for: it overwrites file
        // by file, says nothing, and the success line would then claim nothing changed while a
        // previous backup was being replaced. Refuse and let the user pick.
        if (Directory.Exists(target))
        {
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverFolderExists", name);
            return;
        }

        _leftoverBusy = true;
        _leftoverBusyWhat = LeftoverWork.Copying;
        try
        {
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverCopying", name);
            // Copying gigabytes belongs off the UI thread — the status line above is what stops a
            // long copy looking hung.
            await Task.Run(() => CopyTree(path, target));
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverCopied", target);
        }
        catch (Exception ex)
        {
            LeftoverStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex, Loc.Format("Settings_LeftoverCopyFailed", name));
        }
        finally
        {
            // In a finally so a failed copy cannot wedge the section for the rest of the session.
            _leftoverBusy = false;
        }
    }

    /// <summary>Whole-tree copy. Each destination is built from that entry's path RELATIVE to the
    /// source root — the operation this is actually doing — rather than by cutting the root's text off
    /// the front of an absolute path, which is the same job done by string surgery and only holds for
    /// as long as the enumerator keeps handing back the exact prefix it was given.</summary>
    private static void CopyTree(string from, string to)
    {
        var root = System.IO.Path.GetFullPath(from);
        var dest = System.IO.Path.GetFullPath(to);

        // The picker can genuinely land inside the folder being copied. GetDirectories/GetFiles (not
        // the Enumerate* forms) materialise the whole tree before the first write, so this would not
        // run away — it would quietly write one nested duplicate of the folder into itself, which is
        // not the copy anybody asked for. Refuse instead.
        if (dest.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(dest, root, StringComparison.OrdinalIgnoreCase))
            throw new IOException(Loc.Get("Settings_LeftoverInsideItself"));

        Directory.CreateDirectory(dest);
        foreach (var dir in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(System.IO.Path.Combine(dest, System.IO.Path.GetRelativePath(root, dir)));
        foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            File.Copy(file, System.IO.Path.Combine(dest, System.IO.Path.GetRelativePath(root, file)), overwrite: true);
    }

    /// <summary>
    /// Remove one leftover folder, after a confirm that names it.
    ///
    /// <para><b>A Flyout, not a ContentDialog.</b> Settings IS a ContentDialog and WinUI 3 allows only
    /// one per XamlRoot — the same constraint OnRestorePoint and OnInspectProfileArchive already work
    /// around. The flyout is still a real confirm: it names the folder and the count it is about to
    /// delete, "Keep it" holds focus, and dismissing it (Esc, or clicking away) keeps the folder.</para>
    ///
    /// <para>One folder, one decision. There is deliberately no "remove all" and nothing preselected —
    /// this is the app's own delete path, so a wrong click has to be the user's, not ours.</para>
    /// </summary>
    private async void OnRemoveLeftover(object sender, RoutedEventArgs e)
    {
        if (sender is not Button anchor || anchor.Tag is not string path) return;

        var name = System.IO.Path.GetFileName(path);
        LeftoverStatusText.Text = "";
        if (_leftoverBusy)
        {
            LeftoverStatusText.Text = LeftoverBusyText();
            return;
        }

        if (!Directory.Exists(path))
        {
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverGone", name);
            await LoadLeftoversAsync();
            return;
        }

        int files;
        try
        {
            // Counting is a full-tree walk over something this section's own copy path calls
            // potentially gigabytes. Off the thread, and say so, or Settings freezes before the
            // confirm has even appeared.
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverChecking", name);
            files = await Task.Run(() => Directory.GetFiles(path, "*", SearchOption.AllDirectories).Length);
        }
        catch (Exception ex)
        {
            // Cannot count it, so cannot honestly name what it deletes — refuse to offer the confirm.
            LeftoverStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex, Loc.Format("Settings_LeftoverReadFailed", name));
            return;
        }
        LeftoverStatusText.Text = "";

        var res = Application.Current.Resources;
        var panel = new StackPanel { Spacing = 10, MaxWidth = 340 };

        var head = new TextBlock
        {
            Text = Loc.Format("Settings_LeftoverRemoveHead", name),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(head, "LeftoverRemoveConfirmText"); // not-prose: AutomationId
        panel.Children.Add(head);

        panel.Children.Add(new TextBlock
        {
            Text = Loc.Plural("Settings_LeftoverDeletes", files),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)res["ThemeInkSoft"], // not-prose: resource key
            FontSize = 12,
        });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

        // Keeping is the default: first in the row, and it takes focus when the flyout opens.
        var keep = new Button { Content = Loc.Get("Settings_LeftoverKeepIt") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(keep, "LeftoverRemoveCancel"); // not-prose: AutomationId
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(keep, Loc.Format("Settings_LeftoverKeepName", name));

        // Filled danger, sanctioned here because this IS the confirm. KeepDangerFilled element-scopes
        // the hover/pressed keys with the live theme brushes so the fill survives the visual states —
        // see .claude/rules/vsm-danger-buttons.md.
        var remove = new Button
        {
            Content = Loc.Get("Settings_LeftoverRemoveButton"),
            Background = (Brush)res["ThemeDanger"], // not-prose: resource key
            Foreground = (Brush)res["ThemeBg"], // not-prose: resource key
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(remove, "LeftoverRemoveConfirm"); // not-prose: AutomationId
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, Loc.Format("Settings_LeftoverRemovePermanently", name));
        Services.DialogTheming.KeepDangerFilled(remove);

        buttons.Children.Add(keep);
        buttons.Children.Add(remove);
        panel.Children.Add(buttons);

        var flyout = new Flyout { Content = panel };

        // A Flyout hangs in its own popup, NOT under this dialog — the brushes merged into
        // SettingsDialog.Resources never reach it, so "Keep it" would fall back to framework chrome
        // while the danger button beside it is themed.
        Services.DialogTheming.Apply(panel);

        keep.Click += (_, _) => flyout.Hide();
        remove.Click += async (_, _) =>
        {
            if (_leftoverBusy)
            {
                LeftoverStatusText.Text = LeftoverBusyText();
                flyout.Hide();
                return;
            }

            // Say what is happening BEFORE hiding the confirm. Hiding first and then working leaves
            // the app frozen showing nothing, which is the moment somebody force-kills it — mid
            // recursive delete, on a half-deleted tree.
            LeftoverStatusText.Text = Loc.Format("Settings_LeftoverRemoving", name);
            flyout.Hide();

            _leftoverBusy = true;
            _leftoverBusyWhat = LeftoverWork.Removing;
            try
            {
                if (!Directory.Exists(path))
                {
                    LeftoverStatusText.Text = Loc.Format("Settings_LeftoverGone", name);
                }
                else if (!await StillLeftoverAsync(path))
                {
                    LeftoverStatusText.Text = Loc.Format("Settings_LeftoverNotLeftOver", name);
                }
                else
                {
                    await Task.Run(() => Directory.Delete(path, recursive: true));
                    LeftoverStatusText.Text = Loc.Format("Settings_LeftoverRemoved", name);
                }
            }
            catch (Exception ex)
            {
                LeftoverStatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex, Loc.Format("Settings_LeftoverRemoveFailed", name));
            }
            finally
            {
                _leftoverBusy = false;
            }
            await LoadLeftoversAsync();
        };

        // Enter means keep. Loaded alone races the presenter's own initial focus; Opened fires once
        // the popup is up, so between them the safe button holds focus whichever wins.
        keep.Loaded += (_, _) => keep.Focus(FocusState.Programmatic);
        flyout.Opened += (_, _) => keep.Focus(FocusState.Programmatic);
        flyout.ShowAt(anchor);
    }

    /// <summary>Restore button. WinUI 3 forbids opening a second ContentDialog while one is already
    /// showing — the confirm would throw InvalidOperationException. Pattern mirrors OnResetLauncher:
    /// set the hand-off timestamp, Hide() this dialog, and let MainWindow.OnSettings show the confirm
    /// after ShowAsync() returns (SettingsDialog is fully closed by then, no nesting).</summary>
    private void OnRestorePoint(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string ts) return;
        RestoreRequestedTimestamp = ts;
        Hide();
    }

    /// <summary>Delete button. Same nested-ContentDialog constraint as OnRestorePoint — route the
    /// action out to MainWindow via the flag-then-hide hand-off.</summary>
    private void OnDeleteRestorePoint(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string ts) return;
        DeleteRequestedTimestamp = ts;
        Hide();
    }

    /// <summary>Reset launcher button. Sets the hand-off flag and closes this dialog — MainWindow
    /// opens SafeClearDialog after ShowAsync() returns so both ContentDialogs never overlap.</summary>
    private void OnResetLauncher(object sender, RoutedEventArgs e)
    {
        OpenSafeClearRequested = true;
        Hide();
    }

}
