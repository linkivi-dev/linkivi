using System.Globalization;
using Linkivi.Google.Contracts;
using Linkivi.Ui;

namespace Linkivi.Playlists;

/// <summary>
/// Reads the window of a Google Sheets content (applications.md, rule 128): the settings and those refused. Field names: Name, Tab, Cells
/// (« all » or « range »), Range, Header, Look, Rows, Seconds, Time, Period, From, To.
/// </summary>
internal static class GoogleSheetsForm
{
    public sealed record Result(GoogleSheetsSettings Settings, IReadOnlyDictionary<string, ContentError> Errors);

    /// <param name="field">The posted value of a field, or null.</param>
    /// <param name="current">The settings saved, whose file stays.</param>
    /// <param name="tabs">The tabs of the file as Google last gave them.</param>
    public static Result Read(Func<string, string?> field, GoogleSheetsSettings current, IReadOnlyList<GoogleTab> tabs)
    {
        var errors = new Dictionary<string, ContentError>();
        var tab = int.TryParse(field("Tab"), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? tabs.FirstOrDefault(t => t.Id == id) : null;
        string? range = null;
        if (field("Cells") == "range")
        {
            range = CellRange.Parse(field("Range"))?.Text;
            if (range is null)
            {
                errors["Range"] = ContentError.RangeInvalid;
                range = field("Range")?.Trim() ?? "";
            }
        }

        if (!int.TryParse(field("Rows"), NumberStyles.None, CultureInfo.InvariantCulture, out var rows) || rows is < GoogleSheetsSettings.MinRows or > GoogleSheetsSettings.MaxRows)
        {
            errors["Rows"] = ContentError.RowsInvalid;
            rows = current.RowsPerPage;
        }

        if (!DurationText.TryParse(field("Seconds"), out var seconds) || seconds is < Applications.MinSeconds or > Applications.MaxSeconds)
        {
            errors["Seconds"] = ContentError.DurationInvalid;
            seconds = current.SecondsPerPage;
        }

        var (from, to) = ContentForm.PeriodOf(field, errors);
        return new Result(current with
        {
            Tab = tab?.Id ?? current.Tab,
            TabName = tab?.Name ?? current.TabName,
            Range = range,
            Name = ContentForm.NameOf(field("Name"), errors),
            Header = On(field("Header")),
            Look = field("Look") is GoogleSheetsSettings.Light or GoogleSheetsSettings.Color or GoogleSheetsSettings.Sheet ? field("Look")! : GoogleSheetsSettings.Dark,
            RowsPerPage = rows,
            SecondsPerPage = seconds,
            ShowTime = On(field("Time")),
            From = from,
            To = to,
        }, errors);
    }

    private static bool On(string? value) => value is "on" or "true";
}
