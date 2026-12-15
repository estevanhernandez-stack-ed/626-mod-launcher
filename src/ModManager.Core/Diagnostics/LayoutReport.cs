using System.Text.Json;

namespace ModManager.Core.Diagnostics;

/// <summary>Layout finding kinds. Tokens compared by value, never shown.</summary>
public static class LayoutKinds
{
    public const string Trimmed = "trimmed"; // not-prose: layout report token
    public const string Cut = "cut"; // not-prose: layout report token
    public const string Overflow = "overflow"; // not-prose: layout report token
    public const string Outside = "outside"; // not-prose: layout report token
    public const string Font = "font"; // not-prose: layout report token
}

public sealed record LayoutFinding(string Kind, string Id, string Type, string Text, double Needed, double Actual);

public sealed record LayoutReport(string Culture, string Surface, string Size, IReadOnlyList<LayoutFinding> Findings)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Reads a report. A missing or torn file is null.</summary>
    public static LayoutReport? Load(string file)
    {
        try
        {
            var r = JsonSerializer.Deserialize<LayoutReport>(File.ReadAllText(file), JsonOpts);
            // System.Text.Json does not enforce non-nullable members: a missing key reads as torn.
            return r is { Culture: not null, Surface: not null, Size: not null, Findings: not null } ? r : null;
        }
        catch (JsonException) { return null; }
        catch (IOException) { return null; }
    }

    public void Save(string file) => AtomicJson.WriteJsonAtomic(file, this);
}
