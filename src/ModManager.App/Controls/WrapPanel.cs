using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ModManager.Core.Layout;
using Windows.Foundation;

namespace ModManager.App.Controls;

/// <summary>
/// A horizontal row that wraps. On one line it lays out like a horizontal StackPanel with the same Spacing; when a
/// longer translation no longer fits, the next item starts a new line instead of running out of the parent. The
/// arithmetic is Core's <see cref="WrapLayout"/>, tested there. A layout panel, so it never reaches the UIA tree.
/// </summary>
public sealed partial class WrapPanel : Panel
{
    public static readonly DependencyProperty HorizontalSpacingProperty = DependencyProperty.Register(
        nameof(HorizontalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(0d, OnSpacingChanged));

    public static readonly DependencyProperty VerticalSpacingProperty = DependencyProperty.Register(
        nameof(VerticalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(0d, OnSpacingChanged));

    public double HorizontalSpacing
    {
        get => (double)GetValue(HorizontalSpacingProperty);
        set => SetValue(HorizontalSpacingProperty, value);
    }

    public double VerticalSpacing
    {
        get => (double)GetValue(VerticalSpacingProperty);
        set => SetValue(VerticalSpacingProperty, value);
    }

    private double _measuredWidth;

    private static void OnSpacingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((WrapPanel)d).InvalidateMeasure();

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var r = Layout(availableSize.Width);
        _measuredWidth = r.Width;
        return new Size(r.Width, r.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Never narrower than Measure's own width: a right-aligned panel gets its rounded DesiredSize back, and a
        // narrower pass could wrap an item onto a line Measure gave no height.
        var r = Layout(Math.Max(finalSize.Width, _measuredWidth));
        for (var i = 0; i < Children.Count; i++)
        {
            var p = r.Places[i];
            Children[i].Arrange(new Rect(p.X, p.Y, p.Width, p.Height));
        }
        return finalSize;
    }

    private WrapResult Layout(double width)
    {
        var sizes = new (double, double)[Children.Count];
        for (var i = 0; i < Children.Count; i++)
        {
            var d = Children[i].DesiredSize;
            sizes[i] = (d.Width, d.Height);
        }
        // A right-aligned panel ends every line at its right edge, so a wrapped row lines up like a one-line row.
        var align = HorizontalAlignment == HorizontalAlignment.Right ? WrapAlign.Right : WrapAlign.Left;
        return WrapLayout.Arrange(sizes, width, HorizontalSpacing, VerticalSpacing, align);
    }
}
