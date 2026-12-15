using System.Diagnostics;
using System.IO;
using ModManager.Core;
using ModManager.Core.Persistence;
using ModManager.Core.Recency;

namespace ModManager.App.Services;

/// <summary>
/// App-layer bridge to the pure Core: loads the games registry (shared with the Electron app
/// at %APPDATA%\ModManagerBuilder), resolves the active game context, and owns the two bits of
/// real integration the Core deliberately leaves out — registry IO location and game launch.
/// </summary>
public sealed class LauncherService
{
    public ICurseForgeClient CurseForge { get; }

    public LauncherService(ICurseForgeClient curseForge) => CurseForge = curseForge;

    public static string DataRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ModManagerBuilder"); // not-prose: a folder name

    /// <summary>Raised after the registry changes on disk (Safe Clear / Restore). The App subscribes
    /// to re-read games.json and repaint (marshal to the UI thread).</summary>
    public event Action? RegistryChanged;
    public void NotifyRegistryChanged() => RegistryChanged?.Invoke();

    public GameRegistry LoadRegistry() => RegistryStore.Load(DataRoot);

    /// <summary>Load, change and save games.json as one locked step (<see cref="RegistryStore.Update"/>).
    /// Every write goes through here; there is no unlocked save (A6).</summary>
    public void UpdateRegistry(Action<GameRegistry> change) => RegistryStore.Update(DataRoot, change);

    /// <inheritdoc cref="UpdateRegistry(Action{GameRegistry})"/>
    public T UpdateRegistry<T>(Func<GameRegistry, (GameRegistry Registry, T Result)> change) => RegistryStore.Update(DataRoot, change);

    public GameContext? ActiveContext()
    {
        var game = Registry.GetActiveGame(LoadRegistry());
        // The save folder the game USES, which can be the curated one rather than a stored guess
        // (SaveDirRefresh). Read time only: the registry keeps what it had.
        return game is null ? null : Scanner.GameContext(game, SaveLocator.EffectiveSaveDir(game));
    }

    public void SetActiveGame(string id) => UpdateRegistry(reg => (Registry.SetActiveGame(reg, id), 0));

    /// <summary>Drop a game from the launcher's registry (its files + data on disk are untouched).</summary>
    public void RemoveGame(string id) => UpdateRegistry(reg => (Registry.RemoveGame(reg, id), 0));

