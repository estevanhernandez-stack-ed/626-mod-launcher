using System.Xml.Linq;

namespace ModManager.Tests.Text;

/// <summary>
/// Finds English sentences written as literals in XAML, by the same SHAPE Core's scanner uses
/// (CoreProseScanner.LooksLikeProse). It counts the display attributes a person reads or a screen reader announces, and
/// the element text of TextBlock, Run and Hyperlink. A value that starts with { is a binding or markup extension.
/// </summary>
internal static class XamlProseScanner
{
    private static readonly HashSet<string> DisplayAttributes = new(StringComparer.Ordinal)
    {
        "Text", "Content", "Header", "Title", "PlaceholderText", "Description",
        "ToolTipService.ToolTip", "AutomationProperties.Name", "AutomationProperties.HelpText",
        "PrimaryButtonText", "SecondaryButtonText", "CloseButtonText",
    };

    private static readonly HashSet<string> TextElements = new(StringComparer.Ordinal) { "TextBlock", "Run", "Hyperlink" };

    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static bool IsProse(string value)
    {
        var v = value.Trim();
        return v.Length > 0 && !v.StartsWith('{') && CoreProseScanner.LooksLikeProse(v);
    }

    /// <summary>Prose-shaped display literals. This is what fence 1 holds at the baseline; it cannot see one-word labels.</summary>
    public static int Count(string xaml) => Scan(xaml, IsProse);

    /// <summary>
    /// Every display literal the scanner reads that is not a binding and holds at least one letter, with no shape filter.
    /// A surface is done when this reaches its kept literals.
    /// </summary>
    public static int CountAll(string xaml) => Scan(xaml, IsLiteral);

    private static bool IsLiteral(string value)
    {
        var v = value.Trim();
        return v.Length > 0 && !v.StartsWith('{') && v.Any(char.IsLetter);
    }

    private static int Scan(string xaml, Func<string, bool> counts)
    {
        var count = 0;
        foreach (var e in XDocument.Parse(xaml).Descendants())
        {
            // An attached property has no XML namespace, so its local name is the whole dotted string.
            foreach (var a in e.Attributes())
                if (DisplayAttributes.Contains(a.Name.LocalName) && counts(a.Value)) count++;

            if (TextElements.Contains(e.Name.LocalName))
            {
                var text = string.Concat(e.Nodes().OfType<XText>().Select(t => t.Value));
                if (counts(text)) count++;
            }
        }
        return count;
    }

    /// <summary>Every x:Uid value in the document, in order.</summary>
    public static IReadOnlyList<string> Uids(string xaml)
        => XDocument.Parse(xaml).Descendants()
            .Select(e => e.Attribute(X + "Uid")?.Value)
            .Where(v => !string.IsNullOrEmpty(v))
            .Select(v => v!)
            .ToList();
}
