using System.ComponentModel;
using ModelContextProtocol.Server;
using ModManager.Core;

namespace ModManager.Mcp.Tools;

/// <summary>"What broke?" for the agent: the same evidence the app's game-state strip reads (<see cref="WhatChanged"/>),
/// so the two can't disagree. Read-only.</summary>
[McpServerToolType]
public static class WhatChangedTool
{
    [McpServerTool(Name = "get_what_changed")]
    [Description("What changed since mods last loaded cleanly for a game, and which mods broke on the game's last update. "
               + "Returns the date of the last modded launch where every loader ran (knownGoodStampedUtc, null if never), "
               + "whether the game updated since, the mods turned on, turned off or removed since, the toggles going back "
               + "to that setup would make (goBack, removed mods can't come back), and the DLL mods whose own logs say they "
               + "failed after the update (brokenOnUpdate). Read-only. Start here when the user says mods stopped working.")]
    public static object GetWhatChanged([Description("The game id, from list_games.")] string gameId)
    {
        var game = ModTools.Find(gameId);
        return game is null ? ModTools.UnknownGame(gameId) : Project(game);
    }

    public static object Project(GameEntry game)
    {
        var r = WhatChanged.Of(game);
        return new
        {
            gameId = game.Id,
            gameExeUtc = r.GameExeUtc,
            knownGoodStampedUtc = r.KnownGoodStampedUtc,
            since = r.Since is { } d
                ? new
                {
                    gameUpdated = d.GameUpdated,
                    turnedOn = d.TurnedOn,
                    turnedOff = d.TurnedOff,
                    removed = d.Removed,
                    sentence = d.Describe(),
                }
                : null,
            goBack = r.GoBack.Select(s => new { name = s.Name, location = s.Location, enable = s.Enable }).ToArray(),
            brokenOnUpdate = r.BrokenOnUpdate.Select(b => new { rowName = b.RowName, logUtc = b.LogUtc, line = b.Line, logPath = b.LogPath }).ToArray(),
            brokenSummary = r.BrokenSummary,
            hint = r.KnownGoodStampedUtc is null
                ? "No modded launch has verified every loader ran yet, so there is nothing to compare against. brokenOnUpdate still reads the mods' own logs."
                : "goBack is what the app's LAST GOOD action would toggle (turning a mod off moves it to holding, nothing is deleted). "
                  + "It is a plan, not an action: apply it with set_mod_enabled or apply_loadout only if the user asks.",
        };
    }
}