    /// <summary>Persist the configured save folder for a game (used by the save manager).</summary>
    /// <param name="userChosen">True when the user picked the folder (Saves, Change…). It is then marked
    /// <see cref="GameEntry.UserSetSaveDir"/>, so a curated folder never replaces it; a detected folder
    /// clears the mark, being nobody's choice.</param>
    public void SetSaveDir(string gameId, string saveDir, bool userChosen = false) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        g.SaveDir = saveDir;
        var marks = (g.UserSet ?? Array.Empty<string>())
            .Where(m => !string.Equals(m, GameEntry.UserSetSaveDir, StringComparison.OrdinalIgnoreCase));
        g.UserSet = (userChosen ? marks.Append(GameEntry.UserSetSaveDir) : marks).ToList() is { Count: > 0 } kept ? kept : null;
    });

    /// <summary>Persist a game's auto-backup-before-launch preference + retention count.</summary>
    public void SetAutoBackup(string gameId, bool onLaunch, int? keepAuto) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        g.AutoBackupOnLaunch = onLaunch;
        g.SaveAutoKeep = keepAuto;
    });

    /// <summary>Record the current Steam build as this game's "modded against" baseline. Used to set the
    /// baseline silently on first sight and to re-baseline when the user dismisses the update warning.</summary>
    public void SetSteamBuildBaseline(string gameId, string? buildId) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        g.LastKnownSteamBuildId = buildId;
    });

    /// <summary>Patch Day. Store (or, with null, clear) the game's <see cref="GameEntry.PatchDay"/> record, as one
    /// locked registry step like <see cref="SetSteamBuildBaseline"/>. The baseline is NOT touched here: it moves
    /// only when the player brings their mods back.</summary>
    public void SetPatchDay(string gameId, PatchDayRecord? record) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        g.PatchDay = record;
    });

    /// <summary>Save-type offer. "Don't ask for this game" for one target save type, as one locked registry step.</summary>
    public void DismissSaveOffer(string gameId, string targetExt) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        var now = g.SaveOfferDismissed ?? Array.Empty<string>();
        if (!now.Contains(targetExt, StringComparer.OrdinalIgnoreCase)) g.SaveOfferDismissed = now.Append(targetExt).ToList();
    });

    /// <summary>Save-type offer. Ask again for every save type of this game.</summary>
    public void ClearSaveOfferDismissals(string gameId) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is not null) g.SaveOfferDismissed = null;
    });

    /// <summary>Patch Day. Change a game's record from what is stored NOW, as one locked step, and return the
    /// result. For a writer that finishes later than it started (the background restore-point capture): it must
    /// not overwrite a choice or snooze the player made while the snapshot was being copied.</summary>
    public PatchDayRecord? UpdatePatchDay(string gameId, Func<PatchDayRecord?, PatchDayRecord?> change)
    {
        PatchDayRecord? result = null;
        UpdateRegistry(reg =>
        {
            var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
            if (g is null) return;
            result = g.PatchDay = change(g.PatchDay);
        });
        return result;
    }

    /// <summary>A17. Record the game executable's write time the user checked their loaders against, so the
    /// OLD LOADER chip stays away until a patch rewrites the executable.</summary>
    public void SetLoaderChecked(string gameId, DateTime exeUtc) => UpdateRegistry(reg =>
    {
        var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
        if (g is null) return;
        g.LoaderCheckedExeUtc = exeUtc;
    });

    /// <summary>Assemble a game entry from wizard input, persist it, and make it active.
    /// <para>An install the registry already knows about is never added twice — it is switched to instead,
    /// with <paramref name="alreadyRegistered"/> true and the existing entry returned. Without that guard a
    /// repeat add built a fresh id (<c>windrose-2</c>, <c>windrose-3</c>) and quietly stole the active game;
    /// see <see cref="Registry.FindRegistered"/>. All four add lanes come through here, so this covers
    /// Steam quick-add, batch add, the manual form, and the library's not-added-yet list.</para></summary>
    public GameEntry AddGame(GameInput input, out bool alreadyRegistered)
        => GameRegistration.Add(DataRoot, input, out alreadyRegistered);   // save folder is detected (Ludusavi-first) by the caller, async

    /// <summary>Re-run mod-location + launcher detection for an existing game (e.g. after Mod
    /// Engine 2 is installed, or for a game added before detection existed). Persists + returns it.
    /// Core's, so an agent's intake re-detects the same way.</summary>
    public GameEntry? Redetect(string gameId) => GameRegistration.Redetect(DataRoot, gameId);

    /// <summary>The launch target run by the primary Launch button (explicit default, else first).</summary>
    public static LaunchTarget? DefaultTarget(GameEntry game)
        => game.LaunchTargets.FirstOrDefault(t => t.IsDefault) ?? game.LaunchTargets.FirstOrDefault();

    /// <summary>Launch the game's default target; falls back to the legacy steam:// / exe fields.</summary>
    public bool Launch(GameEntry game)
    {
        var target = DefaultTarget(game);
        if (target is not null) return Launch(target, game.GameRoot);

        var legacy = game.LaunchUrl ?? (string.IsNullOrEmpty(game.SteamAppId) ? null : $"steam://rungameid/{game.SteamAppId}"); // not-prose: a Steam URL
        if (legacy is not null) { Open(legacy); return true; }
        if (!string.IsNullOrEmpty(game.LaunchExe))
        {
            var exe = Path.IsPathRooted(game.LaunchExe) ? game.LaunchExe : Path.Combine(game.GameRoot, game.LaunchExe);
            Open(exe);
            return true;
        }
        return false;
    }

    /// <summary>Run a specific launch target — exe with args + working dir, or a steam:// url.</summary>
    public bool Launch(LaunchTarget target, string? gameRoot = null)
    {
        var exe = target.Kind == "exe" && !Path.IsPathRooted(target.Target) && !string.IsNullOrEmpty(gameRoot) // not-prose: a launch-target kind id
            ? Path.Combine(gameRoot, target.Target)
            : target.Target;
        // Environment variables need a direct start: the shell path ignores ProcessStartInfo.Environment.
        // Only an exe target carries them (ACE COMBAT 8's SteamAppId); everything else keeps the shell start.
        var withEnv = target.Kind == "exe" && target.Env is { Count: > 0 }; // not-prose: a launch-target kind id
        var psi = new ProcessStartInfo(exe) { UseShellExecute = !withEnv };
        if (!string.IsNullOrEmpty(target.Args)) psi.Arguments = target.Args;
        if (!string.IsNullOrEmpty(target.WorkingDir)) psi.WorkingDirectory = target.WorkingDir;
        if (withEnv) foreach (var (k, v) in target.Env!) psi.Environment[k] = v;
        Process.Start(psi);
        return true;
    }

    private static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    /// <summary>Record that 626 just launched this game: stamp <see cref="GameEntry.LastLaunchedUtc"/>
    /// on the registry and append a <see cref="LaunchLogEntry"/> to the own-launch log. Called after a
    /// successful launch — never touches the launch mechanism itself. Callers should wrap this in
    /// try/catch: a stamping failure is non-fatal (recency degrades to the Steam source).</summary>
    public void StampLaunch(string gameId)
    {
        var now = DateTime.UtcNow;
        var found = UpdateRegistry(reg =>
        {
            var g = reg.Games.FirstOrDefault(x => x.Id == gameId);
            if (g is not null) g.LastLaunchedUtc = now;
            return (reg, g is not null);
        });
        if (!found) return;
        LaunchLog.Append(new LaunchLogEntry(gameId, now, null));
    }
}
