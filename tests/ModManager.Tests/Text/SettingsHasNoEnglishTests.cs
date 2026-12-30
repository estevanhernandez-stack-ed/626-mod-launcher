namespace ModManager.Tests.Text;

/// <summary>
/// The per-surface zero (L3c for Settings, L5 for each surface after). A surface is a XAML file and its code-behind. Neither
/// half holds a letter-bearing literal that is not a Loc key or marked not-prose, and the XAML holds no prose literal beyond
/// the kept ones. A failure lists each line and literal. To add a surface, add a row to <see cref="Surfaces"/>: the file
/// stem under src/ModManager.App and the count of XAML literals it keeps on purpose (0 for most).
/// </summary>
public class SettingsHasNoEnglishTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ModManager.Core")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string App(string file) => Path.Combine(RepoRoot(), "src", "ModManager.App", file);

    public static IEnumerable<object[]> Surfaces() =>
    [
        ["SettingsDialog", 0],
        ["CharacterEditDialog", 0],
        ["DesktopIconsDialog", 0],
        ["DiscoveryReviewDialog", 0],
        ["Frameworks/FrameworkInstallDialog", 0],
        ["Frameworks/FrameworkUnrecognizedNudgeDialog", 0],
        ["IdentifyReviewDialog", 0],
        ["IniEdit/IniEditorDialog", 0],
        ["LibraryCheckDialog", 0],
        ["ManualMatchDialog", 0],
        ["NewThemeDialog", 0],
        ["HintBar", 0],
        ["NexusCatalogDialog", 0],
        ["NexusModDetailDialog", 0],
        ["PatchDayDialog", 0],
        ["ProfilesDialog", 0],
        ["SafeClearDialog", 0],
        ["SaveOfferDialog", 0],
        ["Tools/ToolConfigureDialog", 0],
        ["UpdateModsDialog", 0],
        ["UpdatesView", 0],
        ["Vortex/VortexTakeoverDialog", 0],
        ["Tools/ToolsPanel", 0],
        ["NexusCatalogView", 0],
        ["LibraryView", 0],
        ["GameSetupDialog", 0],
        ["AddGameDialog", 0],
        ["SavesDialog", 0],
        ["MainWindow", 0],
    ];

    [Theory, MemberData(nameof(Surfaces))]
    public void The_surfaces_C_sharp_holds_no_unkeyed_literal(string surface, int keptXaml)
    {
        _ = keptXaml;
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App(surface + ".xaml.cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in {surface}.xaml.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    [Fact]
    public void The_tool_launcher_holds_no_unkeyed_literal()
    {
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App("Tools/ToolLauncher.cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in ToolLauncher.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    [Theory]
    [InlineData("MainViewModel")]
    [InlineData("ModRowViewModel")]
    [InlineData("FrameworkRowViewModel")]
    public void The_main_view_models_hold_no_unkeyed_literal(string viewModel)
    {
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App($"ViewModels/{viewModel}.cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in {viewModel}.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    [Fact]
    public void The_library_view_model_holds_no_unkeyed_literal()
    {
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App("ViewModels/LibraryViewModel.cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in LibraryViewModel.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    /// <summary>
    /// The services L5 converted, and the README renderer. The strict scan runs on these files. The rest of Services holds
    /// identifiers, keys and file names, and <c>AppProseFenceTests</c> holds the whole folder at its empty baseline.
    /// </summary>
    [Theory]
    [InlineData("Services/AgentToolService")]
    [InlineData("Services/EaLibrary")]
    [InlineData("Services/GameDefinitionResolver")]
    [InlineData("Services/LaunchVerifier")]
    [InlineData("Services/LauncherService")]
    [InlineData("Services/LibraryCheckService")]
    [InlineData("Services/ModNameIndexSource")]
    [InlineData("Services/ModSites")]
    [InlineData("Services/NexusKeyValidator")]
    [InlineData("Services/NexusOAuthService")]
    [InlineData("Services/NexusUpdatePoll")]
    [InlineData("Services/PluginFeedSource")]
    [InlineData("Services/PluginHost")]
    [InlineData("Services/PluginsTxtWriteCheck")]
    [InlineData("Services/RegistrationRepairService")]
    [InlineData("Services/SaveEditorService")]
    [InlineData("Services/SaveLocator")]
    [InlineData("Services/SaveWriteRiskPrompt")]
    [InlineData("Services/SteamService")]
    [InlineData("Services/ThemeService")]
    [InlineData("Services/TrayIcon")]
    [InlineData("ReadmeRenderer")]
    public void The_converted_services_hold_no_unkeyed_literal(string file)
    {
        var left = AppCodeScanner.Unkeyed(File.ReadAllText(App(file + ".cs")));
        Assert.True(left.Count == 0,
            $"{left.Count} unkeyed literal(s) in {file}.cs:\n"
            + string.Join("\n", left.Select(l => $"  line {l.Line}: \"{l.Literal}\"")));
    }

    [Theory, MemberData(nameof(Surfaces))]
    public void The_surfaces_XAML_holds_only_its_kept_prose_literals(string surface, int keptXaml)
        => Assert.Equal(keptXaml, XamlProseScanner.CountAll(File.ReadAllText(App(surface + ".xaml"))));
}
