using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// Wave 7. The launcher used to say what was true about a game in EIGHT places across TWO registers:
/// four full-width banners above the mod list rendered in declaration order, and four inline warnings
/// in the command bar's right cluster. So the weights ran backwards against consequence — the
/// ban-risk warning, the only one whose cost lands outside this machine, was a
/// <c>Border Padding="8,2"</c> next to the theme picker, while "another tool has files in a folder"
/// took a full-width bar.
///
/// <para>The ranking is the arguable part, so it lives in Core under test rather than being
/// re-decided by whoever adds markup next.</para>
/// </summary>
public class GameStateStripTests
{
    private static readonly GameStateConditions Nothing = new();

    private static List<string> Ids(GameStateConditions c)
        => GameStateStrip.For(c).Select(x => x.Id).ToList();

    [Fact]
    public void A_game_with_nothing_wrong_gets_no_strip_at_all()
    {
        // Empty list, not a list with an empty chip: the App renders nothing rather than an empty
        // container taking a row's worth of height above the mods.
        Assert.Empty(GameStateStrip.For(Nothing));
        Assert.Empty(GameStateStrip.For(null));
    }

    [Theory]
    [InlineData("ban-risk")]
    [InlineData("launch-options")]
    [InlineData("framework-missing")]
    [InlineData("setup-drift")]
    [InlineData("steam-updated")]
    [InlineData("stale-loader")]
    [InlineData("coop-launcher")]
    [InlineData("mp-desync")]
    [InlineData("vortex-redeployed")]
    [InlineData("vortex-managed")]
    [InlineData("backup-waiting")]
    [InlineData("load-order-prefix")]
    public void Every_condition_alone_produces_exactly_its_own_chip(string id)
        => Assert.Equal(new[] { id }, Ids(Only(id)));

    [Fact]
    public void Ban_risk_outranks_everything_including_all_of_it_at_once()
        => Assert.Equal("ban-risk", GameStateStrip.For(Everything())[0].Id);

    [Fact]
    public void The_full_order_is_the_one_that_was_agreed()
    {
        // Account first, then "nothing loads", then "some things do not load", then "this may be
        // stale", then "other players", then "another tool owns this".
        Assert.Equal(new[]
        {
            "ban-risk",
            "launch-options",
            "framework-missing",
            "setup-drift",
            "steam-updated",
            "stale-loader",
            "load-order-prefix",
            "coop-launcher",
            "mp-desync",
            "backup-waiting",
            "vortex-redeployed",
        }, Ids(Everything()));
    }

    [Fact]
    public void Adding_a_lesser_condition_never_displaces_a_greater_one()
    {
        // The failure this pins is the one the old layout actually had: a low-consequence state
        // rendering above a high-consequence one because it was declared first.
        Assert.Equal(new[] { "ban-risk" }, Ids(Only("ban-risk")));
        Assert.Equal(new[] { "ban-risk", "vortex-managed" }, Ids(Only("ban-risk") with { VortexManaged = true }));
        Assert.Equal("ban-risk", Ids(Everything())[0]);
    }

    [Fact]
    public void Vortex_says_one_thing_at_a_time()
    {
        // Re-deployed SUPERSEDES managed — same folder, same fact, one step worse. Two Vortex chips
        // side by side would read as two separate problems.
        var both = new GameStateConditions { VortexReDeployed = true, VortexManaged = true };

        Assert.Equal(new[] { "vortex-redeployed" }, Ids(both));
    }

    [Fact]
    public void Ban_risk_can_never_be_dismissed_and_the_informational_ones_can()
    {
        // The one dismiss rule, stated once: a chip is dismissible only when dismissing hides
        // nothing that is still true.
        var chips = GameStateStrip
            .For(Everything() with { VortexReDeployed = false, VortexManaged = true })
            .ToDictionary(c => c.Id);

        Assert.False(chips["ban-risk"].Dismissible);
        Assert.False(chips["launch-options"].Dismissible);
        Assert.False(chips["framework-missing"].Dismissible);
        Assert.False(chips["mp-desync"].Dismissible);

        Assert.True(chips["setup-drift"].Dismissible);
        Assert.True(chips["vortex-managed"].Dismissible);
    }

    [Fact]
    public void Mark_as_rechecked_is_an_action_and_not_a_dismissal()
    {
        // It re-records the build baseline. Keeping that distinction is what lets the strip state
        // one dismiss rule and still carry this button.
        var steam = GameStateStrip.For(Only("steam-updated"))[0];

        Assert.False(steam.Dismissible);
        Assert.Equal("Mark as rechecked", steam.ActionLabel);
    }

