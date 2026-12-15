using ModManager.Core.Text;

namespace ModManager.Core.Discovery;

/// <summary>
/// What a review row says about one adoption proposal. ONE spelling, read by both review surfaces
/// (<c>DiscoveryReviewDialog</c> and <c>IdentifyReviewDialog</c>), so the same finding cannot be
/// described two ways. Their comments used to claim the wording "can't drift" while it already had:
/// one said "Exact match by file hash.", the other "Matched exactly by file hash." (C4).
/// </summary>
public static class AdoptionReviewText
{
    public static string Headline(AdoptionProposal p)
    {
        var name = p.Candidate.FileName;
        return (IsLoader(p), IsInert(p), IsIdentified(p)) switch
        {
            (true, _, _) => CoreText.Format("Adoption_Headline_Loader", name),
            (_, true, true) => CoreText.Format("Adoption_Headline_InertTitled", name, p.Title),
            (_, true, false) => CoreText.Format("Adoption_Headline_Inert", name),
            (_, _, true) => CoreText.Format("Adoption_Headline_Titled", name, p.Title),
            _ => CoreText.Format("Adoption_Headline_Unidentified", name),
        };
    }

    public static string Detail(AdoptionProposal p)
    {
        var at = p.Candidate.RelativePath;
        return (IsLoader(p), IsInert(p), p.Reach == AdoptionReach.AlreadyNamed, p.Evidence) switch
        {
            // A loader is described as what it is rather than as an unidentified mod. Saying "not
            // identified" about a version.dll implies we failed to name something nameable; we didn't.
            (true, _, _, _) => CoreText.Format("Adoption_Detail_Loader", at),
            // Adoption attaches metadata to mods that ARE installed; a download never deployed has
            // nothing to attach to (A14).
            (_, true, _, _) => CoreText.Format("Adoption_Detail_Inert", at),
            (_, _, true, _) => CoreText.Format("Adoption_Detail_AlreadyNamed", at),
            (_, _, _, AdoptionEvidence.Md5) => CoreText.Format("Adoption_Detail_Md5", at),
            // A live search is a name match too. It used to fall through to the unidentified line
            // ("Adopt it to manage it anyway") on a row that was pre-checked as identified.
            (_, _, _, AdoptionEvidence.NameIndex or AdoptionEvidence.NameSearch) => p.Author is null
                ? CoreText.Format("Adoption_Detail_Name", at)
                : CoreText.Format("Adoption_Detail_NameByAuthor", p.Author, at),
            _ => CoreText.Format("Adoption_Detail_Default", at),
        };
    }

    /// <summary>Whether a row starts ticked: an identification adoption can write for. One rule for
    /// both review dialogs, like the wording.</summary>
    public static bool PreChecked(AdoptionProposal p)
        => IsIdentified(p) && !IsInert(p) && p.Reach != AdoptionReach.AlreadyNamed;

    /// <summary>Whether approving the row writes anything, so "Apply N" counts changes, not ticks
    /// (A14). An unresolved reach keeps the optimistic answer rather than hiding a row.</summary>
    public static bool WillWrite(AdoptionProposal p) => p.Reach is null or AdoptionReach.NamesAMod;

    /// <summary>What an adoption row adds when the name search found the same mod (C5): whether it
    /// agrees. A different name is a disagreement and is said as one, never as corroboration.</summary>
    public static string NameSearchAlso(AdoptionProposal p, IEnumerable<string> names)
    {
        var distinct = names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinct.Count == 0) return "";
        var disagreeing = distinct.Where(n => !string.Equals(n, p.Title, StringComparison.OrdinalIgnoreCase)).ToList();
        return disagreeing.Count == 0
            ? CoreText.Get("Adoption_NameSearchAgrees")
            : CoreText.Format("Adoption_NameSearchDisagrees", CoreText.List(disagreeing, ListKind.Plain));
    }

    /// <summary>A row's detail, with the name-search sentence after it when the name search found the same mod.</summary>
    public static string DetailWithNameSearch(AdoptionProposal p, IEnumerable<string> names)
        => CoreText.Sentences(Detail(p), NameSearchAlso(p, names));

    /// <summary>The detail for a name match whose mod an adoption above already names (C5).</summary>
    public static string CoveredNameMatch(AdoptionProposal coverer)
        => coverer.Evidence == AdoptionEvidence.Md5
            ? CoreText.Format("Adoption_Covered_Md5", coverer.Candidate.FileName)
            : CoreText.Format("Adoption_Covered_Match", coverer.Candidate.FileName);

    private static bool IsIdentified(AdoptionProposal p) => p.Evidence != AdoptionEvidence.None;
    private static bool IsLoader(AdoptionProposal p) => p.Candidate.Kind == DiscoveryKind.ProxyLoader;
    private static bool IsInert(AdoptionProposal p) => p.Reach == AdoptionReach.NothingToNameYet;
}
