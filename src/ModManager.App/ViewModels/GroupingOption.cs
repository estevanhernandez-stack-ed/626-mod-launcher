using ModManager.Core;

namespace ModManager.App.ViewModels;

/// <summary>One entry of the grouping picker: the id the list sections by, and its label in the current language.</summary>
public sealed record GroupingOption(ModGrouping Id, string Label)
{
    public override string ToString() => Label;
}