    [Fact]
    public void The_old_loader_chip_says_both_dates_and_is_marked_checked_not_dismissed()
    {
        // A17. Dismissing for the session would bring it back every launch; marking it checked records the
        // executable it was checked against, so only the next patch brings it back. Below UPDATED: that one
        // is a fact from Steam, this one an inference from file dates.
        var chip = GameStateStrip.For(Only("stale-loader"))[0];

        Assert.Equal(StaleSentence, chip.Detail);
        Assert.Equal(GameStateSeverity.Warning, chip.Severity);
        Assert.False(chip.Dismissible);
        Assert.Equal("Mark as checked", chip.ActionLabel);
        Assert.Empty(GameStateStrip.For(new GameStateConditions { StaleLoader = " " }));
    }

    [Fact]
    public void The_framework_chip_carries_the_sentence_the_launcher_learned_to_say()
    {
        // Wave 3 taught this summary to name WHICH PART is missing — "loader present, runtime
        // missing" rather than "Missing: UE4SS" — and until this wave it was bound in no XAML file
        // at all: computed on every reload and rendered by nothing.
        var chip = GameStateStrip.For(new GameStateConditions
        {
            MissingFrameworks = "UE4SS — loader present, runtime missing",
        })[0];

        Assert.Contains("loader present, runtime missing", chip.Detail);
        Assert.Contains("will not load", chip.Detail);
    }

    [Fact]
    public void A_blank_summary_is_not_a_condition()
    {
        // HasMissingFrameworks is a count; a whitespace string must not manufacture a chip that
        // names nothing.
        Assert.Empty(GameStateStrip.For(new GameStateConditions { MissingFrameworks = "   " }));
        Assert.Empty(GameStateStrip.For(new GameStateConditions { MpWarning = "" }));
    }

    [Fact]
    public void The_steam_chip_falls_back_to_a_sentence_when_the_message_is_missing()
    {
        var withMessage = GameStateStrip.For(Only("steam-updated") with { SteamMessage = "Steam updated ELDEN RING." })[0];
        Assert.Equal("Steam updated ELDEN RING.", withMessage.Detail);

        Assert.Contains("rechecking", GameStateStrip.For(Only("steam-updated"))[0].Detail);
    }

    [Fact]
    public void Every_chip_says_the_consequence_not_the_definition()
    {
        // The pattern the LOADER and BAN RISK copy already prove works on someone who has never
        // modded: say what happens, not what the thing is. A detail shorter than its own label has
        // almost certainly reverted to naming the thing.
        foreach (var chip in GameStateStrip.For(Everything()))
        {
            Assert.False(string.IsNullOrWhiteSpace(chip.Detail));
            Assert.True(chip.Detail.Length > chip.Label.Length, chip.Id + " explains nothing");
            Assert.EndsWith(".", chip.Detail);
        }
    }

    [Fact]
    public void Chip_ids_are_stable_kebab_case_because_a_harness_keys_on_them()
    {
        // Automation identity outlives display copy — this repo treats microcopy as something to
        // keep improving, so a harness keyed on the LABEL goes red for no behavioural reason.
        // See .claude/rules/automation-ids.md.
        foreach (var chip in GameStateStrip.For(Everything()))
        {
            Assert.Equal(chip.Id.ToLowerInvariant(), chip.Id);
            Assert.DoesNotContain(" ", chip.Id);
            Assert.DoesNotContain(".", chip.Id);
        }
    }

    [Fact]
    public void The_lead_chip_is_the_most_consequential_one_whatever_its_severity()
    {
        // The lead reads as a full sentence with no interaction — what stops the highest-consequence
        // line being the smallest thing on the screen.
        Assert.Equal("ban-risk", GameStateStrip.LeadFor(GameStateStrip.For(Everything()))!.Id);

        // And it does NOT gate on Danger. The rig proved why: Windrose's only news is "Steam updated
        // this game", which was a full-width banner carrying its sentence and a one-click "Mark as
        // rechecked". Behind a severity gate it collapsed to a four-letter chip reading UPDATED with
        // both a tap away. Fewer surfaces must mean less clutter, never less information.
        var mildOnly = GameStateStrip.For(new GameStateConditions { SetupDrift = true, VortexManaged = true });
        Assert.Equal("setup-drift", GameStateStrip.LeadFor(mildOnly)!.Id);

        var informationalOnly = GameStateStrip.For(new GameStateConditions { VortexManaged = true });
        Assert.Equal("vortex-managed", GameStateStrip.LeadFor(informationalOnly)!.Id);

        Assert.Null(GameStateStrip.LeadFor(GameStateStrip.For(Nothing)));
        Assert.Null(GameStateStrip.LeadFor(null));
    }

