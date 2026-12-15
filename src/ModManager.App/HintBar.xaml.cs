using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.Core;

namespace ModManager.App;

public sealed partial class HintBar : UserControl
{
    public HintBar() { InitializeComponent(); }

    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(
        nameof(Hint), typeof(FirstRunHint), typeof(HintBar), new PropertyMetadata(null, (d, _) => ((HintBar)d).Render()));
    public FirstRunHint? Hint { get => (FirstRunHint?)GetValue(HintProperty); set => SetValue(HintProperty, value); }

    public static readonly DependencyProperty SlotNameProperty = DependencyProperty.Register(
        nameof(SlotName), typeof(string), typeof(HintBar), new PropertyMetadata("", (d, _) => ((HintBar)d).Render()));
    /// <summary>Automation-id prefix: "Library" gives LibraryHint / LibraryHintDismiss / LibraryHintGuide.</summary>
    public string SlotName { get => (string)GetValue(SlotNameProperty); set => SetValue(SlotNameProperty, value); }

    public event EventHandler<string>? Dismissed;

    private void Render()
    {
        var h = Hint;
        Root.Visibility = h is null ? Visibility.Collapsed : Visibility.Visible;
        // The slot's singleton id goes on the TextBlock (a Text element reaches the UIA tree; the Grid
        // does not). An element has one AutomationId, so the fact id Hint.<id> rides in ItemType.
        AutomationProperties.SetAutomationId(HintText, $"{SlotName}Hint"); // not-prose: automation id
        AutomationProperties.SetAutomationId(DismissButton, $"{SlotName}HintDismiss"); // not-prose: automation id
        AutomationProperties.SetAutomationId(GuideLink, $"{SlotName}HintGuide"); // not-prose: automation id
        if (h is null) return;
        HintText.Text = h.Text;
        AutomationProperties.SetName(HintText, h.Text);
        AutomationProperties.SetItemType(HintText, $"Hint.{h.Id}"); // not-prose: hint id for the harness
        AutomationProperties.SetName(DismissButton, Loc.Get("HintBar_DismissName"));
        AutomationProperties.SetName(GuideLink, Loc.Get("HintBar_GuideName"));
        GuideLink.Visibility = h.GuidePage is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnDismiss(object sender, RoutedEventArgs e) { if (Hint is { } h) Dismissed?.Invoke(this, h.Id); }

    private void OnGuide(object sender, RoutedEventArgs e)
    {
        if (Hint?.GuidePage is { } page) _ = Windows.System.Launcher.LaunchUriAsync(new Uri(GuideLinks.For(page)));
    }
}
