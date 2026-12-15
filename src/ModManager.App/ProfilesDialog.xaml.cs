using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.App.ViewModels;
using ModManager.Core;

namespace ModManager.App;

/// <summary>Wrapper row so each profile can carry per-item UIA names (F-065) — a bare
/// x:String template cannot.</summary>
public sealed record ProfileRow(string Name)
{
    public string LoadAutomationName => Loc.Format("Profiles_LoadName", Name);
    public string DeleteAutomationName => Loc.Format("Profiles_DeleteName", Name);
}

public sealed partial class ProfilesDialog : ContentDialog
{
    private readonly GameContext _ctx;
    private readonly MainViewModel _vm;

    /// <summary>True if a profile was loaded — the main mod list should refresh on close.</summary>
    public bool Changed { get; private set; }

    public ProfilesDialog(GameContext ctx, MainViewModel vm)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this); // vibe-glow wave 1: popup-scope theme brushes
        ModManager.App.Services.A11y.WireLiveRegion(StatusText); // vibe-glow wave 5: announce status writes
        _ctx = ctx;
        _vm = vm;
        _ = Refresh();
    }

    private async Task Refresh()
    {
        var names = (await Scanner.ListProfilesAsync(_ctx)).ToList();
        ProfileList.ItemsSource = names.Select(n => new ProfileRow(n)).ToList();
        EmptyText.Visibility = names.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim();
        if (string.IsNullOrEmpty(name)) { StatusText.Text = Loc.Get("Profiles_EnterName"); return; }
        try
        {
            await Scanner.SaveProfileAsync(name, _ctx);
            NameBox.Text = "";
            StatusText.Text = Loc.Format("Profiles_Saved", name);
            await Refresh();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private async void OnLoad(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ProfileRow { Name: var name }) return;
        try
        {
            // Route through the VM so the ban-risk gate runs once before any mod gets enabled.
            // On cancel (un-acked high-risk game), the profile is not applied and nothing is enabled.
            if (!await _vm.LoadProfileAsync(name)) { StatusText.Text = Loc.Get("Profiles_LoadCancelled"); return; }
            Changed = true;
            StatusText.Text = Loc.Format("Profiles_Loaded", name);
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }

    private async void OnDelete(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not ProfileRow { Name: var name }) return;
        try
        {
            await Scanner.DeleteProfileAsync(name, _ctx);
            StatusText.Text = Loc.Format("Profiles_Deleted", name);
            await Refresh();
        }
        catch (Exception ex) { StatusText.Text = ModManager.Core.ErrorRemedy.Describe(ex); }
    }
}
