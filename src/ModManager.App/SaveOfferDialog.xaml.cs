using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Text;

namespace ModManager.App;

/// <summary>
/// The save-type offer at Play (spec 2026-11-07-save-type-offer-design): the save this launch reads has no
/// characters, and another mode's save does. It only asks; the view model does the snapshot, the copy and the
/// launch. Copies into vanilla warn, and an overhaul source (Reforged, Alt Saves) needs the box ticked first.
/// </summary>
public sealed partial class SaveOfferDialog : ContentDialog
{
    private readonly SaveOfferPlan _plan;
    private SaveOfferSource _chosen;

    /// <summary>The answer, or null when the dialog was closed (Escape): nothing launches.</summary>
    public SaveOfferAnswer? Answer { get; private set; }

    public SaveOfferDialog(SaveOfferPlan plan, string gameName)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this);
        _plan = plan;
        _chosen = plan.Sources[0];

        var target = plan.Target.Label;
        TitleText.Text = Loc.Format("SaveOffer_Title", target);
        SentenceText.Text = plan.Sources.Count == 1
            ? Loc.Format("SaveOffer_SentenceOne", plan.Sources[0].Type.Label, gameName, target)
            : Loc.Format("SaveOffer_SentenceMany", target, gameName, target);

        if (plan.Sources.Count == 1)
        {
            SourceDetailText.Text = Detail(plan.Sources[0]);
            SourcesPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            SourceDetailText.Visibility = Visibility.Collapsed;
            foreach (var s in plan.Sources)
            {
                var label = Loc.Format("SaveOffer_SourceLabel", s.Type.Label, Who(s), DisplayDates.MonthDay(s.File.LastWriteUtc.ToLocalTime(), CultureInfo.CurrentCulture));
                var radio = new RadioButton { Content = label, GroupName = "SaveOfferSource", Tag = s, IsChecked = ReferenceEquals(s, _chosen) }; // not-prose: radio group name
                AutomationProperties.SetAutomationId(radio, "SaveOfferSource." + s.Type.Extension.TrimStart('.')); // not-prose: automation id
                AutomationProperties.SetName(radio, label);
                radio.Checked += (_, _) => { _chosen = s; Refresh(); };
                SourcesPanel.Children.Add(radio);
            }
        }
        Refresh();
    }

    private static string Who(SaveOfferSource s)
    {
        var f = s.File;
        if (f.FirstCharacter is not { Length: > 0 } name) return Loc.Plural("SaveOffer_Characters", f.Characters ?? 0);
        var lead = f.FirstLevel is { } lvl ? Loc.Format("SaveOffer_WhoLevel", name, lvl) : name;
        return f.Characters > 1 ? Loc.Format("SaveOffer_WhoMore", lead, f.Characters - 1) : lead;
    }

    private string Detail(SaveOfferSource s)
        => s.File.Characters > 1
            ? Loc.Format("SaveOffer_DetailMany", s.Type.Label, Who(s), s.Type.Label)
            : Loc.Format("SaveOffer_DetailOne", s.Type.Label, Who(s), s.Type.Label);

    private void Refresh()
    {
        WarningText.Visibility = _chosen.Warning == SaveOfferWarning.None ? Visibility.Collapsed : Visibility.Visible;
        var ack = _chosen.Warning == SaveOfferWarning.Acknowledge;
        AcknowledgeBox.Visibility = ack ? Visibility.Visible : Visibility.Collapsed;
        var ackText = Loc.Format("SaveOffer_Acknowledge", _chosen.Type.Label);
        AcknowledgeBox.Content = ackText;
        AutomationProperties.SetName(AcknowledgeBox, ackText);
        if (!ack) AcknowledgeBox.IsChecked = false;
        CopyButton.IsEnabled = !ack || AcknowledgeBox.IsChecked == true;
    }

    private void OnAcknowledgeChanged(object sender, RoutedEventArgs e) => Refresh();

    private void Pick(SaveOfferAnswer answer)
    {
        Answer = answer;
        Hide();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_chosen.Warning == SaveOfferWarning.Acknowledge && AcknowledgeBox.IsChecked != true) return;
        Pick(new SaveOfferAnswer(SaveOfferChoice.CopyAndPlay, _chosen));
    }

    private void OnPlayWithout(object sender, RoutedEventArgs e) => Pick(new SaveOfferAnswer(SaveOfferChoice.PlayWithout));
    private void OnDontAsk(object sender, RoutedEventArgs e) => Pick(new SaveOfferAnswer(SaveOfferChoice.DontAsk));
}
