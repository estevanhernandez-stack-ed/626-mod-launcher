using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;

namespace ModManager.App.Services;

/// <summary>
/// The one dialog for writing something new into a save on a high-risk game. The copy lives here and
/// nowhere else, so the character editor and the save-mod drop cannot drift apart. It only asks: the
/// caller decides whether to (BanRiskRules.ShouldGateSaveWrite) and records the tick
/// (BanRiskAckStore, BanRiskAck.WriteSaves). Not danger-filled: this is an informed choice about the
/// user's own file, and the snapshot is taken either way. It never calls a write safe.
/// </summary>
public static class SaveWriteRiskPrompt
{
    public static async Task<(bool proceed, bool dontAskAgain)> ShowAsync(XamlRoot root, string gameName)
    {
        var body = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = Loc.Get("SaveWriteRisk_Body"),
        };
        AutomationProperties.SetAutomationId(body, "SaveWriteRiskBody"); // not-prose: an AutomationId

        var cloud = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = Loc.Get("SaveWriteRisk_Cloud"),
        };

        var dontAsk = new CheckBox { Content = Loc.Get("SaveWriteRisk_DontAsk"), Margin = new Thickness(0, 12, 0, 0) };
        AutomationProperties.SetAutomationId(dontAsk, "SaveWriteRiskDontAsk"); // not-prose: an AutomationId

        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(body);
        panel.Children.Add(cloud);
        panel.Children.Add(dontAsk);

        var dialog = new ContentDialog
        {
            Title = Loc.Format("SaveWriteRisk_Title", gameName),
            Content = panel,
            PrimaryButtonText = Loc.Get("SaveWriteRisk_Write"),
            CloseButtonText = Loc.Get("SaveWriteRisk_Cancel"),
            DefaultButton = ContentDialogButton.Close, // cancel is the safe default
            XamlRoot = root,
        };
        DialogTheming.Apply(dialog);
        var proceed = await dialog.ShowAsync() == ContentDialogResult.Primary;
        return (proceed, proceed && dontAsk.IsChecked == true);
    }
}
