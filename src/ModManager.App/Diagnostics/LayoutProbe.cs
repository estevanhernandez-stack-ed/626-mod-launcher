#if DEBUG
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using ModManager.Core.Diagnostics;
using Windows.Foundation;

namespace ModManager.App.Diagnostics;

/// <summary>
/// L7's in-app layout probe, Debug builds only. When <c>MMB_LAYOUT_PROBE</c> names a folder, a harness drops
/// <c>request.json</c> there; after one idle layout pass the probe measures every visible TextBlock in the window and its
/// open popups, classifies clipped and overflowing text through <see cref="LayoutRules"/>, writes
/// <c>&lt;folder&gt;/&lt;culture&gt;/&lt;surface&gt;.&lt;size&gt;.json</c> and deletes the request. Any failure writes
/// <c>probe-error.txt</c> and deletes the request, so the harness never waits forever. UIA cannot see trimming; this can.
/// </summary>
internal static class LayoutProbe
{
    private const string FolderVariable = "MMB_LAYOUT_PROBE"; // not-prose: developer diagnostics
    private const string RequestName = "request.json"; // not-prose: developer diagnostics
    private const string ErrorName = "probe-error.txt"; // not-prose: developer diagnostics
    private const string LogName = "probe-log.txt"; // not-prose: developer diagnostics
    private const string ChineseCulture = "zh-Hans"; // not-prose: developer diagnostics

    // Families that carry the CJK glyphs themselves. Anything else set explicitly may render tofu or a poor fallback.
    private static readonly string[] CjkFamilies =
        ["Microsoft YaHei", "Microsoft YaHei UI", "SimSun", "DengXian"]; // not-prose: developer diagnostics

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    // Kept alive for the life of the process: a collected watcher stops raising events.
    private static FileSystemWatcher? _watcher;
    private static Window? _window;
    private static string _folder = string.Empty;
    private static int _queued;

    private sealed record ProbeRequest(string? Surface, string? Size);

    public static void Start(Window window)
    {
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (string.IsNullOrWhiteSpace(folder) || _watcher is not null) return;

        _folder = Path.GetFullPath(folder);
        Directory.CreateDirectory(_folder);
        _window = window;
        _watcher = new FileSystemWatcher(_folder, RequestName)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        _watcher.Created += (_, _) => Enqueue();
        _watcher.Changed += (_, _) => Enqueue();
        _watcher.Renamed += (_, _) => Enqueue(); // an atomic temp-then-rename write arrives as a rename
        _watcher.EnableRaisingEvents = true;

        // A request dropped before the window came up.
        if (File.Exists(Path.Combine(_folder, RequestName))) Enqueue();
    }

