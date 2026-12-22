using System.Globalization;
using System.Text.Json;
using Linkivi.Google.Contracts;

namespace Linkivi.Google;

/// <summary>A tab and the size of its grid: Google refuses a range outside it.</summary>
internal sealed record SheetTab(GoogleTab Tab, int Rows, int Columns);

/// <summary>What Linkivi asks to the Sheets API (v4) and how it reads the answer (ADR 0044).</summary>
internal static class GoogleSheetFormat
{
    public const string TabFields = "sheets.properties(sheetId,title,hidden,sheetType,gridProperties(rowCount,columnCount))";

    private const string Lines = "rowMetadata(hiddenByUser,hiddenByFilter),columnMetadata(hiddenByUser,hiddenByFilter)";

    public const string HiddenFields = "sheets.data(" + Lines + ")";

    /// <summary>How far the rows and the columns to show are looked for in a tab that hides some.</summary>
    public static readonly CellLimit Searched = new(2000, 100);

    public const string CellFields = "sheets.data(" + Lines + ","
        + "rowData.values(formattedValue,effectiveValue(numberValue),effectiveFormat(backgroundColor,backgroundColorStyle,horizontalAlignment,"
        + "textFormat(bold,foregroundColor,foregroundColorStyle))))";

    /// <summary>The tabs that hold cells: a chart on its own tab and a hidden tab are left out.</summary>
    public static IReadOnlyList<SheetTab> ReadTabs(JsonElement sheet)
    {
        var tabs = new List<SheetTab>();
        foreach (var properties in List(sheet, "sheets").Select(s => Child(s, "properties")).OfType<JsonElement>())
        {
            if (Text(properties, "sheetType") is null or "GRID" && !True(properties, "hidden"))
            {
                var grid = Child(properties, "gridProperties");
                tabs.Add(new SheetTab(new GoogleTab(Number(properties, "sheetId"), Text(properties, "title") ?? ""), Number(grid, "rowCount"), Number(grid, "columnCount")));
            }
        }

        return tabs;
    }

    /// <summary>« 'Aujourd''hui'!A1:E20 », inside the grid and under the limit; null when the range is wholly outside the grid.</summary>
    public static string? Asked(SheetTab tab, CellRange? range, CellLimit limit)
    {
        var wanted = range ?? new CellRange(0, 0, CellRange.Open, int.MaxValue - 1);
        if (wanted.FirstRow >= tab.Rows || wanted.FirstColumn >= tab.Columns)
        {
            return null;
        }

        var inside = wanted with
        {
            LastRow = Math.Min(Math.Min(wanted.LastRow, tab.Rows - 1), wanted.FirstRow + limit.Rows - 1),
            LastColumn = Math.Min(Math.Min(wanted.LastColumn, tab.Columns - 1), wanted.FirstColumn + limit.Columns - 1),
        };
        return $"'{tab.Tab.Name.Replace("'", "''", StringComparison.Ordinal)}'!{inside.Text}";
    }

    /// <summary>Some rows or columns read are hidden or filtered out.</summary>
    public static bool Hides(JsonElement sheet) => Data(sheet) is { } data && (Hidden(data, "rowMetadata").Count > 0 || Hidden(data, "columnMetadata").Count > 0);

    /// <summary>How many rows and columns to ask for so that <paramref name="limit"/> of them show, from what <see cref="HiddenFields"/> gave.</summary>
    public static CellLimit? Reach(JsonElement sheet, CellLimit limit)
    {
        if (Data(sheet) is not { } data)
        {
            return null;
        }

        int Of(string name, int wanted)
        {
            var hidden = Hidden(data, name);
            return Enumerable.Range(0, List(data, name).Count).Where(i => !hidden.Contains(i)).Take(wanted).LastOrDefault() + 1;
        }

        return new CellLimit(Math.Max(limit.Rows, Of("rowMetadata", limit.Rows)), Math.Max(limit.Columns, Of("columnMetadata", limit.Columns)));
    }

    /// <summary>The cells as Google shows them, without the rows and the columns hidden or filtered out, never over <paramref name="limit"/>.</summary>
    public static IReadOnlyList<IReadOnlyList<GoogleCell>> ReadCells(JsonElement sheet, CellLimit limit)
    {
        if (Data(sheet) is not { } data)
        {
            return [];
        }

        var hiddenRows = Hidden(data, "rowMetadata");
        var hiddenColumns = Hidden(data, "columnMetadata");
        return List(data, "rowData").Select((row, index) => (row, index)).Where(r => !hiddenRows.Contains(r.index)).Take(limit.Rows)
            .Select(r => (IReadOnlyList<GoogleCell>)List(r.row, "values").Select((cell, column) => (cell, column)).Where(c => !hiddenColumns.Contains(c.column)).Take(limit.Columns)
                .Select(c => Cell(c.cell)).ToList())
            .ToList();
    }

    private static GoogleCell Cell(JsonElement cell)
    {
        var format = Child(cell, "effectiveFormat");
        var text = Child(format, "textFormat");
        var number = Child(Child(cell, "effectiveValue"), "numberValue") is not null;
        return new GoogleCell(
            Text(cell, "formattedValue") ?? "", Color(format, "backgroundColor"), Color(text, "foregroundColor"), True(text, "bold"),
            Text(format, "horizontalAlignment") switch { "CENTER" => "center", "RIGHT" => "right", "LEFT" => null, _ => number ? "right" : null });
    }

    /// <summary>
    /// « #RRGGBB »; a part Google leaves out is 0, a colour it leaves out is none. A colour of the theme of the file comes resolved beside its
    /// style, in the older field.
    /// </summary>
    private static string? Color(JsonElement? format, string name)
    {
        if ((Child(Child(format, name + "Style"), "rgbColor") ?? Child(format, name)) is not { } color)
        {
            return null;
        }

        int Part(string part) => Child(color, part) is { } value && value.TryGetDouble(out var share) ? (int)Math.Round(Math.Clamp(share, 0, 1) * 255) : 0;
        return string.Create(CultureInfo.InvariantCulture, $"#{Part("red"):X2}{Part("green"):X2}{Part("blue"):X2}");
    }

    private static JsonElement? Data(JsonElement sheet) => List(sheet, "sheets").SelectMany(s => List(s, "data")).Cast<JsonElement?>().FirstOrDefault();

    private static HashSet<int> Hidden(JsonElement data, string name) =>
        List(data, name).Select((line, index) => (line, index)).Where(l => True(l.line, "hiddenByUser") || True(l.line, "hiddenByFilter")).Select(l => l.index).ToHashSet();

    private static JsonElement? Child(JsonElement? parent, string name) =>
        parent is { ValueKind: JsonValueKind.Object } found && found.TryGetProperty(name, out var child) ? child : null;

    private static List<JsonElement> List(JsonElement parent, string name) =>
        Child(parent, name) is { ValueKind: JsonValueKind.Array } list ? [.. list.EnumerateArray()] : [];

    private static string? Text(JsonElement? parent, string name) => Child(parent, name) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static int Number(JsonElement? parent, string name) => Child(parent, name) is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out var value) ? value : 0;

    private static bool True(JsonElement? parent, string name) => Child(parent, name) is { ValueKind: JsonValueKind.True };
}
