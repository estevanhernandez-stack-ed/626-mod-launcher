using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using ModManager.App.Text;
using ModManager.Core.Text;

namespace ModManager.App.Services;

/// <summary>Switch the language live (L8a): apply it, build a new main window in it with the old window's state,
/// activate it, then retire and close the old window. Synchronous on purpose: post it with DispatcherQueue.TryEnqueue
/// and never await inside it. The cultures ride an AsyncLocal, so a culture set inside an async method is undone when
/// the method yields. A switch that fails anywhere rolls back to the old window, the old language and the old setting.</summary>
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

        // Reads only, so it runs before anything changes.
        var state = old.CaptureState();

        MainWindow fresh;
        int bloomMark;
        try
        {
            LanguageApply.Apply(decision.Tag);
            Loc.Reset();
            old.ReleaseTray();
            // Read right before the constructor, with no await between: every Bloom attachment from here on is the new
            // window's, and every one before it is the old window's.
            bloomMark = Bloom.Mark;
            fresh = new MainWindow(state);
        }
        catch (Exception e)
        {
            // The failed window is never touched or closed. Its constructor already disposed its tray, hooks, scope and
            // blooms, and it never got as far as holding anything else.
            AppDiagnostics.Log("language", e); // not-prose: log category
            RollBack(old, before, appSettings, previousSetting);
            return;
        }

        try
        {
            // Before Activate: activation runs the attach path, and view-model dialogs read App.MainWindow.
            App.SetMainWindow(fresh);
            fresh.Activate();
        }
        catch (Exception e)
        {
            // The old window is still whole: it retires only after a successful Activate. Take the fresh one apart:
            // its tray first, then its handlers (Retire sets _swapping, so its close releases nothing), then close it,
            // so no window that never showed keeps the process alive. Never the last window: the old one stays.
            AppDiagnostics.Log("language", e); // not-prose: log category
            // Each in its own try, so a throw in one never skips the close (a window that never showed must not stay).
            try { fresh.ReleaseTray(); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            try { fresh.Retire(); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            try { fresh.CloseForSwap(); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            try { Bloom.DetachFrom(bloomMark); }
            catch (Exception again) { AppDiagnostics.Log("language", again); } // not-prose: log category
            RollBack(old, before, appSettings, previousSetting);
            return;
        }

        try
        {
            old.Retire();
            // Removes only (Task 9, M3): the old window's attachments stop being restyled; nothing is disposed.
            Bloom.DetachBefore(bloomMark);
        }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category

        try { old.CloseForSwap(); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
    }

    /// <summary>A failed switch: the old window is the main window again, in its own language, with its tray, and the
    /// setting on disk says that language again, so a language that breaks the window build cannot break the next
    /// launch, and Settings reopens on the Language row. Each step is best effort and logged; none skips another.</summary>
    private static void RollBack(MainWindow old, string before, AppSettingsService appSettings, string? previousSetting)
    {
        try { App.SetMainWindow(old); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
        try { LanguageApply.Apply(before); Loc.Reset(); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
        try { old.ReclaimTray(); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
        try { appSettings.SetLanguage(previousSetting); }
        catch (Exception e) { AppDiagnostics.Log("language", e); } // not-prose: log category
        // Last, so the person sees Settings again on the Language row, with the old language still selected: a pick that
        // changed nothing must not look like a pick that was ignored. ReopenSettings logs its own failures.
        old.ReopenSettings();
    }
}
