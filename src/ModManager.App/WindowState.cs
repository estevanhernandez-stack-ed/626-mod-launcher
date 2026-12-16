using ModManager.App.Text;
using ModManager.Core;
using ModManager.Core.Library;

namespace ModManager.App;

/// <summary>Which surface the main window shows. The Nexus catalog counts as Game: it is built fresh on each open.</summary>
internal enum ShellView { Library, Game, Updates }

/// <summary>What a language switch carries from the old main window to the new one (L8a). In memory only, never written.</summary>
internal sealed record WindowState(
    Windows.Graphics.RectInt32 Bounds,
    bool Maximized,
    ShellView View,
    string ModFilterText,
    string LibrarySearch,
    string? SourceFilter,
    EngineTier? TierFilter,
    bool BanRiskOnly,
    string ActiveMode,
    bool LoadOrderMode,
    ModGrouping Grouping,
    string? ChipsGameId,
    string? ExpandedChip,
    IReadOnlyList<string> DismissedChips,
    bool SuppressOwnedToggleWarning,
    HeldText Status,
    HeldText CheckMessage,
    HeldText CheckUndoMessage,
    bool ReopenSettings);
