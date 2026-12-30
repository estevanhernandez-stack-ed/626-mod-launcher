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

        // An outside activation (a mod626: or nxm: link) always goes to the running 626, whatever its tray setting.
        // Close to tray (B1): a launcher hidden in the tray is still running, so starting it again
        // from the Start menu must bring that window back, not open a second one over the same
        // games.json. A plain start with the setting off still opens a second window, as before.
        // Before any other startup work: a process about to hand off and exit has no use for it.
        // A packaged (Store) start by protocol carries its link in the activation, not on the command line.
        var activationUrl = ActivationRequest.UrlIn(args) ?? ActivatedUrl();
        if (RedirectedToRunningInstance(force: activationUrl is not null, out var keyUnknown)) return;
        // When the key could not be read, this 626 cannot tell whether another one runs, so it starts without the link.
        App.PendingActivationUrl = keyUnknown ? null : activationUrl;
        // The one subscription for links and relaunches other launches hand this one, made before the app starts so a
        // link that arrives while 626 is still starting is queued, not lost (ruling 2).
        try { App.HookActivations(); }
        catch (Exception e) { ModManager.App.Services.AppDiagnostics.Log("activation", e); } // not-prose: log category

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

    /// <summary>True when another 626 holds the "main" key and was handed this activation, so this process exits. The
    /// first 626 to start claims the key whatever the tray setting, so an icon or a link can always find it (spec section
    /// 1). A plain second start with close-to-tray off still opens a second window, as before; an activation never does.</summary>
    /// <remarks>With <paramref name="force"/> and another 626 holding the key, no failure falls through: the link is
    /// dropped and this process exits, so a link never starts a keyless second 626. <paramref name="keyUnknown"/> is true
    /// when the key lookup itself threw; the caller then starts normally without the link.</remarks>
    private static bool RedirectedToRunningInstance(bool force, out bool keyUnknown)
    {
        keyUnknown = false;
        AppInstance main;
        try
        {
            main = AppInstance.FindOrRegisterForKey(App.InstanceKey);
        }
        catch
        {
            keyUnknown = true;
            return false;
        }

        AppActivationArguments activation;
        try
        {
            // The key belongs to the first 626, held until it quits, across a language switch and a tray turned
            // off, since WinAppSDK never lets a process register it again once it let go (L8a). Free means no 626
            // runs: this call claims it for this launch, which then starts normally.
            if (main.IsCurrent) return false;
            if (!force && !new ModManager.App.Services.AppSettingsService().CloseToTray) return false;
            activation = AppInstance.GetCurrent().GetActivatedEventArgs();
        }
        catch (Exception e)
        {
            if (!force) return false;
            ModManager.App.Services.AppDiagnostics.Log("activation", e); // not-prose: log category
            return true;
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
        catch (Exception e)
        {
            if (!force) return false;
            ModManager.App.Services.AppDiagnostics.Log("activation", e); // not-prose: log category
            return true;
        }
    }

    /// <summary>The link of this process's own activation, for a cold start whose command line held none: a packaged
    /// protocol activation. Null when it carries none or cannot be read; the start then runs without a link.</summary>
    private static string? ActivatedUrl()
    {
        try { return App.UrlOf(AppInstance.GetCurrent().GetActivatedEventArgs()); }
        catch (Exception e)
        {
            ModManager.App.Services.AppDiagnostics.Log("activation", e); // not-prose: log category
            return null;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