    /// <summary>Coalesces the watcher's burst of events into one run, posted after layout.</summary>
    private static void Enqueue()
    {
        if (Interlocked.Exchange(ref _queued, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(150); // let the writer finish and close the file
            var window = _window;
            if (window is null || !window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, Run))
                Interlocked.Exchange(ref _queued, 0);
        });
    }

    private static void Run()
    {
        Interlocked.Exchange(ref _queued, 0);
        var request = Path.Combine(_folder, RequestName);
        if (!File.Exists(request)) return;
        try
        {
            TryDelete(Path.Combine(_folder, ErrorName)); // a stale error must not answer this request
            var watch = Stopwatch.StartNew();
            var req = ReadRequest(request);
            var surface = Checked(req?.Surface);
            var size = Checked(req?.Size);

            var culture = CultureInfo.CurrentUICulture.Name;
            if (culture.Length == 0) culture = "invariant"; // not-prose: developer diagnostics
            var stats = new Stats();
            var findings = Measure(_window!, string.Equals(culture, ChineseCulture, StringComparison.OrdinalIgnoreCase), stats);
            if (stats.Measured == 0)
                throw new InvalidOperationException("The layout probe measured 0 TextBlocks: the walk saw no visible text, so no report was written."); // not-prose: developer diagnostics

            var file = Path.Combine(_folder, culture, $"{surface}.{size}.json"); // not-prose: developer diagnostics
            new LayoutReport(culture, surface, size, findings).Save(file);
            watch.Stop();
            AppendLog(string.Create(CultureInfo.InvariantCulture,
                $"{DateTime.UtcNow:O} {culture} {surface}.{size}: {stats.Measured} TextBlocks measured, {findings.Count} findings, {stats.ZeroClones} clones measured 0 wide, {watch.ElapsedMilliseconds} ms, default fonts [{stats.Defaults}]")); // not-prose: developer diagnostics
            File.Delete(request);
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(_folder, ErrorName), ex.ToString()); } catch (IOException) { }
            TryDelete(request);
        }
    }

    private static ProbeRequest? ReadRequest(string request)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return JsonSerializer.Deserialize<ProbeRequest>(File.ReadAllText(request), JsonOpts); }
            catch (IOException) when (attempt < 5) { Thread.Sleep(50); }
        }
    }

    /// <summary>A surface or size becomes a file name: refuse anything that could leave the folder.</summary>
    private static string Checked(string? part)
    {
        if (string.IsNullOrWhiteSpace(part) || part.Contains("..", StringComparison.Ordinal)
            || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new InvalidDataException($"The request needs a plain surface and size, got '{part}'."); // not-prose: developer diagnostics
        return part;
    }

    private sealed class Stats
    {
        public int Measured;
        public int ZeroClones;
        public string Defaults = string.Empty;
    }

    private static List<LayoutFinding> Measure(Window window, bool checkFonts, Stats stats)
    {
        var findings = new List<LayoutFinding>();
        var roots = new List<UIElement>();
        if (window.Content is UIElement content)
        {
            roots.Add(content);
            if (content.XamlRoot is { } xr)
                foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xr))
                    if (popup.Child is { } child) roots.Add(child);
        }
        var defaultFamilies = DefaultFamilies();
        stats.Defaults = string.Join(" | ", defaultFamilies);

        foreach (var root in roots)
        {
            var stack = new Stack<DependencyObject>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (node is UIElement { Visibility: not Visibility.Visible }) continue;
                if (node is TextBlock tb && tb.ActualWidth > 0 && !string.IsNullOrEmpty(tb.Text))
                    MeasureOne(tb, root, checkFonts, defaultFamilies, findings, stats);
                var count = VisualTreeHelper.GetChildrenCount(node);
                for (var i = count - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
        return findings;
    }

    private static void MeasureOne(TextBlock tb, UIElement root, bool checkFonts, HashSet<string> defaultFamilies,
        List<LayoutFinding> findings, Stats stats)
    {
        stats.Measured++;
        var wraps = tb.TextWrapping != TextWrapping.NoWrap;

        // Off-tree clones: never added to the live tree, so the probe changes nothing it measures.
        var single = Clone(tb, TextWrapping.NoWrap);
        single.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var atWidth = Clone(tb, tb.TextWrapping);
        atWidth.Measure(new Size(tb.ActualWidth, double.PositiveInfinity));
        if (single.DesiredSize.Width <= 0) stats.ZeroClones++;

        var bounds = tb.TransformToVisual(root).TransformBounds(new Rect(0, 0, tb.ActualWidth, tb.ActualHeight));
        var (clipRight, clipBottom) = NearestClip(tb, root);

        var m = new TextMeasure(tb.IsTextTrimmed, wraps, tb.ActualWidth, tb.ActualHeight,
            single.DesiredSize.Width, atWidth.DesiredSize.Height, bounds.Right, bounds.Bottom, clipRight, clipBottom);
        var classified = LayoutRules.Classify(m);
        var fontFinding = checkFonts ? FontFinding(tb, defaultFamilies) : null;
        if (classified.Count == 0 && fontFinding is null) return;

        var id = IdOf(tb);
        foreach (var (kind, needed, actual) in classified)
            findings.Add(new LayoutFinding(kind, id, nameof(TextBlock), tb.Text, Math.Round(needed, 1), Math.Round(actual, 1)));
        if (fontFinding is { } family)
            findings.Add(new LayoutFinding(LayoutKinds.Font, id, family, tb.Text, 0, 0));
    }

    private static TextBlock Clone(TextBlock tb, TextWrapping wrapping) => new()
    {
        Text = tb.Text,
        FontFamily = tb.FontFamily,
        FontSize = tb.FontSize,
        FontWeight = tb.FontWeight,
        FontStyle = tb.FontStyle,
        FontStretch = tb.FontStretch,
        CharacterSpacing = tb.CharacterSpacing,
        Padding = tb.Padding,
        LineHeight = tb.LineHeight,
        LineStackingStrategy = tb.LineStackingStrategy,
        IsTextScaleFactorEnabled = tb.IsTextScaleFactorEnabled,
        TextWrapping = wrapping,
    };

    /// <summary>
    /// The nearest ancestor that clips, as right and bottom in the root's space. A scroll viewer ends the walk: it clips
    /// only on an axis it does not scroll (scroll bar Disabled), since text on a scrolling axis is reachable, not lost.
    /// </summary>
    private static (double? Right, double? Bottom) NearestClip(FrameworkElement tb, UIElement root)
    {
        DependencyObject? cur = VisualTreeHelper.GetParent(tb);
        while (cur is not null && !ReferenceEquals(cur, root))
        {
            if (cur is ScrollContentPresenter or ScrollViewer)
            {
                var viewer = cur as ScrollViewer ?? FindViewer(cur);
                if (viewer is null) return BoundsOf((FrameworkElement)cur, root, true, true);
                return BoundsOf(viewer, root,
                    viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled,
                    viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled);
            }
            if (cur is FrameworkElement { Clip: not null } clipped)
                return BoundsOf(clipped, root, true, true);
            cur = VisualTreeHelper.GetParent(cur);
        }
        return (null, null);
    }

    private static ScrollViewer? FindViewer(DependencyObject from)
    {
        for (var p = VisualTreeHelper.GetParent(from); p is not null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is ScrollViewer sv) return sv;
            if (p is ScrollContentPresenter) return null;
        }
        return null;
    }

    private static (double? Right, double? Bottom) BoundsOf(FrameworkElement fe, UIElement root, bool right, bool bottom)
    {
        if (!right && !bottom) return (null, null);
        var r = fe.TransformToVisual(root).TransformBounds(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight));
        return (right ? r.Right : null, bottom ? r.Bottom : null);
    }

    /// <summary>AutomationId, else Name, else the nearest named ancestor with the type: <c>SettingsNexusGroup&gt;TextBlock</c>.</summary>
    private static string IdOf(TextBlock tb)
    {
        var own = NameOf(tb);
        if (own is not null) return own;
        for (var p = VisualTreeHelper.GetParent(tb); p is not null; p = VisualTreeHelper.GetParent(p))
            if (NameOf(p) is { } up) return up + ">" + nameof(TextBlock);
        return nameof(TextBlock);
    }

    private static string? NameOf(DependencyObject d)
    {
        var aid = AutomationProperties.GetAutomationId(d);
        if (!string.IsNullOrEmpty(aid)) return aid;
        return d is FrameworkElement { Name: { Length: > 0 } name } ? name : null;
    }

    /// <summary>The theme's default family names: WinUI falls back from them to a CJK font on its own.</summary>
    private static HashSet<string> DefaultFamilies()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "XamlAutoFontFamily" }; // not-prose: developer diagnostics
        if (Application.Current.Resources.TryGetValue("ContentControlThemeFontFamily", out var value) // not-prose: developer diagnostics
            && value is FontFamily family)
            set.Add(family.Source);
        return set;
    }

    /// <summary>The family, when a TextBlock holds CJK text in an explicit family that cannot draw it; else null.</summary>
    private static string? FontFinding(TextBlock tb, HashSet<string> defaultFamilies)
    {
        if (!tb.Text.Any(c => c is >= '一' and <= '鿿')) return null;
        var source = tb.FontFamily?.Source;
        if (string.IsNullOrEmpty(source) || defaultFamilies.Contains(source)) return null;
        var names = source.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (names.Any(n => CjkFamilies.Contains(n, StringComparer.OrdinalIgnoreCase))) return null;
        return source;
    }

    private static void AppendLog(string line)
    {
        try { File.AppendAllText(Path.Combine(_folder, LogName), line + Environment.NewLine); } catch (IOException) { }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
#endif
