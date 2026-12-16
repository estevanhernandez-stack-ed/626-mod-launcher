using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.App.Text;
using ModManager.App.ViewModels;
using ModManager.Core.LibraryCheck;
using ModManager.Core.Text;

namespace ModManager.App;

/// <summary>
/// The library check's review: one row per offered finding, each with its own Apply (or Remove from 626 for a
/// folder that is gone) and Skip. Nothing is written until a button is pressed. The buttons sit in the content,
/// not on the ContentDialog, so every one has an automation id.
/// </summary>
public sealed partial class LibraryCheckDialog : ContentDialog
{
    private readonly LibraryViewModel _vm;
    private readonly ObservableCollection<LibraryCheckFindingRow> _rows = new();

    public LibraryCheckDialog(LibraryViewModel vm, IReadOnlyList<LibraryFinding> findings)
    {
        InitializeComponent();
        ModManager.App.Services.DialogTheming.Apply(this);
        _vm = vm;
        foreach (var f in findings) _rows.Add(new LibraryCheckFindingRow(f, vm.GameNameFor(f.GameId)));
        RowList.ItemsSource = _rows;
        SyncApplyAll();
    }

    private static LibraryCheckFindingRow? RowOf(object sender)
        => (sender as FrameworkElement)?.Tag as LibraryCheckFindingRow;

    private void SyncApplyAll() => ApplyAllButton.IsEnabled = _rows.Any(r => r.CanApplyFix);

    private async Task ApplyRowAsync(LibraryCheckFindingRow row)
    {
        row.Working = true;
        row.ErrorText = "";
        try
        {
            var error = await _vm.ApplyFindingAsync(row.Finding);
            if (error is null) _rows.Remove(row); else row.ErrorText = error;
        }
        finally { row.Working = false; }
        AfterChange();
    }

    private async void OnApply(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) await ApplyRowAsync(row);
    }

    private async void OnApplyAll(object sender, RoutedEventArgs e)
    {
        ApplyAllButton.IsEnabled = false;
        foreach (var row in _rows.Where(r => r.CanApplyFix).ToList())
            await ApplyRowAsync(row);
        AfterChange();
    }

    private void OnSkip(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is not { } row) return;
        _vm.SkipFinding(row.Finding);
        _rows.Remove(row);
        AfterChange();
    }

    // Remove from 626 asks first, in the row: WinUI allows one ContentDialog per XamlRoot, so the
    // confirmation the Remove game menu uses cannot open over this one. Same words, same Cancel-by-default.
    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row) row.ConfirmingRemove = true;
    }

    private async void OnConfirmRemove(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is not { } row) return;
        row.Working = true;
        row.ErrorText = "";
        try
        {
            var error = await _vm.RemoveFindingAsync(row.Finding);
            if (error is null) _rows.Remove(row);
            else { row.ErrorText = error; row.ConfirmingRemove = false; }
        }
        finally { row.Working = false; }
        AfterChange();
    }

    private void AfterChange()
    {
        SyncApplyAll();
        if (_rows.Count == 0) Hide();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Hide();
}

/// <summary>One reviewable finding. Top-level, like the other dialog rows (a nested row type breaks x:Bind codegen).</summary>
public sealed class LibraryCheckFindingRow : ObservableObject
{
    private string _errorText = "";
    private bool _confirming;
    private bool _working;

    public LibraryCheckFindingRow(LibraryFinding finding, string gameName)
    {
        Finding = finding;
        GameName = gameName;
    }

    public LibraryFinding Finding { get; }
    public string GameName { get; }

    private string Key => $"{Finding.GameId}.{Finding.Kind}"; // not-prose: automation key

    /// <summary>Problem, then the fix when there is one.</summary>
    public string Label => Finding.Fix is { Length: > 0 } fix ? CoreText.Sentences(Finding.Problem, fix) : Finding.Problem;

    public bool IsMissing => Finding.Kind == LibraryFindingKinds.Missing;
    public bool CanApplyFix => !IsMissing && Finding.Proposed is not null;

    public string FindingAutomationId => $"LibraryCheckFinding.{Key}"; // not-prose: automation id
    public string ApplyAutomationId => $"LibraryCheckApply.{Key}"; // not-prose: automation id
    public string SkipAutomationId => $"LibraryCheckSkip.{Key}"; // not-prose: automation id
    public string RemoveAutomationId => $"LibraryCheckRemove.{Key}"; // not-prose: automation id
    public string ConfirmButtonAutomationId => $"LibraryCheckRemoveConfirm.{Key}"; // not-prose: automation id
    public string ConfirmAutomationId => $"LibraryCheckRemoveNote.{Key}"; // not-prose: automation id
    public string ErrorAutomationId => $"LibraryCheckError.{Key}"; // not-prose: automation id

    public string ApplyAutomationName => Loc.Format("LibraryCheck_ApplyName", GameName);
    public string SkipAutomationName => Loc.Format("LibraryCheck_SkipName", GameName);
    public string RemoveAutomationName => Loc.Format("LibraryCheck_RemoveName", GameName);
    public string ConfirmRemoveAutomationName => Loc.Format("LibraryCheck_ConfirmRemoveName", GameName);
    public string RemoveConfirmText => Loc.Format("LibraryCheck_RemoveConfirm", GameName);

    public Visibility ApplyVisibility => CanApplyFix ? Visibility.Visible : Visibility.Collapsed;
    public Visibility RemoveVisibility => IsMissing && !_confirming ? Visibility.Visible : Visibility.Collapsed;
    public Visibility ConfirmVisibility => IsMissing && _confirming ? Visibility.Visible : Visibility.Collapsed;

    public bool CanAct => !_working;

    public bool Working
    {
        get => _working;
        set { if (SetProperty(ref _working, value)) OnPropertyChanged(nameof(CanAct)); }
    }

    public bool ConfirmingRemove
    {
        get => _confirming;
        set
        {
            if (!SetProperty(ref _confirming, value)) return;
            OnPropertyChanged(nameof(RemoveVisibility));
            OnPropertyChanged(nameof(ConfirmVisibility));
        }
    }

    public string ErrorText
    {
        get => _errorText;
        set
        {
            if (!SetProperty(ref _errorText, value)) return;
            OnPropertyChanged(nameof(ErrorVisibility));
        }
    }

    public Visibility ErrorVisibility => _errorText.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
}
