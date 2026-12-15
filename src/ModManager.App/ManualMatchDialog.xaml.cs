using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;

namespace ModManager.App;

public sealed partial class ManualMatchDialog : ContentDialog
{
    /// <summary>The URL the user pasted, or empty if they cancelled.</summary>
    public string Url => UrlBox.Text ?? "";

    public ManualMatchDialog(string displayName)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        IntroText.Text = Loc.Format("ManualMatch_Intro", displayName);
    }
}
