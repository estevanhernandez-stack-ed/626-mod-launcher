using System.ComponentModel;
using ModelContextProtocol.Server;
using ModManager.Core;
using ModManager.Core.Agent;
using ModManager.Core.Text;
using ModManager.Core.Persistence;

namespace ModManager.Mcp.Tools;

/// <summary>
/// The write half of the agent surface — E1, first slice.
///
/// <para><b>Everything here goes through the same Core paths the UI uses.</b> A toggle is
/// <c>Scanner.SetModEnabledAsync</c>, the same call a click makes, so the agent inherits reversibility
/// by construction rather than by promise: disabling MOVES files to the holding folder and nothing is
/// deleted. No file operation is re-implemented here, because a second implementation is a second set
/// of bugs and a second place for the laws to be forgotten.</para>
///
/// <para><b>The ban-risk gate refuses an agent outright.</b> There is no argument to pass, no dev flag,
/// no bypass. An agent must be able to REACH the gate and confirm it refuses, and must never be able
/// to SATISFY it — one that could tick the acknowledgement would have deleted the law rather than
/// honoured it. The refusal comes back as a CODE so the agent can tell its human what to do instead of
/// hunting for another route.</para>
///
/// <para><b>Every attempt is written down</b>, refusals included — see <see cref="AgentAudit"/>. A
/// log that recorded only successes would be silent about exactly the attempts a person needs to see.</para>
/// </summary>
[McpServerToolType]
public static class WriteTools
{
    [McpServerTool(Name = "set_mod_enabled")]
    [Description("Turn one mod on or off, through the same reversible path the app uses — disabling "
                 + "MOVES files to a holding folder and never deletes. Refuses outright on a high "
                 + "ban-risk game that the user has not acknowledged in the app; an agent cannot give "
                 + "that acknowledgement. Every call is recorded in agent-log.jsonl.")]
    public static async Task<object> SetModEnabled(
        [Description("The game id, from list_games.")] string gameId,
        [Description("The mod's name as list_mods reports it.")] string modName,
        [Description("True to turn it on, false to turn it off.")] bool enabled,
        [Description("Proceed even though another tool manages this mod's folder. Mirrors the app's "
                     + "own opt-in. Ignored when the folder is not managed.")] bool acknowledgeManaged = false)
    {
        var args = new Dictionary<string, string>
        {
            ["modName"] = modName,
            ["enabled"] = enabled.ToString(),
            ["acknowledgeManaged"] = acknowledgeManaged.ToString(),
        };

        var game = RegistryStore.Load(McpConfig.DataRoot).Games.FirstOrDefault(g => g.Id == gameId);
        if (game is null)
            return Refuse("set_mod_enabled", null, gameId, args, AgentRefusal.NotFound, $"No game with id '{gameId}'.");

        var ctx = Scanner.GameContext(game);
        var mod = ModListing.Resolve(game).FirstOrDefault(m =>
            string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase));
        if (mod is null)
            return Refuse("set_mod_enabled", ctx.DataDir, gameId, args, AgentRefusal.NotFound,
                $"'{modName}' is not a mod in {gameId}. Call list_mods for the names.");

        // Disabling is never gated: getting SAFER needs no friction, and that asymmetry is what makes
        // the ban-risk gate a safety feature rather than an obstacle.
        var decision = enabled
            ? AgentWriteRules.CanEnable(
                BanRiskCatalog.Effective(game),
                BanRiskAckStore.IsAcked(ctx.DataDir, game.Id ?? ""),
                mod.ReadOnly,
                acknowledgeManaged)
            : AgentWriteRules.CanDisable();

        if (!decision.Allowed)
            return Refuse("set_mod_enabled", ctx.DataDir, gameId, args, decision.Refusal, decision.Detail);

        try
        {
            // The same router the app's row toggle uses, so the lane is chosen in ONE place. This used
            // to call the scanner's folder move for every mod, which on a direct-inject game enabled
            // nothing and still reported success.
            await ModToggle.SetEnabledAsync(ctx, mod, enabled);
        }
        catch (BaseGameFileException e)
        {
            // The game's own file: the app refuses the same switch. A refusal, not an error, with the
            // sentence the app shows, so the agent can tell its human why nothing moved.
            return Refuse("set_mod_enabled", ctx.DataDir, gameId, args, "game_file", e.Message);
        }
        catch (Exception e)
        {
            AgentAudit.Append(ctx.DataDir, new AgentAuditEntry(
                DateTime.UtcNow, "set_mod_enabled", gameId, args, "error", CoreTextLog.English(e)));
            return new { ok = false, refusal = "error", detail = e.Message };
        }

