using System.Text.Json;
using ModManager.Core;
using ModManager.Core.RestorePoints;
using ModManager.Core.Text;

namespace ModManager.Tests.Text;

public class StoredTextTests
{
    private static readonly JsonSerializerOptions Opts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact]
    public void A_text_with_no_key_shows_the_stored_English_and_classifies_by_it()
    {
        // "text": {} from a hand-edited file or a future reshaped record deserializes with no key.
        var t = JsonSerializer.Deserialize<StoredText>("{}", Opts)!;
        Assert.Equal("stored", t.ShowOr("stored"));
        var note = new InPlaceNote("x.pak", RestorePointEngine.BasePakRowNote, t);
        Assert.Equal(InPlaceKinds.KindOf(new InPlaceNote("x.pak", RestorePointEngine.BasePakRowNote)), InPlaceKinds.KindOf(note));
    }


    [Fact]
    public void A_plain_key_composes_English_and_shows_it()
    {
        var t = StoredText.Of("CoreText_ProbeFormat", "Alpha", "3");
        Assert.Equal("Probe with Alpha and 3.", t.English());
        Assert.Equal("Probe with Alpha and 3.", t.ShowOr("stored"));
    }

    [Theory]
    [InlineData(1, "1 probe")]
    [InlineData(2, "2 probes")]
    [InlineData(3, "3 probes")]
    public void A_plural_family_picks_its_form(long n, string expected)
    {
        var t = StoredText.PluralOf("CoreText_ProbeCount", n);
        Assert.Equal(expected, t.English());
        Assert.Equal(expected, t.ShowOr("stored"));
    }

    [Fact]
    public void An_unknown_key_shows_the_stored_English()
    {
        Assert.Equal("stored", StoredText.Of("No_Such_Key_Anywhere").ShowOr("stored"));
        Assert.Equal("stored", StoredText.PluralOf("No_Such_Key_Anywhere", 2).ShowOr("stored"));
    }

    [Fact]
    public void Holes_outnumbering_the_arguments_show_the_stored_English()
        => Assert.Equal("stored", StoredText.Of("CoreText_ProbeFormat", "Alpha").ShowOr("stored"));

    [Fact]
    public void Under_PseudoTable_it_shows_wrapped_and_English_stays_plain()
    {
        using var table = CoreText.UseTable(new PseudoTable());
        using var _ = new UiCultureScope("de-DE");
        var t = StoredText.Of("CoreText_ProbeFormat", "Alpha", "3");
        Assert.Equal("[Probe with Alpha and 3.]", t.ShowOr("stored"));
        Assert.Equal("Probe with Alpha and 3.", t.English());
        var p = StoredText.PluralOf("CoreText_ProbeCount", 2);
        Assert.Equal("[2 probes]", p.ShowOr("stored"));
        Assert.Equal("2 probes", p.English());
    }

    [Fact]
    public void Has_and_PluralInvariant_read_the_English_table()
    {
        Assert.True(CoreText.Has("CoreText_Probe"));
        Assert.False(CoreText.Has("No_Such_Key_Anywhere"));
        Assert.Equal("1 probe", CoreText.PluralInvariant("CoreText_ProbeCount", 1));
    }

    [Fact]
    public void StoredText_round_trips_as_camelCase()
    {
        var json = JsonSerializer.Serialize(StoredText.PluralOf("CoreText_ProbeCount", 2, "a"), Opts);
        Assert.Contains("\"key\"", json);
        Assert.Contains("\"args\":[\"a\"]", json);
        Assert.Contains("\"count\":2", json);
        Assert.DoesNotContain("\"Key\"", json);
        var back = JsonSerializer.Deserialize<StoredText>(json, Opts)!;
        Assert.Equal("CoreText_ProbeCount", back.Key);
        Assert.Equal(new[] { "a" }, back.Args);
        Assert.Equal(2, back.Count);
    }

    [Fact]
    public void InPlaceNote_text_round_trips_as_camelCase_and_is_omitted_when_null()
    {
        var with = new InPlaceNote("p", "r", StoredText.Of("CoreText_Probe"));
        var json = JsonSerializer.Serialize(with, Opts);
        Assert.Contains("\"text\":{\"key\":\"CoreText_Probe\"", json);
        Assert.Equal("CoreText_Probe", JsonSerializer.Deserialize<InPlaceNote>(json, Opts)!.Text!.Key);

        var without = JsonSerializer.Serialize(new InPlaceNote("p", "r"), Opts);
        Assert.DoesNotContain("text", without);
        Assert.Null(JsonSerializer.Deserialize<InPlaceNote>("{\"path\":\"p\",\"reason\":\"r\"}", Opts)!.Text);
    }

    [Fact]
    public void ClearSkip_text_round_trips_as_camelCase_and_is_omitted_when_null()
    {
        var json = JsonSerializer.Serialize(new ClearSkip("n", "r", StoredText.PluralOf("CoreText_ProbeCount", 3)), Opts);
        Assert.Contains("\"text\":{\"key\":\"CoreText_ProbeCount\"", json);
        Assert.Contains("\"count\":3", json);
        Assert.Equal(3, JsonSerializer.Deserialize<ClearSkip>(json, Opts)!.Text!.Count);

        Assert.DoesNotContain("text", JsonSerializer.Serialize(new ClearSkip("n", "r"), Opts));
        Assert.Null(JsonSerializer.Deserialize<ClearSkip>("{\"name\":\"n\",\"reason\":\"r\"}", Opts)!.Text);
    }

    [Fact]
    public void RestorePointErrorText_round_trips_as_camelCase_and_is_omitted_when_null()
    {
        var rec = new PatchDayRecord { BuildId = "1", RestorePointError = "e", RestorePointErrorText = StoredText.Of("CoreText_Probe") };
        var json = JsonSerializer.Serialize(rec, Opts);
        Assert.Contains("\"restorePointErrorText\":{\"key\":\"CoreText_Probe\"", json);
        Assert.Equal("CoreText_Probe", JsonSerializer.Deserialize<PatchDayRecord>(json, Opts)!.RestorePointErrorText!.Key);

        Assert.DoesNotContain("restorePointErrorText", JsonSerializer.Serialize(new PatchDayRecord { BuildId = "1" }, Opts));
        Assert.Null(JsonSerializer.Deserialize<PatchDayRecord>("{\"buildId\":\"1\"}", Opts)!.RestorePointErrorText);
    }

    [Fact]
    public void A_text_without_arguments_or_a_count_writes_neither()
    {
        var json = JsonSerializer.Serialize(StoredText.Of("CoreText_Probe"), Opts);
        Assert.Equal("{\"key\":\"CoreText_Probe\"}", json);
        Assert.DoesNotContain("args", json);
        Assert.DoesNotContain("count", json);
    }

    private sealed class OtherOnlyTable : ITextTable
    {
        public bool HasCulture(System.Globalization.CultureInfo culture) => false;
        public string? Get(string key, System.Globalization.CultureInfo culture) => key == "Fam_other" ? "{0} things" : null;
    }

    [Fact]
    public void A_plural_family_missing_its_one_form_shows_the_stored_English_and_never_throws()
    {
        using var table = CoreText.UseTable(new OtherOnlyTable());
        Assert.Equal("stored", StoredText.PluralOf("Fam", 1).ShowOr("stored"));
        Assert.Equal("2 things", StoredText.PluralOf("Fam", 2).ShowOr("stored"));
    }
}
