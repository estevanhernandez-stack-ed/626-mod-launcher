using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using ModManager.App.Text;
using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Switch the language live (L8a): apply it, build a new main window in it with the old window's state, then
/// close the old window. Synchronous on purpose: post it with DispatcherQueue.TryEnqueue and never await inside it. The
/// cultures ride an AsyncLocal, so a culture set inside an async method is undone when the method yields.</summary>
internal static class LanguageSwitch
{
    public static void Run(MainWindow old, string? setting, string? previousSetting)
    {
        var appSettings = App.AppHost.Services.GetRequiredService<AppSettingsService>();
        var before = CultureInfo.CurrentUICulture.Name;
        var decision = LanguageChange.Decide(setting, before, old.ViewModel.IsBusy,
            LanguageApply.WindowsLanguages(), LanguageApply.Available());
        if (decision.Kind != LanguageChangeKind.Switch)
        {
            // 626 turned busy between the pick and this hand-off: put the setting back, so the disk says what the
            // screen shows, and reopen Settings with its busy line.
            if (decision.Kind == LanguageChangeKind.Busy) appSettings.SetLanguage(previousSetting);
            old.ReopenSettings();
            return;
        }

        LanguageApply.Apply(decision.Tag);
        Loc.Reset();
        var state = old.CaptureState();
        old.ReleaseTray();

        MainWindow fresh;
        // Read right before the constructor, with no await between: every Bloom attachment from here on is the new
        // window's, and every one before it is the old window's.
        var bloomMark = Bloom.Mark;
        try { fresh = new MainWindow(state); }
        catch (Exception e)
        {
            // The old window stays, whole and in its own language. The setting stays written: the next launch applies
            // it. The failed window is never closed: its Closed handler would release the instance key this window
            // reclaims here. Its constructor already disposed its tray, hooks and scope.
            AppDiagnostics.Log("language", e); // not-prose: log category
            try { LanguageApply.Apply(before); Loc.Reset(); old.ReclaimTray(); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            return;
        }

        try
        {
            old.Retire();
            // Removes only (Task 9, M3): the old window's attachments stop being restyled; nothing is disposed.
            Bloom.DetachBefore(bloomMark);
        }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category

        try
        {
            // Before Activate: activation runs the attach path, and view-model dialogs read App.MainWindow.
            App.SetMainWindow(fresh);
            fresh.Activate();
        }
        catch (Exception e)
        {
            // Never close the last window that could show: WinUI exits when the last window closes.
            AppDiagnostics.Log("language", e); // not-prose: log category
            App.SetMainWindow(old);
            return;
        }

        try { old.CloseForSwap(); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
    }
}
