using System.Text.Json.Serialization;
using Linkivi.Google.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Google Sheets content, kept as JSON in the content (applications.md, rule 128): which cells of which file and how they are
/// drawn. The values are not here: the screens read them again without « Publier » (ADR 0044).
/// </summary>
public sealed record GoogleSheetsSettings
{
    public const string Dark = RssSettings.Dark;
    public const string Light = RssSettings.Light;
    public const string Color = RssSettings.Color;

    /// <summary>« Comme la feuille »: the colours of the cells in Google Sheets.</summary>
    public const string Sheet = "sheet";

    public const int MinRows = 3;
    public const int MaxRows = 20;

    public string FileId { get; init; } = "";

    /// <summary>The name of the file in Google when it was chosen: the name in the list when none is given.</summary>
    public string Title { get; init; } = "";

    /// <summary>Google's stable id of the tab, and its name when it was chosen.</summary>
    public int Tab { get; init; }

    public string TabName { get; init; } = "";

    /// <summary>« A1:E20 »; null for the whole table.</summary>
    public string? Range { get; init; }

    /// <summary>The name in the list, also the title on the screen.</summary>
    public string? Name { get; init; }

    /// <summary>« La première ligne donne les titres », repeated on every page.</summary>
    public bool Header { get; init; } = true;

    public string Look { get; init; } = Dark;

    /// <summary>« Lignes par écran », without the titles.</summary>
    public int RowsPerPage { get; init; } = 10;

    public int SecondsPerPage { get; init; } = 15;

    public bool ShowTime { get; init; } = true;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The rows filled in, titles included, when the content was saved: the length told in the list. The screens count them again.</summary>
    public int Filled { get; init; }

    [JsonIgnore]
    public int Pages => PagesOf(Filled, Header, RowsPerPage);

    [JsonIgnore]
    public int TotalSeconds => Math.Max(1, Pages) * SecondsPerPage;

    [JsonIgnore]
    public string NameShown => Name ?? Title;

    [JsonIgnore]
    public string Key => IGoogleSheets.KeyOf(FileId, Tab, Range);

    /// <summary>How many screens <paramref name="filled"/> rows make; none without a row under the titles.</summary>
    public static int PagesOf(int filled, bool header, int rowsPerPage)
    {
        var rows = Math.Max(0, filled - (header ? 1 : 0));
        return (rows + rowsPerPage - 1) / rowsPerPage;
    }
}
