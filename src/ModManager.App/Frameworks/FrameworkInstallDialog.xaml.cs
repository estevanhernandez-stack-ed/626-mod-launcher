using ModManager.Core.Text;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.Core.Frameworks;

namespace ModManager.App.Frameworks;

public sealed partial class FrameworkInstallDialog : ContentDialog
{
    public FrameworkInstallDialog(
        KnownFramework framework,
        IReadOnlyList<string> filesToInstall,
        IReadOnlyList<string> filesThatWillBeReplaced,
        string installLocation)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        HeadlineText.Text = Loc.Format("FrameworkInstall_Headline", framework.DisplayName);
        AuthorText.Text = Loc.Format("FrameworkInstall_Author", framework.Author, framework.GetUrl);
        FilesList.ItemsSource = filesToInstall;
        LocationText.Text = Loc.Format("FrameworkInstall_Location", installLocation);
        if (filesThatWillBeReplaced.Count > 0)
        {
            OverwriteWarning.Text = Loc.Format("FrameworkInstall_OverwriteWarning",
                filesThatWillBeReplaced.Count, framework.FrameworkId, CoreText.List(filesThatWillBeReplaced, ListKind.Plain));
            OverwriteWarning.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        }
    }
}