    [Fact]
    public void Nothing_that_had_a_sentence_before_is_reduced_to_a_label()
    {
        // Every one of the eight surfaces this strip replaced showed the user a sentence. The chip
        // row is the index; the lead is the sentence. Assert on each condition ALONE, which is the
        // case where there is nothing else to tap and the chip label would be all there was.
        foreach (var id in new[]
                 {
                     "ban-risk", "launch-options", "framework-missing", "setup-drift",
                     "steam-updated", "stale-loader", "coop-launcher", "mp-desync", "vortex-redeployed", "vortex-managed",
                 })
        {
            var lead = GameStateStrip.LeadFor(GameStateStrip.For(Only(id)));
            Assert.NotNull(lead);
            Assert.Equal(id, lead!.Id);
        }
    }

    [Fact]
    public void Severity_is_assigned_by_what_breaks_not_by_where_it_used_to_render()
    {
        var chips = GameStateStrip.For(Everything()).ToDictionary(c => c.Id);

        // These three stop mods loading, or worse. Two used to be inline text beside the theme
        // picker; one rendered nowhere at all.
        Assert.Equal(GameStateSeverity.Danger, chips["ban-risk"].Severity);
        Assert.Equal(GameStateSeverity.Danger, chips["launch-options"].Severity);
        Assert.Equal(GameStateSeverity.Danger, chips["framework-missing"].Severity);

        // This one costs nothing and used to take a full-width bar above the mod list.
        Assert.Equal(GameStateSeverity.Info, GameStateStrip.For(Only("vortex-managed"))[0].Severity);
    }

    [Fact]
    public void Only_ban_risk_renders_in_the_danger_colour()
    {
        // Three chips at Danger severity all rendered red, so a game with a missing framework and a
        // launch option to set read as three alarms in a row, and the one that can cost an account
        // stopped standing out. Severity still orders them; colour is its own decision.
        var chips = GameStateStrip.For(Everything()).ToDictionary(c => c.Id);

        Assert.Equal(GameStateTone.Danger, chips["ban-risk"].Tone);
        Assert.Equal(GameStateTone.Caution, chips["launch-options"].Tone);
        Assert.Equal(GameStateTone.Notice, chips["framework-missing"].Tone);
        Assert.Single(chips.Values, c => c.Tone == GameStateTone.Danger);

        // Recolouring is not a demotion: both still stop mods loading, so they keep their rank.
        Assert.Equal(GameStateSeverity.Danger, chips["launch-options"].Severity);
        Assert.Equal(GameStateSeverity.Danger, chips["framework-missing"].Severity);
    }

    [Fact]
    public void The_other_chips_keep_the_colours_they_had()
    {
        var chips = GameStateStrip.For(Everything()).ToDictionary(c => c.Id);

        foreach (var id in new[] { "setup-drift", "steam-updated", "stale-loader", "coop-launcher", "mp-desync", "vortex-redeployed" })
            Assert.Equal(GameStateTone.Accent, chips[id].Tone);
        Assert.Equal(GameStateTone.Quiet, chips["backup-waiting"].Tone);
        Assert.Equal(GameStateTone.Quiet, GameStateStrip.For(Only("vortex-managed"))[0].Tone);
    }

    [Fact]
    public void An_open_sentence_survives_a_rebuild()
    {
        // A toggle or a rescan must not yank the sentence someone is reading.
        var chips = GameStateStrip.For(Everything() with { BanRisk = false, LaunchOptionsNeeded = false, MissingFrameworks = null });

        Assert.Equal("steam-updated", GameStateStrip.ExpandedFor(chips, "steam-updated")!.Id);
    }

    [Fact]
    public void But_it_yields_the_moment_something_worse_appears()
    {
        // FOUND ON THE RIG, not here. Uninstalling UE4SS from Windrose made framework-missing (Danger)
        // appear while steam-updated (Warning) was open, and the Warning kept the sentence - so the app
        // acquired a Danger condition and went on showing the milder one. The strip's whole thesis,
        // inverted by a convenience that preserved state without being told what outranks it.
        var before = GameStateStrip.For(new GameStateConditions { SteamUpdated = true });
        Assert.Equal("steam-updated", GameStateStrip.ExpandedFor(before, "steam-updated")!.Id);

        var after = GameStateStrip.For(new GameStateConditions
        {
            SteamUpdated = true,
            MissingFrameworks = "UE4SS — runtime present, loader missing",
        });

        Assert.Equal("framework-missing", GameStateStrip.ExpandedFor(after, "steam-updated")!.Id);
    }

