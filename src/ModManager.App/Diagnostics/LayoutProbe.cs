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
using ModManager.Core;
using ModManager.Core.Diagnostics;
using Windows.Foundation;

namespace ModManager.App.Diagnostics;

/// <summary>
/// L7's in-app layout probe, Debug builds only. When <c>MMB_LAYOUT_PROBE</c> names a folder, a harness drops
/// <c>request.json</c> there; after one idle layout pass the probe measures every visible TextBlock in the window and its
/// open popups, classifies clipped and overflowing text through <see cref="LayoutRules"/>, writes
/// <c>&lt;folder&gt;/&lt;culture&gt;/&lt;surface&gt;.&lt;size&gt;.json</c>. The request is deleted as soon as it is read. Any
/// failure writes <c>probe-error.txt</c>, so the harness never waits forever. UIA cannot see trimming; this can.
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

    private const string CloseAction = "close"; // not-prose: developer diagnostics
    private const string StatusAction = "status"; // not-prose: developer diagnostics

    /// <summary>
    /// A request. <c>action: "close"</c> hides every open ContentDialog and measures nothing. <c>action: "status"</c> sets
    /// a composed status line on the main window (L8a). <c>append: true</c> merges
    /// this run into the existing report (a scrolled surface measured in steps) instead of replacing it.
    /// </summary>
    private sealed record ProbeRequest(string? Surface, string? Size, string? Action, bool Append);

    public static void Start(Window window)
    {
        // A language switch built a new main window: answer from it with the same watcher (L8a).
        if (_watcher is not null) { _window = window; return; }
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        if (string.IsNullOrWhiteSpace(folder)) return;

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
        var consumed = false;
        try
        {
            TryDelete(Path.Combine(_folder, ErrorName)); // a stale error must not answer this request
            var watch = Stopwatch.StartNew();
            var req = ReadRequest(request);
            // Consumed at once: a harness that writes its next request when it sees this report must never lose it.
            File.Delete(request);
            consumed = true;
            if (req?.Action is { } action)
            {
                // L8a: a status line composed from the table, so the switch check can read it in the new language.
                if (string.Equals(action, StatusAction, StringComparison.Ordinal))
                {
                    if (_window is MainWindow main) main.ViewModel.SetStatus(() => Text.Loc.Format("MainVm_EnabledCount", 9001, 9002));
                    AppendLog(string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:O} status: set")); // not-prose: developer diagnostics
                    return;
                }
                if (!string.Equals(action, CloseAction, StringComparison.Ordinal))
                    throw new InvalidDataException($"Unknown probe action '{action}'."); // not-prose: developer diagnostics
                var hidden = CloseDialogs(_window!);
                AppendLog(string.Create(CultureInfo.InvariantCulture,
                    $"{DateTime.UtcNow:O} close: {hidden} ContentDialogs hidden")); // not-prose: developer diagnostics
                return;
            }
            var surface = Checked(req?.Surface);
            var size = Checked(req?.Size);

            var culture = CultureInfo.CurrentUICulture.Name;
            if (culture.Length == 0) culture = "invariant"; // not-prose: developer diagnostics
            var file = Path.Combine(_folder, culture, $"{surface}.{size}.json"); // not-prose: developer diagnostics
            var append = req!.Append;
            if (!append) TryDelete(file); // a stale report must not answer this request

            var stats = new Stats();
            var findings = Measure(_window!, string.Equals(culture, ChineseCulture, StringComparison.OrdinalIgnoreCase), stats);
            if (stats.Measured == 0 && !append)
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"The layout probe measured 0 TextBlocks ({stats.Covered} covered, {stats.Offscreen} off-screen, {stats.Failed} failed), so no report was written.")); // not-prose: developer diagnostics

            var counts = new ProbeCounts(stats.Measured, stats.Covered, stats.Offscreen, stats.Failed, stats.ZeroClones);
            if (append)
            {
                // A step of a scrolled surface: the report from the first step must be there to merge into.
                var prior = LayoutReport.Load(file)
                    ?? throw new InvalidOperationException($"An append request found no report to merge into at {file}."); // not-prose: developer diagnostics
                findings = Merge(prior.Findings, findings);
                if (ReadCounts(file) is { } before)
                    counts = new ProbeCounts(before.Measured + counts.Measured, before.Covered + counts.Covered,
                        before.Offscreen + counts.Offscreen, before.Failed + counts.Failed, before.ZeroClones + counts.ZeroClones);
            }

            // LayoutReport's own fields plus the probe's counts. LayoutReport.Load ignores the extra key.
            AtomicJson.WriteJsonAtomic(file, new ProbeReport(culture, surface, size, findings, counts));
            watch.Stop();
            // The error first: a harness that sees the log line must already see a per-element failure.
            if (stats.Failed > 0)
                File.WriteAllText(Path.Combine(_folder, ErrorName), string.Create(CultureInfo.InvariantCulture,
                    $"{stats.Failed} TextBlocks failed to measure; the report omits them. First failure:{Environment.NewLine}{stats.FirstFailure}")); // not-prose: developer diagnostics
            AppendLog(string.Create(CultureInfo.InvariantCulture,
                $"{DateTime.UtcNow:O} {culture} {surface}.{size}{(append ? " append" : "")}: {stats.Measured} TextBlocks measured, {stats.Covered} covered, {stats.Offscreen} off-screen, {stats.Failed} failed, {findings.Count} findings, {stats.ZeroClones} clones measured 0 wide, {watch.ElapsedMilliseconds} ms, default fonts [{stats.Defaults}]")); // not-prose: developer diagnostics
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(Path.Combine(_folder, ErrorName), ex.ToString()); } catch (IOException) { }
            // Once consumed, request.json may already be the harness's NEXT request: leave it.
            if (!consumed) TryDelete(request);
        }
    }

    /// <summary>Hides every open ContentDialog: the harness closes a dialog with no keystroke. Returns how many.</summary>
    private static int CloseDialogs(Window window)
    {
        if (window.Content?.XamlRoot is not { } xr) return 0;
        var dialogs = new List<ContentDialog>();
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xr))
        {
            if (popup.Child is null) continue;
            var stack = new Stack<DependencyObject>();
            stack.Push(popup.Child);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (node is ContentDialog cd) { dialogs.Add(cd); continue; }
                var count = VisualTreeHelper.GetChildrenCount(node);
                for (var i = 0; i < count; i++) stack.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
        foreach (var d in dialogs) d.Hide();
        return dialogs.Count;
    }

    /// <summary>Two runs' findings as one: the same kind, id and text once, with the larger needed width.</summary>
    private static List<LayoutFinding> Merge(IReadOnlyList<LayoutFinding> prior, IReadOnlyList<LayoutFinding> now)
    {
        var merged = new Dictionary<(string, string, string), LayoutFinding>();
        foreach (var f in prior.Concat(now))
        {
            var key = (f.Kind, f.Id, f.Text);
            if (!merged.TryGetValue(key, out var have) || f.Needed > have.Needed) merged[key] = f;
        }
        return merged.Values.ToList();
    }

    private sealed record CountsOnly(ProbeCounts? Probe);

    private static ProbeCounts? ReadCounts(string file)
    {
        try { return JsonSerializer.Deserialize<CountsOnly>(File.ReadAllText(file), JsonOpts)?.Probe; }
        catch (JsonException) { return null; }
        catch (IOException) { return null; }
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
        public int Covered;
        public int Offscreen;
        public int Failed;
        public int ZeroClones;
        public string? FirstFailure;
        public string Defaults = string.Empty;
    }

    private sealed record ProbeCounts(int Measured, int Covered, int Offscreen, int Failed, int ZeroClones);

    /// <summary>The report on disk: LayoutReport's fields plus <c>probe</c>, the counts behind them.</summary>
    private sealed record ProbeReport(string Culture, string Surface, string Size, IReadOnlyList<LayoutFinding> Findings,
        ProbeCounts Probe);

    /// <summary>A walk root: the window content or one open popup's child, its id anchor, its bounds in window space.</summary>
    private sealed record Root(UIElement Element, string Anchor, Rect Host);

    private static List<LayoutFinding> Measure(Window window, bool checkFonts, Stats stats)
    {
        var findings = new List<LayoutFinding>();
        if (window.Content is not FrameworkElement content) return findings;

        // Popups first: they sit on top, and window content under an open popup is covered.
        var roots = new List<Root>();
        if (content.XamlRoot is { } xr)
        {
            var n = 0;
            foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xr))
                if (popup.Child is FrameworkElement child)
                    roots.Add(new Root(child, "popup" + n++, HostBounds(child))); // not-prose: developer diagnostics
        }
        var popupBounds = roots.Select(r => r.Host).ToList();
        roots.Add(new Root(content, "root", HostBounds(content))); // not-prose: developer diagnostics

        var defaultFamilies = DefaultFamilies();
        stats.Defaults = string.Join(" | ", defaultFamilies);

        foreach (var root in roots)
        {
            var covers = ReferenceEquals(root.Element, content) ? popupBounds : null;
            var stack = new Stack<DependencyObject>();
            stack.Push(root.Element);
            while (stack.Count > 0)
            {
                var node = stack.Pop();
                if (node is UIElement { Visibility: not Visibility.Visible } or UIElement { Opacity: 0.0 }) continue;
                if (node is TextBlock tb && tb.ActualWidth > 0 && !string.IsNullOrEmpty(tb.Text))
                {
                    // One bad element is counted and reported; it never costs the rest of the run.
                    try
                    {
                        var host = HostBounds(tb);
                        if (!Intersects(host, root.Host)) stats.Offscreen++;
                        else if (!IsOnTop(tb, host, root, covers)) stats.Covered++;
                        else MeasureOne(tb, root, checkFonts, defaultFamilies, findings, stats);
                    }
                    catch (Exception ex)
                    {
                        stats.Failed++;
                        stats.FirstFailure ??= ex.ToString();
                    }
                }
                var count = VisualTreeHelper.GetChildrenCount(node);
                for (var i = count - 1; i >= 0; i--) stack.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
        return findings;
    }

    private static Rect HostBounds(FrameworkElement fe)
        => fe.TransformToVisual(null).TransformBounds(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight));

    private static bool Intersects(Rect a, Rect b)
        => a.Right > b.Left && a.Left < b.Right && a.Bottom > b.Top && a.Top < b.Bottom;

    private static bool Inside(Rect r, Point p) => p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;

    /// <summary>
    /// True when the TextBlock is what a person sees at its center (clamped to the root): the topmost hit there is the
    /// TextBlock, an ancestor or a descendant. Window content under an open popup is covered.
    /// </summary>
    private static bool IsOnTop(TextBlock tb, Rect host, Root root, List<Rect>? covers)
    {
        var x = Math.Clamp(host.X + host.Width / 2, root.Host.Left, Math.Max(root.Host.Left, root.Host.Right - 1));
        var y = Math.Clamp(host.Y + host.Height / 2, root.Host.Top, Math.Max(root.Host.Top, root.Host.Bottom - 1));
        var point = new Point(x, y);
        if (covers is not null && covers.Any(c => Inside(c, point))) return false;
        // Hit-testable elements only: with includeAllElements the topmost hit over the library was a transparent,
        // background-less Grid, and 201 of 204 visible TextBlocks read as covered (live, 2026-12-15).
        var top = VisualTreeHelper.FindElementsInHostCoordinates(point, root.Element, false).FirstOrDefault();
        return top is null || ReferenceEquals(top, tb) || IsAncestor(top, tb) || IsAncestor(tb, top);
    }

    private static bool IsAncestor(DependencyObject ancestor, DependencyObject of)
    {
        for (var p = VisualTreeHelper.GetParent(of); p is not null; p = VisualTreeHelper.GetParent(p))
            if (ReferenceEquals(p, ancestor)) return true;
        return false;
    }

    private static void MeasureOne(TextBlock tb, Root root, bool checkFonts, HashSet<string> defaultFamilies,
        List<LayoutFinding> findings, Stats stats)
    {
        var wraps = tb.TextWrapping != TextWrapping.NoWrap;

        // Off-tree clones: never added to the live tree, so the probe changes nothing it measures.
        var single = Clone(tb, TextWrapping.NoWrap);
        single.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var atWidth = Clone(tb, tb.TextWrapping);
        // Plus the tolerance: the clone's width rounds up (727 for a live 726.07), so at the bare live width a line that
        // fits wraps and reads as overflow.
        atWidth.Measure(new Size(tb.ActualWidth + LayoutRules.Tolerance, double.PositiveInfinity));

        var bounds = tb.TransformToVisual(root.Element).TransformBounds(new Rect(0, 0, tb.ActualWidth, tb.ActualHeight));
        var (clipRight, clipBottom) = NearestClip(tb, root.Element);

        var m = new TextMeasure(tb.IsTextTrimmed, wraps, tb.ActualWidth, tb.ActualHeight,
            single.DesiredSize.Width, atWidth.DesiredSize.Height, bounds.Right, bounds.Bottom, clipRight, clipBottom);
        var classified = LayoutRules.Classify(m);
        var fontFinding = checkFonts ? FontFinding(tb, defaultFamilies) : null;
        var id = classified.Count > 0 || fontFinding is not null ? IdOf(tb, root) : null;

        // Counted only once nothing above threw, so Measured and Failed never count one element twice.
        stats.Measured++;
        if (single.DesiredSize.Width <= 0) stats.ZeroClones++;
        if (id is null) return;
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
    /// The nearest ancestor that clips, as right and bottom in the root's space. A scroll viewer's content presenter (the
    /// viewport) ends the walk and clips only on an axis the viewer does not scroll (scroll bar Disabled): text on a
    /// scrolling axis is reachable, not lost. Reaching a ScrollViewer itself (its chrome) ends the walk with no clip.
    /// </summary>
    private static (double? Right, double? Bottom) NearestClip(FrameworkElement tb, UIElement root)
    {
        DependencyObject? cur = VisualTreeHelper.GetParent(tb);
        while (cur is not null && !ReferenceEquals(cur, root))
        {
            if (cur is ScrollContentPresenter presenter)
            {
                var viewer = FindViewer(presenter);
                if (viewer is null) return BoundsOf(presenter, root, true, true);
                return BoundsOf(presenter, root,
                    viewer.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled,
                    viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled);
            }
            if (cur is ScrollViewer) return (null, null);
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

    /// <summary>
    /// A stable id. The TextBlock's own AutomationId, else its own x:Name. Otherwise the anchor is the nearest ancestor
    /// with an AutomationId (an ancestor's x:Name never counts: template parts share names like ContentPresenter), else
    /// the walk root (<c>root</c>, <c>popup0</c>), followed by the visual child-index path down: <c>ModRow.*&gt;1&gt;0&gt;TextBlock</c>.
    /// </summary>
    private static string IdOf(TextBlock tb, Root root)
    {
        var own = AutomationProperties.GetAutomationId(tb);
        if (!string.IsNullOrEmpty(own)) return Normalize(own);
        if (!string.IsNullOrEmpty(tb.Name)) return tb.Name;

        var path = new List<int>();
        var anchor = root.Anchor;
        DependencyObject cur = tb;
        for (var parent = VisualTreeHelper.GetParent(cur); parent is not null; parent = VisualTreeHelper.GetParent(cur))
        {
            path.Add(IndexOf(parent, cur));
            if (ReferenceEquals(parent, root.Element)) break;
            var aid = AutomationProperties.GetAutomationId(parent);
            if (!string.IsNullOrEmpty(aid)) { anchor = Normalize(aid); break; }
            cur = parent;
        }
        path.Reverse();
        return path.Count == 0
            ? anchor + ">" + nameof(TextBlock)
            : anchor + ">" + string.Join(">", path) + ">" + nameof(TextBlock);
    }

    private static int IndexOf(DependencyObject parent, DependencyObject child)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
            if (ReferenceEquals(VisualTreeHelper.GetChild(parent, i), child)) return i;
        return -1;
    }

    /// <summary>A bound id keeps its prefix: <c>GameRow.windrose</c> becomes <c>GameRow.*</c>. The finding's text names the row.</summary>
    private static string Normalize(string id)
    {
        var dot = id.IndexOf('.');
        return dot < 0 ? id : id[..dot] + ".*";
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

    /// <summary>The family, when a TextBlock holds CJK text in a non-default family that cannot draw it; else null.</summary>
    /// <remarks>On purpose this also flags a family the TextBlock inherits from a parent's FontFamily, not only one set on it.</remarks>
    private static string? FontFinding(TextBlock tb, HashSet<string> defaultFamilies)
    {
        if (!tb.Text.Any(c => c is >= '\u4E00' and <= '\u9FFF')) return null;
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
