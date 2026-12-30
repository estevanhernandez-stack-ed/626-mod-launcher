using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Activation;

namespace ModManager.App;

/// <summary>
/// Make desktop icons (spec 2026-12-29-outside-activation-design, section 2). Each icon is a .url file whose link starts
/// <c>mod626://play/&lt;id&gt;?mode=...</c>, so a click puts the game in that mode and starts it without showing 626.
/// The caller reads <see cref="Made"/> and <see cref="Error"/> after the dialog closes and reports through its status line.
/// </summary>
public sealed partial class DesktopIconsDialog : ContentDialog
{
    private readonly GameEntry _game;
    private readonly string _folder;
    private readonly string? _iconFile;
    private readonly string _moddedFile;
    private readonly string _vanillaFile;

    /// <summary>How many icons were written.</summary>
    public int Made { get; private set; }

    /// <summary>The reason an icon could not be written (already described for a person), or null.</summary>
    public string? Error { get; private set; }

    public DesktopIconsDialog(GameContext ctx, bool hasVanillaTarget)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this);
        _game = ctx.Game;
        _folder = DesktopFolder();
        _iconFile = StaleLoaders.GameExecutable(ctx)?.Path ?? StableProcessPath();
        _moddedFile = DesktopIcon.FileNameFor(_game.GameName, n => Loc.Format("DesktopIcons_ModdedLabel", n));
        _vanillaFile = DesktopIcon.FileNameFor(_game.GameName, n => Loc.Format("DesktopIcons_VanillaLabel", n));
        ModdedNameText.Text = Loc.Format("DesktopIcons_WillWrite", _moddedFile);
        VanillaNameText.Text = Loc.Format("DesktopIcons_WillWrite", _vanillaFile);
        ReplaceWarningText.Text = Loc.Get("DesktopIcons_Replaces");
        VanillaBox.Visibility = hasVanillaTarget ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    // 626's own exe as the fallback icon, unless it sits under WindowsApps: an MSIX path is versioned and a Store update
    // would leave the icon blank. No icon lines then.
    private static string? StableProcessPath()
        => Environment.ProcessPath is { } p && p.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0 ? p : null; // not-prose: a path fragment

    private static string DesktopFolder()
    {
#if DEBUG
        // A Debug-only override so a live check never touches the real Desktop.
        if (Environment.GetEnvironmentVariable("MMB_DESKTOP_DIR") is { Length: > 0 } scratch) { Directory.CreateDirectory(scratch); return scratch; } // not-prose: a Debug environment variable name
#endif
        return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    private bool WantsVanilla => VanillaBox.Visibility == Visibility.Visible && VanillaBox.IsChecked == true;

    private void Refresh()
    {
        VanillaNameText.Visibility = WantsVanilla ? Visibility.Visible : Visibility.Collapsed;
        var replaces = File.Exists(Path.Combine(_folder, _moddedFile)) || (WantsVanilla && File.Exists(Path.Combine(_folder, _vanillaFile)));
        ReplaceWarningText.Visibility = replaces ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnVanillaChanged(object sender, RoutedEventArgs e) => Refresh();

    private bool _making;

    private void OnMake(object sender, RoutedEventArgs e)
    {
        if (_making) return;
        _making = true;
        if (sender is Button b) b.IsEnabled = false;
        try
        {
            Write(_moddedFile, LaunchMode.Modded);
            if (WantsVanilla) Write(_vanillaFile, LaunchMode.Vanilla);
        }
        catch (Exception ex)
        {
            Error = ErrorRemedy.Describe(ex);
        }
        Hide();
    }

    private void Write(string fileName, LaunchMode mode)
    {
        DesktopIcon.Write(_folder, fileName, DesktopIcon.FileText(_game.Id, mode, _iconFile));
        Made++;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Hide();
}