    [Fact]
    public void A_lesser_condition_appearing_does_not_steal_the_sentence()
    {
        // The other direction has to hold too, or every rescan snaps you back to the top.
        var chips = GameStateStrip.For(new GameStateConditions { BanRisk = true, VortexManaged = true });

        Assert.Equal("ban-risk", GameStateStrip.ExpandedFor(chips, "ban-risk")!.Id);
        Assert.Equal("ban-risk", GameStateStrip.ExpandedFor(chips, "vortex-managed")!.Id);
    }

    [Fact]
    public void Equal_severity_keeps_what_the_user_had_open()
    {
        // launch-options and framework-missing are both Danger. Neither outranks the other, so the one
        // being read stays - "at least as severe", not "strictly more severe".
        var chips = GameStateStrip.For(new GameStateConditions
        {
            LaunchOptionsNeeded = true,
            MissingFrameworks = "UE4SS — loader present, runtime missing",
        });

        Assert.Equal("framework-missing", GameStateStrip.ExpandedFor(chips, "framework-missing")!.Id);
        Assert.Equal("launch-options", GameStateStrip.ExpandedFor(chips, null)!.Id);
    }

    [Fact]
    public void A_chip_that_went_away_hands_the_sentence_to_the_lead()
    {
        var chips = GameStateStrip.For(new GameStateConditions { SteamUpdated = true, VortexManaged = true });

        Assert.Equal("steam-updated", GameStateStrip.ExpandedFor(chips, "setup-drift")!.Id);
        Assert.Null(GameStateStrip.ExpandedFor(GameStateStrip.For(Nothing), "steam-updated"));
        Assert.Null(GameStateStrip.ExpandedFor(null, "steam-updated"));
    }

    private const string PrefixSentence = "3 plugins carry a load-order prefix from 626.";

