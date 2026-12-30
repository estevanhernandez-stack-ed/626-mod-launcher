using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System.Threading;
using ModManager.App.Services;
using ModManager.Core.Activation;
using Velopack;

namespace ModManager.App;

// Custom entry point so VelopackApp.Build().Run() executes BEFORE WinUI starts. Velopack's
// installer / uninstaller / first-run / restart-after-update hooks fire here based on the
// argv the installer passes the binary — if WinUI spins up first, those hooks never run and
// install/uninstall/auto-update silently break.
//
// Enabled in the csproj via:
//   <StartupObject>ModManager.App.Program</StartupObject>
//   <EnableDefaultXamlAppEntry>false</EnableDefaultXamlAppEntry>
//
// The Application.Start block is what the WinUI SDK's default Main generates — restored here
// verbatim so the rest of the app (DI host, MainWindow, theme) sees exactly the same startup.
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Fast callbacks run during install, update and uninstall and exit right after: no UI, return quickly.
        VelopackApp.Build()
            .OnAfterInstallFastCallback(_ => ProtocolRegistrar.EnsureRegistered(ActivationRequest.AppScheme))
            .OnAfterUpdateFastCallback(_ => ProtocolRegistrar.EnsureRegistered(ActivationRequest.AppScheme))
            .OnBeforeUninstallFastCallback(_ =>
            {
                ProtocolRegistrar.Remove(ActivationRequest.AppScheme);
                ProtocolRegistrar.Remove(ActivationRequest.NexusScheme); // only if it still starts 626
            })
            .SetArgs(args)
            .Run();

        // Before anything formats a date or number or loads a resource: resolve the language setting to a shipped
        // one and apply it to the .NET cultures and to MRT (ICU is on, so the cultures would follow the Windows region).
        ApplyLanguage();

        // A status line whose composer fails on a language switch is dropped or kept as it was; the log says why (L8a).
        ModManager.App.Text.HeldText.FailureLog = e => ModManager.App.Services.AppDiagnostics.Log("heldtext", e); // not-prose: log tag

        // Close to tray (B1): a launcher hidden in the tray is still running, so starting it again
        // from the Start menu must bring that window back, not open a second one over the same
        // games.json. Only with the setting on; with it off nothing ever hides, and two windows
        // stay possible exactly as before. Before any other startup work: a process about to hand
        // off and exit has no use for it.
        if (RedirectedToRunningInstance()) return;

        // Velopack build only: write the mod626: link scheme when missing or pointing elsewhere, so a moved install repairs itself.
        if (ProtocolRegistrar.Applies) ProtocolRegistrar.EnsureRegistered(ActivationRequest.AppScheme);

        // Apply the cached remote game-definition manifest (if enabled) BEFORE WinUI / the facades
        // read it. Verified against the pinned key in Core; no-op when disabled or no cache. Dark
        // until a feed exists.
        ModManager.App.Services.RemoteManifestSource.ApplyCachedAtStartup();

        Microsoft.UI.Xaml.Application.Start((p) =>
        {
            var ctx = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(ctx);
            _ = new App();
        });
    }

    // L3b: the language the App speaks, before anything formats or loads a resource (spec
    // 2026-12-14-l3-app-mechanism-design, "The bootstrap"). Always writes a named, shipped tag, never "": a packaged
    // override is sticky, so every launch overwrites it, and clearing it through the WinAppSDK API crashed the
    // packaged app in L1. Never stops startup.
    private static void ApplyLanguage()
    {
        try
        {
#if DEBUG
            // L7: the layout harness picks the culture without reading or writing app-settings.json, and
            // past UiLanguage.Shipped. Release builds never read the variable.
            if (ModManager.Core.Text.UiLanguage.ParseOverride(Environment.GetEnvironmentVariable("MMB_UI_LANGUAGE")) is { } forced)
            {
                ModManager.App.Services.LanguageApply.Apply(forced);
                return;
            }
#endif
            var setting = ModManager.Core.AppSettingsFile.Read(ModManager.App.Services.AppSettingsService.DefaultPath).Language;
            var tag = ModManager.Core.Text.UiLanguage.Resolve(setting, ModManager.App.Services.LanguageApply.WindowsLanguages(),
                ModManager.App.Services.LanguageApply.Available());
            ModManager.App.Services.LanguageApply.Apply(tag);
        }
        catch (Exception e)
        {
            ModManager.App.Services.AppDiagnostics.Log("language", e);
            try { ModManager.Core.Text.UiLanguage.Apply(ModManager.Core.Text.UiLanguage.Fallback); } catch { }
            try { ModManager.App.Services.LanguageApply.SetResourceLanguage(ModManager.Core.Text.UiLanguage.Fallback); } catch { }
        }
    }

    /// <summary>True when the launcher holding the tray (the "main" key) was handed this activation
    /// (which shows its window), so this process should exit.</summary>
    private static bool RedirectedToRunningInstance()
    {
        AppInstance main;
        AppActivationArguments activation;
        try
        {
            if (!new ModManager.App.Services.AppSettingsService().CloseToTray) return false;
            // The key is claimed by the first window that puts up a tray (MainWindow.ApplyCloseToTray) and
            // held by that process until it quits, across a language switch and a tray turned off, since
            // WinAppSDK never lets a process register it again once it let go (L8a). Free means no 626
            // with a tray is running: this
            // call claims it for this launch, which is about to put up its own tray, and starts normally.
            main = AppInstance.FindOrRegisterForKey(App.InstanceKey);
            if (main.IsCurrent) return false;
            activation = AppInstance.GetCurrent().GetActivatedEventArgs();
        }
        catch
        {
            return false;
        }

        // This process was started by the user, so it may bring a window forward; pass that right on,
        // or the restored window opens behind whatever is in front.
        AllowSetForegroundWindow(main.ProcessId);

        // Off this STA thread, which is about to exit. A redirect that is merely SLOW still counts as
        // handed off: it cannot be cancelled, so starting a window here too would end with two
        // launchers once it lands. Only a redirect that fails outright falls through to a normal start.
        try
        {
            Task.Run(() => main.RedirectActivationToAsync(activation).AsTask()).Wait(TimeSpan.FromSeconds(10));
            return true;
        }
        catch
        {
            return false;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
