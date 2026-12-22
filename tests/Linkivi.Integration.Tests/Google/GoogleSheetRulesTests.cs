using System.Text.Json;
using Linkivi.Google;
using Linkivi.Google.Contracts;
using Linkivi.Playlists;

namespace Linkivi.Integration.Tests.Google;

/// <summary>What Linkivi asks to Google Sheets and how it reads the answer, without network (ADR 0044), and the rules of the table (applications.md, rule 128).</summary>
public class GoogleSheetRulesTests
{
    private static readonly SheetTab Tab = new(new GoogleTab(3, "Aujourd'hui"), 1000, 26);
    private static readonly CellLimit Limit = new(200, 20);

    [Theory]
    [InlineData("a1:e20", "A1:E20")]
    [InlineData(" $E$20:A1 ", "A1:E20")]
    [InlineData("B2", "B2:B2")]
    [InlineData("C:A", "A:C")]
    [InlineData("AA10:AB11", "AA10:AB11")]
    [InlineData("A1:E", null)]
    [InlineData("A", null)]
    [InlineData("A0", null)]
    [InlineData("1:20", null)]
    [InlineData("Feuille!A1", null)]
    [InlineData("A1:B2:C3", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_range_is_read_as_typed_and_kept_in_order(string? typed, string? kept) =>
        Assert.Equal(kept, CellRange.Parse(typed)?.Text);

    [Theory]
    [InlineData(null, "'Aujourd''hui'!A1:T200")]
    [InlineData("A1:E20", "'Aujourd''hui'!A1:E20")]
    [InlineData("B:C", "'Aujourd''hui'!B1:C200")]
    [InlineData("Y990:AC2000", "'Aujourd''hui'!Y990:Z1000")]
    [InlineData("AB1:AC2", null)]
    public void Google_is_asked_for_cells_inside_the_tab_and_under_the_limit(string? range, string? asked) =>
        Assert.Equal(asked, GoogleSheetFormat.Asked(Tab, CellRange.Parse(range), Limit));

    [Fact]
    public void The_tabs_are_read_without_the_hidden_ones_nor_a_chart_alone()
    {
        using var sheet = JsonDocument.Parse("""
            {"sheets":[{"properties":{"title":"Jour","sheetType":"GRID","gridProperties":{"rowCount":10,"columnCount":5}}},
             {"properties":{"sheetId":7,"title":"Graphique","sheetType":"OBJECT"}},{"properties":{"sheetId":8,"title":"Calculs","sheetType":"GRID","hidden":true}}]}
            """);

        Assert.Equal([new SheetTab(new GoogleTab(0, "Jour"), 10, 5)], GoogleSheetFormat.ReadTabs(sheet.RootElement));
    }

    [Fact]
    public void The_cells_are_read_as_shown_with_their_colours_without_what_is_hidden()
    {
        using var sheet = JsonDocument.Parse("""
            {"sheets":[{"data":[{"rowMetadata":[{},{"hiddenByFilter":true},{}],"columnMetadata":[{},{"hiddenByUser":true},{}],"rowData":[
              {"values":[{"formattedValue":"Site","effectiveFormat":{"backgroundColor":{"green":0.5},"textFormat":{"bold":true,"foregroundColorStyle":{"rgbColor":{"red":1,"green":1,"blue":1}}}}},{"formattedValue":"caché"},{"formattedValue":"Total"}]},
              {"values":[{"formattedValue":"filtré"}]},
              {"values":[{"formattedValue":"Siège"},{},{"formattedValue":"1 240","effectiveValue":{"numberValue":1240}}]}]}]}]}
            """);

        var rows = GoogleSheetFormat.ReadCells(sheet.RootElement, Limit);

        Assert.Equal([new GoogleCell("Site", "#008000", "#FFFFFF", Bold: true), new GoogleCell("Total")], rows[0]);
        Assert.Equal([new GoogleCell("Siège"), new GoogleCell("1 240", Align: "right")], rows[1]);
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Rows_filtered_out_do_not_take_the_place_of_the_rows_to_show()
    {
        using var lines = JsonDocument.Parse("""
            {"sheets":[{"data":[{"rowMetadata":[{},{"hiddenByFilter":true},{"hiddenByFilter":true},{},{},{}],"columnMetadata":[{},{}]}]}]}
            """);
        using var plain = JsonDocument.Parse("""{"sheets":[{"data":[{"rowMetadata":[{},{}],"columnMetadata":[{}]}]}]}""");

        Assert.True(GoogleSheetFormat.Hides(lines.RootElement));
        Assert.False(GoogleSheetFormat.Hides(plain.RootElement));
        Assert.Equal(new CellLimit(5, 2), GoogleSheetFormat.Reach(lines.RootElement, new CellLimit(3, 2)));
        Assert.Equal(new CellLimit(200, 20), GoogleSheetFormat.Reach(plain.RootElement, Limit));
    }

    [Fact]
    public void The_empty_rows_and_columns_around_the_table_are_left_out_not_those_inside()
    {
        static GoogleCell[] Row(params string[] texts) => [.. texts.Select(t => new GoogleCell(t))];

        var trimmed = GoogleSheetReader.Trim([Row(""), Row("", "A", "", "B", ""), Row(), Row("", "", "", "C"), Row("", "")]);

        Assert.Equal(["A||B", "||", "||C"], trimmed.Select(r => string.Join('|', r.Select(c => c.Text))));
        Assert.Empty(GoogleSheetReader.Trim([Row(""), Row()]));
    }

    [Theory]
    [InlineData(8, true, 10, 1)]
    [InlineData(12, true, 10, 2)]
    [InlineData(10, false, 10, 1)]
    [InlineData(1, true, 10, 0)]
    [InlineData(0, true, 10, 0)]
    public void The_rows_make_pages_the_titles_not_counted(int filled, bool header, int rowsPerPage, int pages) =>
        Assert.Equal(pages, GoogleSheetsSettings.PagesOf(filled, header, rowsPerPage));
}