        // Check the result instead of assuming it. A write that returns normally is not a write that
        // took: a lane can skip a move it considers unsafe, or a future lane can be routed wrong. The
        // agent must never be told "on" while the listing still says "off".
        if (!ModToggle.IsApplied(game, mod.Name, enabled))
        {
            var notApplied = $"Tried to turn {mod.Name} {(enabled ? "on" : "off")}, but the mod list still "
                             + $"shows it {(enabled ? "off" : "on")}. Nothing was reported as changed.";
            AgentAudit.Append(ctx.DataDir, new AgentAuditEntry(
                DateTime.UtcNow, "set_mod_enabled", gameId, args, "not_applied", notApplied));
            return new { ok = false, refusal = "not_applied", detail = notApplied };
        }

        AgentAudit.Append(ctx.DataDir, new AgentAuditEntry(
            DateTime.UtcNow, "set_mod_enabled", gameId, args, "ok",
            $"{modName} {(enabled ? "enabled" : "disabled")}."));

        return new
        {
            ok = true,
            gameId,
            modName = mod.Name,
            enabled,
            detail = enabled
                ? $"{mod.Name} is on."
                : $"{mod.Name} is off — its files moved to the holding folder and can be restored by turning it back on.",
            hint = "The app refreshes on its own if it is running. Call list_mods to see the new state.",
        };
    }

    [McpServerTool(Name = "get_agent_log")]
    [Description("What agents have done, newest last: every write attempt including the ones that were "
                 + "refused, with the arguments they asked for. With a gameId, that game's log. With none, the "
                 + "launcher's own log: theme changes, and refusals that named no game yet.")]
    public static object GetAgentLog(
        [Description("The game id, from list_games. Leave empty for the launcher's own log.")] string? gameId = null,
        [Description("How many entries to return, newest last. Default 50.")] int limit = 50)
    {
        string dataDir;
        if (string.IsNullOrWhiteSpace(gameId)) dataDir = McpConfig.DataRoot;
        else
        {
            var game = RegistryStore.Load(McpConfig.DataRoot).Games.FirstOrDefault(g => g.Id == gameId);
            if (game is null) return new { ok = false, detail = $"No game with id '{gameId}'." };
            dataDir = Scanner.DataDirForGame(game);
        }

        var all = AgentAudit.Read(dataDir);
        var take = Math.Clamp(limit, 1, 500);

        return new
        {
            gameId,
            path = AgentAudit.PathFor(dataDir),
            total = all.Count,
            entries = all.Skip(Math.Max(0, all.Count - take)).Select(e => new
            {
                utc = e.Utc,
                tool = e.Tool,
                args = e.Args,
                result = e.Result,
                detail = e.Detail,
            }),
            hint = "A refused entry is not a failure of the tool - it is the launcher declining, and "
                   + "the result field says which rule declined it.",
        };
    }

    // A refusal is a result, not an exception: the agent gets a code it can branch on, and the same
    // line lands in the audit trail so the user sees what was attempted.
    internal static object Refuse(
        string tool, string? dataDir, string gameId, Dictionary<string, string> args, AgentRefusal refusal, string detail,
        string? auditDetail = null)
        => Refuse(tool, dataDir, gameId, args, ToCode(refusal), detail, auditDetail);

    // A code no AgentRefusal names (already_installed, error): written and returned the same way.
    // auditDetail is the line the audit file keeps, in English whatever the culture (the file outlives the process
    // that wrote it); detail is what the caller is told. Omitted when they are the same sentence.
    internal static object Refuse(
        string tool, string? dataDir, string gameId, Dictionary<string, string> args, string code, string detail,
        string? auditDetail = null)
    {
        if (dataDir is not null)
            AgentAudit.Append(dataDir, new AgentAuditEntry(
                DateTime.UtcNow, tool, gameId, args, code, auditDetail ?? detail));
        return new { ok = false, refusal = code, detail };
    }

    internal static string ToCode(AgentRefusal r) => r switch
    {
        AgentRefusal.BanRiskNotAcknowledged => "ban_risk_not_acknowledged",
        AgentRefusal.ManagedByAnotherTool => "managed_by_another_tool",
        AgentRefusal.ConfirmationRequired => "confirmation_required",
        AgentRefusal.NotFound => "not_found",
        _ => "refused",
    };
}
