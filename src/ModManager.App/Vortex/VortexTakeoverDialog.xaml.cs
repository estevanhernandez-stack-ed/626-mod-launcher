using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;

namespace ModManager.App.Vortex;

public sealed partial class VortexTakeoverDialog : ContentDialog
{
    public VortexTakeoverDialog(string modName)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        BodyText.Text = Loc.Format("VortexTakeover_Body", modName);
    }
}
