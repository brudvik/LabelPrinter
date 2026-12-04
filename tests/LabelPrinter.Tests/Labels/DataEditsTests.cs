using System.Text.Json;

namespace LabelPrinter.Tests;

/// <summary>
/// Changes made to a list's cells in the app: laid over the file's values, saved with the label, equal when
/// they hold the same changes; and the ticked rows written back as the rows text the list card reads.
/// </summary>
public class DataEditsTests
{
    private static LabelData Jam() => LabelData.Parse("Produkt;Pris\nBlåbær;49,90\nJordbær;45,00\nMulte;89,00");

    [Fact]
    public void Edits_replace_the_files_values_and_leave_the_rest()
    {
        var edited = Jam().WithEdits(new DataEdits([new(0, "pris", "59,90"), new(7, "Pris", "1"), new(1, "Farge", "rød")]));
        Assert.Equal("59,90", edited.Rows[0]["Pris"]);
        Assert.Equal("45,00", edited.Rows[1]["Pris"]);
        Assert.Equal(3, edited.Rows.Count); // a change to a row or column the list does not have is left out
    }

    [Fact]
    public void Two_sets_with_the_same_changes_are_equal_and_a_later_change_to_a_cell_wins()
    {
        var a = new DataEdits([new(1, "Pris", "40"), new(0, "Pris", "50"), new(1, "Pris", "41")]);
        var b = new DataEdits([new(0, "Pris", "50"), new(1, "Pris", "41")]);
        Assert.Equal(a, b);
        Assert.Equal("41", a.ValueOf(1, "pris"));
        Assert.Equal(new LabelDocument { DataEdits = a }, new LabelDocument { DataEdits = b });
    }

    [Fact]
    public void Edits_are_saved_with_the_label_and_read_back()
    {
        var document = new LabelDocument { DataFile = "syltetøy.csv", DataEdits = new DataEdits([new(0, "Pris", "59,90")]) };
        string json = JsonSerializer.Serialize(document);
        Assert.Contains("59,90", json);
        Assert.Equal(document.DataEdits, JsonSerializer.Deserialize<LabelDocument>(json)!.DataEdits);
        Assert.DoesNotContain("DataEdits", JsonSerializer.Serialize(new LabelDocument()));
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2, 3, 4 }, 5, "")]
    [InlineData(new[] { 0, 1, 2, 4 }, 5, "1-3, 5")]
    [InlineData(new[] { 1, 3 }, 5, "2, 4")]
    [InlineData(new[] { 2, 3, 4, 5, 6 }, 7, "3-")]
    [InlineData(new[] { 0, 5, 6 }, 7, "1, 6-7")]
    public void Ticked_rows_become_the_rows_text_and_read_back_the_same(int[] rows, int count, string text)
    {
        Assert.Equal(text, ListPicks.FormatRows(rows, count));
        Assert.Equal(rows, ListPicks.ParseRows(text, count));
    }
}
