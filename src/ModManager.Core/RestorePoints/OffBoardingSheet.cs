using System.Linq;
using System.Text;
using ModManager.Core.Text;

namespace ModManager.Core.RestorePoints;

/// <summary>Renders the plain-text "how to launch your game after a reset" sheet. Pure string
/// building — no filesystem, no network, no platform types. Leads with "your mods are preserved"
/// so a missing source URL never implies a missing mod. Written in the UI language at the time it is written;
/// every sentence comes from CoreStrings.</summary>
public static class OffBoardingSheet
{
    public static string Render(OffBoardingReport r)
    {
        var sb = new StringBuilder();
        var title = CoreText.Format("Sheet_Title", r.GameName);
        sb.AppendLine(title);
        sb.AppendLine(new string('=', title.Length));
        sb.AppendLine(CoreText.Get("Sheet_Preserved"));
        sb.AppendLine("  " + r.RestorePointPath);
        sb.AppendLine();

        // Saves first — they're irreplaceable, and a reset is exactly when a user fears for them.
        // Safe Clear NEVER touches the game's live save folder; say so plainly and name where it is.
        sb.AppendLine(CoreText.Get("Sheet_Saves_Heading"));
        sb.AppendLine("  " + CoreText.Get("Sheet_Saves_NotTouched"));
        if (!string.IsNullOrEmpty(r.SaveLocation))
            sb.AppendLine("  " + CoreText.Format("Sheet_Saves_Location", r.SaveLocation));
        if (r.SaveBackupCount > 0)
            sb.AppendLine("  " + CoreText.Plural("Sheet_Saves_Backups", r.SaveBackupCount));
        sb.AppendLine();

        sb.AppendLine(CoreText.Get("Sheet_Launch_Heading"));
        if (r.LaunchLines.Count == 0)
            sb.AppendLine("  " + CoreText.Get("Sheet_Launch_Normal"));
        else
            foreach (var line in r.LaunchLines) sb.AppendLine("  " + line);
        sb.AppendLine();

        // Vanilla with a turn-off record: say what went off, where it is held, and that Restore brings back
        // exactly that set. A refused turn-off is named as still active, so "vanilla" never overclaims.
        var skips = r.TurnOffSkips ?? Array.Empty<ClearSkip>();
        if (r.TurnedOffCount > 0 || skips.Count > 0)
        {
            sb.AppendLine(CoreText.Get("Sheet_TurnedOff_Heading"));
            if (r.TurnedOffCount > 0)
            {
                sb.AppendLine("  " + CoreText.Plural("Sheet_TurnedOff_Count", r.TurnedOffCount));
                // Where each lane's mods went. Without per-lane counts (an older report) all are data-folder held.
                var inData = r.InDataFolder + r.Proxies + r.InConfig == 0 ? r.TurnedOffCount : r.InDataFolder;
                if (inData > 0)
                {
                    sb.AppendLine("  " + CoreText.Format("Sheet_TurnedOff_InData", inData));
                    if (!string.IsNullOrEmpty(r.HeldInDataDir)) sb.AppendLine("    " + r.HeldInDataDir);
                    var copied = Math.Min(r.CopiedToRestorePoint, inData);
                    sb.AppendLine("  " + (copied == inData
                        ? CoreText.Plural("Sheet_TurnedOff_CopiedAll", inData)
                        : copied > 0
                            ? CoreText.Format("Sheet_TurnedOff_CopiedSome", copied, inData - copied)
                            : CoreText.Get("Sheet_TurnedOff_CopiedNone")));
                }
                if (r.Proxies > 0)
                    sb.AppendLine("  " + CoreText.Plural("Sheet_TurnedOff_Proxies", r.Proxies));
                if (r.InConfig > 0)
                    sb.AppendLine("  " + CoreText.Format("Sheet_TurnedOff_InConfig", r.InConfig));
                sb.AppendLine("  " + CoreText.Plural("Sheet_TurnedOff_Restoring", r.TurnedOffCount));
            }
            // A refusal carries its stored sentence when it has one: shown in the UI language, English otherwise.
            foreach (var s in skips)
                sb.AppendLine("  " + CoreText.Format("Sheet_TurnedOff_Skip", s.Name, s.Text?.ShowOr(s.Reason) ?? s.Reason));
            sb.AppendLine();
        }

        // The files no mod row claims, swept out of the mod folders into the restore point.
        if (r.RemainderMoved > 0)
        {
            sb.AppendLine(CoreText.Get("Sheet_Moved_Heading"));
            sb.AppendLine("  " + CoreText.Plural("Sheet_Moved_Body", r.RemainderMoved));
            sb.AppendLine();
        }
        // What vanilla knowingly left, and why: the honest exception list behind "may not be fully vanilla".
        if (r.StillInPlace is { Count: > 0 } still)
        {
            sb.AppendLine(CoreText.Get("Sheet_StillInPlace_Heading"));
            foreach (var n in still)
                sb.AppendLine("  " + CoreText.Format("Sheet_StillInPlace_Item", n.Path, n.Text?.ShowOr(n.Reason) ?? n.Reason));
            sb.AppendLine();
        }

        // Vanilla: the list is split by where each mod stands, so nothing still active ever sits under a
        // "turned off" heading (replica r7). Every other sheet keeps one plain list.
        var split = r.KeptTurnedOff && r.Mods.Any(m => m.State is not null);
        sb.AppendLine(CoreText.Get(split ? "Sheet_Mods_HeadingSplit"
            : r.KeptTurnedOff ? "Sheet_Mods_HeadingKept" : "Sheet_Mods_HeadingInstalled"));
        sb.AppendLine("  " + (r.Frameworks.Count == 0
            ? CoreText.Get("Sheet_Frameworks_None")
            : CoreText.Format("Sheet_Frameworks_List", CoreText.List(r.Frameworks, ListKind.Plain))));
        void Lines(IEnumerable<OffBoardingModLine> mods)
        {
            foreach (var m in mods)
            {
                string line = m.SourceUrl switch
                {
                    null => CoreText.Format("Sheet_Mod_NoSource", m.Name),
                    _ when string.Equals(m.SourceConfidence, "nameSearch", StringComparison.OrdinalIgnoreCase) // not-prose: SourceConfidence value matched on disk
                        => m.InstalledDate is null
                            ? CoreText.Format("Sheet_Mod_LikelySource", m.Name, m.SourceUrl)
                            : CoreText.Format("Sheet_Mod_LikelySourceDated", m.Name, m.SourceUrl, m.InstalledDate),
                    _ => m.InstalledDate is null
                        ? CoreText.Format("Sheet_Mod_Source", m.Name, m.SourceUrl)
                        : CoreText.Format("Sheet_Mod_SourceDated", m.Name, m.SourceUrl, m.InstalledDate),
                };
                // The note shows in the UI language when the line carries its stored sentence; its English otherwise.
                var note = m.StateNote is null ? null : m.StateNoteText?.ShowOr(m.StateNote) ?? m.StateNote;
                sb.AppendLine("    " + (note is null ? line : CoreText.Format("Sheet_Mod_WithNote", line, note)));
            }
        }
        if (split)
        {
            var groups = new[]
            {
                (OffBoardingModState.TurnedOff, "Sheet_Group_TurnedOff"),
                (OffBoardingModState.StillActive, "Sheet_Group_StillActive"),
                (OffBoardingModState.LeftAlone, "Sheet_Group_LeftAlone"),
                (OffBoardingModState.AlreadyOff, "Sheet_Group_AlreadyOff"),
            };
            foreach (var (state, key) in groups)
            {
                var these = r.Mods.Where(m => m.State == state).ToList();
                if (these.Count == 0) continue;
                sb.AppendLine("  " + CoreText.Format(key, these.Count));
                Lines(these);
            }
            var rest = r.Mods.Where(m => m.State is null).ToList();
            if (rest.Count > 0) { sb.AppendLine("  " + CoreText.Format("Sheet_Group_Other", rest.Count)); Lines(rest); }
        }
        else
        {
            sb.AppendLine("  " + CoreText.Format(r.KeptTurnedOff ? "Sheet_Mods_ListKept" : "Sheet_Mods_List", r.Mods.Count));
            Lines(r.Mods);
        }
        if (r.OwnedMods.Count > 0)
            foreach (var grp in r.OwnedMods.GroupBy(o => o.ManagedBy, StringComparer.OrdinalIgnoreCase))
            {
                var names = CoreText.List(grp.Select(o => o.Name), ListKind.Plain);
                sb.AppendLine("  " + CoreText.Format("Sheet_Owned", grp.Key, grp.Count(), names));
            }
        sb.AppendLine();

        sb.AppendLine(CoreText.Get("Sheet_Restore_Heading"));
        // One sentence over two lines: the table holds it whole, the break is re-cut and indented here.
        foreach (var row in CoreText.Get("Sheet_Restore_How").Split('\n'))
            sb.AppendLine("  " + row.TrimEnd('\r'));
        return sb.ToString();
    }
}