    [Fact]
    public void Load_order_prefixes_that_break_plugins_warn_and_stay()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions { LoadOrderPrefixed = PrefixSentence, LoadOrderPrefixBreaks = true }));
        Assert.Equal(GameStateSeverity.Warning, chip.Severity);
        Assert.Equal(PrefixSentence, chip.Detail);
        Assert.Equal("Undo", chip.ActionLabel);
        Assert.False(chip.Dismissible);
        Assert.NotEqual(GameStateTone.Danger, chip.Tone);
    }

    [Fact]
    public void Load_order_prefixes_that_order_paks_are_info_below_the_warnings()
    {
        var chips = GameStateStrip.For(new GameStateConditions
        {
            LoadOrderPrefixed = "4 mod files carry a load-order prefix from 626.",
            MpWarning = "2 enabled mods may desync co-op.",
            HeldBackup = "12 mods and 79 save files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.",
        });
        Assert.Equal(new[] { "mp-desync", "load-order-prefix", "backup-waiting" }, chips.Select(c => c.Id).ToArray());
        var chip = chips[1];
        Assert.Equal(GameStateSeverity.Info, chip.Severity);
        Assert.True(chip.Dismissible);
        Assert.Equal("Undo", chip.ActionLabel);
    }

    [Fact]
    public void Load_order_prefixes_undo_cannot_clear_can_be_put_away()
    {
        // Every remaining prefix is blocked (its original name is taken), so Undo can never clear the
        // chip. A chip that cannot be acted away and cannot be dismissed nags forever; this one says what
        // is wrong and can be dismissed for the session like the other informational chips.
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            LoadOrderPrefixed = "1 file carries 626's load-order prefix, but its original name is taken; see the status for which.",
            LoadOrderPrefixBreaks = true,
            LoadOrderPrefixStuck = true,
        }));
        Assert.True(chip.Dismissible);
        Assert.Equal(GameStateSeverity.Warning, chip.Severity);
        Assert.Equal("Undo", chip.ActionLabel);
    }

    private const string StaleSentence =
        "REFramework (dinput8.dll, 2025-03-10) is older than the game's executable (MonsterHunterWilds.exe, 2026-08-17).";

    private static GameStateConditions Everything() => new()
    {
        BanRisk = true,
        LaunchOptionsNeeded = true,
        MissingFrameworks = "UE4SS — loader present, runtime missing",
        SetupDrift = true,
        SteamUpdated = true,
        StaleLoader = StaleSentence,
        LoadOrderPrefixed = PrefixSentence,
        LoadOrderPrefixBreaks = true,
        CoopLauncherMissing = true,
        MpWarning = "2 enabled mods may desync co-op.",
        VortexReDeployed = true,
        VortexManaged = true,
        HeldBackup = "12 mods and 79 save files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so.",
    };

    private static GameStateConditions Only(string id) => id switch
    {
        "ban-risk" => new GameStateConditions { BanRisk = true },
        "launch-options" => new GameStateConditions { LaunchOptionsNeeded = true },
        "framework-missing" => new GameStateConditions { MissingFrameworks = "UE4SS — loader present, runtime missing" },
        "setup-drift" => new GameStateConditions { SetupDrift = true },
        "steam-updated" => new GameStateConditions { SteamUpdated = true },
        "stale-loader" => new GameStateConditions { StaleLoader = StaleSentence },
        "coop-launcher" => new GameStateConditions { CoopLauncherMissing = true },
        "mp-desync" => new GameStateConditions { MpWarning = "2 enabled mods may desync co-op." },
        "vortex-redeployed" => new GameStateConditions { VortexReDeployed = true },
        "vortex-managed" => new GameStateConditions { VortexManaged = true },
        "backup-waiting" => new GameStateConditions { HeldBackup = "12 mods and 79 save files from an earlier backup are waiting for this game \u2014 nothing is put back until you say so." },
        "load-order-prefix" => new GameStateConditions { LoadOrderPrefixed = PrefixSentence, LoadOrderPrefixBreaks = true },
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "unknown condition"),
    };

    [Fact]
    public void A_backup_waiting_for_a_game_is_INFO_because_nothing_about_it_is_broken()
    {
        // It is the good news case: somebody rebuilt a machine, reinstalled a game, and their mods
        // are already here. Rendering that at Danger would teach people to ignore the colour that
        // means "your account".
        var chip = GameStateStrip.For(Only("backup-waiting"))[0];

        Assert.Equal(GameStateSeverity.Info, chip.Severity);
        Assert.Equal("Put it back", chip.ActionLabel);
        Assert.True(chip.Dismissible);            // nothing is lost by putting it away; it is still held
        Assert.Contains("12 mods and 79 save files", chip.Detail);
        Assert.Contains("nothing is put back until you", chip.Detail);
    }

    [Fact]
    public void A_waiting_backup_never_outranks_a_thing_that_is_actually_wrong()
    {
        // The whole point of the ordering. Reinstalling a game is exactly when a framework goes
        // missing, so these two turn up together more often than either does alone.
        var both = Only("backup-waiting") with { MissingFrameworks = "UE4SS - runtime missing" };

        Assert.Equal(new[] { "framework-missing", "backup-waiting" }, Ids(both));
    }

    [Fact]
    public void A_missing_master_shows_an_amber_chip_that_says_what_the_game_will_do()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = new[] { new ModManager.Core.Plugins.MissingMaster("Patch.esp", "SkyUI_SE.esp", "SkyUI_SE") },
        }), ch => ch.Id == "missing-master");
        Assert.Equal("MISSING MASTER", chip.Label);
        Assert.Equal("Patch.esp needs SkyUI_SE.esp, which isn't turned on. The game will switch Patch.esp off when it starts.", chip.Detail);
        Assert.Equal("Turn on SkyUI_SE.esp", chip.ActionLabel);
        Assert.Equal(GameStateTone.Caution, chip.Tone);
        Assert.False(chip.Dismissible);
    }

    [Fact]
    public void A_plugin_the_game_already_switched_off_says_so()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = new[] { new ModManager.Core.Plugins.MissingMaster("Patch.esp", "SkyUI_SE.esp", "SkyUI_SE", TurnedOffByGame: true) },
        }), ch => ch.Id == "missing-master");
        Assert.Equal("Patch.esp needs SkyUI_SE.esp, which isn't turned on, so the game switched Patch.esp off.", chip.Detail);
        Assert.Equal("Turn on SkyUI_SE.esp", chip.ActionLabel);
    }

    [Fact]
    public void A_missing_master_626_does_not_hold_has_no_action_and_counts_the_rest()
    {
        var chip = Assert.Single(GameStateStrip.For(new GameStateConditions
        {
            MissingMasters = new[]
            {
                new ModManager.Core.Plugins.MissingMaster("Patch.esp", "SkyUI_SE.esp", null),
                new ModManager.Core.Plugins.MissingMaster("Other.esp", "Lib.esm", null),
            },
        }), ch => ch.Id == "missing-master");
        Assert.Null(chip.ActionLabel);
        Assert.EndsWith(" 1 more plugin has the same problem.", chip.Detail);
    }
}
