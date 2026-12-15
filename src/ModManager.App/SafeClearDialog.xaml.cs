using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Services;
using ModManager.App.Text;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.App;

/// <summary>
/// Safe Clear dialog — lets the user archive the current launcher state to a restore point,
/// choose the post-clear end-state (vanilla vs mods-active), and optionally preserve the
/// saved Nexus API key. Opened from Settings → Reset launcher.
/// </summary>
public sealed partial class SafeClearDialog : ContentDialog
{
    private readonly RestorePointService _svc;

    /// <summary>True when the clear completed successfully and the dialog closed normally.</summary>
    public bool Cleared { get; private set; }

    /// <summary>The result from <see cref="RestorePointService.SafeClearAsync"/> — populated only
    /// when <see cref="Cleared"/> is true.</summary>
    public SafeClearResult? Result { get; private set; }

    public SafeClearDialog(IntPtr hwnd, RestorePointService svc, bool nexusConnected)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        _ = hwnd; // stored for consistency with the other dialog constructors; not needed here
        _svc = svc;

        // F-037 residue / F-072 pattern: the XAML style danger-fills the primary AT REST, but the
        // hover/pressed visual states re-resolve ButtonBackground* via ThemeResource and win. The
        // mechanism moved to DialogTheming so the leftover-folders confirm shares it verbatim rather
        // than growing a second copy that can drift; behaviour here is unchanged.
        ModManager.App.Services.DialogTheming.ApplyDangerPrimary(this);

        // Seed the ComboBox — set in code, not XAML, to avoid literal-bool/SelectedItem-in-markup
        // parse issues (same pattern as SettingsDialog's BackdropBox seeding).
        EndStateBox.SelectedIndex = 0;

        if (!nexusConnected)
        {
            // No Nexus key on disk → the toggle is meaningless. Hide it and treat KeepNexus as
            // true so the (non-existent) key is never touched.
            KeepNexusSwitch.Visibility = Visibility.Collapsed;
        }
    }

    private SafeClearOptions BuildOptions() => new()
    {
        CreateRestorePoint = CreateRestorePointBox.IsChecked == true,
        // When the switch is hidden (Nexus not connected), always pass true — nothing to keep/delete.
        KeepNexus = KeepNexusSwitch.Visibility != Visibility.Visible || KeepNexusSwitch.IsOn,
        DefaultEndState = EndStateBox.SelectedIndex == 1 ? "modsActive" : "vanilla", // not-prose: end-state ids
    };

    private async void OnPrimary(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // Second click on the relabelled "Done" button — the clear already ran and the confirmation
        // was shown. Let the dialog close (Cleared/Result already set; the caller refreshes).
        if (Cleared)
            return;

        var deferral = args.GetDeferral();
        try
        {
            IsPrimaryButtonEnabled = false;
            ResultBar.IsOpen = false;

            var result = await _svc.SafeClearAsync(BuildOptions());
            if (!result.Ok)
            {
                ResultBar.Severity = InfoBarSeverity.Error;
                ResultBar.Message = result.RefusedReason ?? Loc.Get("SafeClear_ResetFallback");
                ResultBar.IsOpen = true;
                args.Cancel = true;         // keep the dialog open so the user can fix + retry
                IsPrimaryButtonEnabled = true;
                return;
            }

            Result = result;
            Cleared = true;
            // Confirm before close (Task 7 — a silent close gave no confirmation): show the success
            // message in the InfoBar, relabel the button to "Done", and keep the dialog open so the
            // user actually sees that a restore point was made and where to find it.
            ResultBar.Severity = InfoBarSeverity.Success;
            ResultBar.Message = SafeClearSummary.SuccessMessage(result);
            ResultBar.IsOpen = true;
            sender.PrimaryButtonText = Loc.Get("SafeClear_Done");
            args.Cancel = true;
            IsPrimaryButtonEnabled = true;
        }
        catch (Exception ex)
        {
            ResultBar.Severity = InfoBarSeverity.Error;
            ResultBar.Message = Loc.Format("SafeClear_ResetFailed", CoreTextArg.MessageOf(ex));
            ResultBar.IsOpen = true;
            args.Cancel = true;
            IsPrimaryButtonEnabled = true;
        }
        finally
        {
            deferral.Complete();
        }
    }
}
