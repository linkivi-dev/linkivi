using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Linkivi.Google.Contracts;

/// <summary>
/// The tables of the spreadsheets the current organization chose (applications.md, rule 128; ADR 0044). Nobody needs to be signed in: a screen
/// reads the table it shows.
/// </summary>
public interface IGoogleSheets
{
    /// <summary>The most rows read, the titles included.</summary>
    const int MaxRows = 200;

    const int MaxColumns = 20;

    /// <summary>Where the windows read a table before it is saved (« file », « tab », « range »); members only.</summary>
    const string TablePath = "/google/sheets/table";

    /// <summary>The name of a table in the addresses of the player: it tells nothing of the file.</summary>
    static string KeyOf(string fileId, int tab, string? range) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{fileId}\n{tab}\n{range}"))))[..32];

    /// <summary>
    /// The table, read again from Google when it was read more than 10 minutes ago, or a minute ago with <paramref name="recent"/> (the
    /// windows); the values read before otherwise, with why there are no newer ones. Null for a file the organization did not choose.
    /// </summary>
    Task<SheetTable?> ReadAsync(string fileId, int tab, string? range, bool recent = false, CancellationToken cancellationToken = default);

    /// <summary>Why the values of these tables, by key, are not read any more; the others are missing. Nothing is asked to Google.</summary>
    Task<IReadOnlyDictionary<string, SheetProblem>> ProblemsAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default);

    /// <summary>A spreadsheet the organization chose, gone or not, with its tabs as Google last gave them.</summary>
    Task<GoogleFile?> FindAsync(string fileId, CancellationToken cancellationToken = default);
}

/// <summary>Why a table has no newer values; those read before stay on the screens.</summary>
public enum SheetProblem
{
    None,

    /// <summary>Google does not answer.</summary>
    Down,

    /// <summary>No account connected, or an account to reconnect.</summary>
    Account,

    /// <summary>The file is deleted, or no longer shared with the account.</summary>
    Gone,

    /// <summary>The tab is deleted or hidden.</summary>
    TabGone,
}

/// <summary>The rows of a table without the empty ones around them; no row when nothing is filled in.</summary>
public sealed record SheetTable(IReadOnlyList<IReadOnlyList<GoogleCell>> Rows, DateTimeOffset? ReadAt, SheetProblem Problem);

/// <summary>
/// A cell as Google Sheets shows it: its text, its background and its ink (« #RRGGBB », null for none), bold or not, and
/// <paramref name="Align"/> « center » or « right », null for the left.
/// </summary>
public sealed record GoogleCell(string Text, string? Back = null, string? Ink = null, bool Bold = false, string? Align = null);

/// <summary>
/// A range typed by a person, « A1:E20 », « B2 » or « A:C » (applications.md, rule 128), counted from 0, both ends included; an end of rows
/// left open is <see cref="Open"/>.
/// </summary>
public sealed record CellRange(int FirstRow, int FirstColumn, int LastRow, int LastColumn)
{
    public const int Open = int.MaxValue;

    /// <summary>The range as it is kept, « A1:E20 »; the ends are put in order.</summary>
    public string Text => FirstRow == 0 && LastRow == Open
        ? $"{Letters(FirstColumn)}:{Letters(LastColumn)}"
        : string.Create(CultureInfo.InvariantCulture, $"{Letters(FirstColumn)}{FirstRow + 1}:{Letters(LastColumn)}{LastRow + 1}");

    /// <summary>Null when it is not a range.</summary>
    public static CellRange? Parse(string? text)
    {
        var ends = (text ?? "").Replace("$", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant().Split(':');
        if (ends.Length > 2 || End(ends[0]) is not { } first || End(ends[^1]) is not { } last || (first.Row is null) != (last.Row is null) || (ends.Length == 1 && first.Row is null))
        {
            return null;
        }

        var (left, right) = (Math.Min(first.Column, last.Column), Math.Max(first.Column, last.Column));
        return first.Row is { } a && last.Row is { } b ? new CellRange(Math.Min(a, b), left, Math.Max(a, b), right) : new CellRange(0, left, Open, right);
    }

    /// <summary>« E » for 4, « AA » for 26.</summary>
    public static string Letters(int column) => column < 26 ? ((char)('A' + column)).ToString() : Letters((column / 26) - 1) + (char)('A' + (column % 26));

    /// <summary>« E20 » or « E »: at most three letters and six figures.</summary>
    private static (int? Row, int Column)? End(string text)
    {
        var letters = text.TakeWhile(char.IsAsciiLetterUpper).Count();
        var figures = text[letters..];
        if (letters is 0 or > 3 || figures.Length > 6 || !figures.All(char.IsAsciiDigit) || figures.StartsWith('0'))
        {
            return null;
        }

        var column = text[..letters].Aggregate(0, (total, letter) => (total * 26) + letter - 'A' + 1) - 1;
        return (figures.Length == 0 ? null : int.Parse(figures, CultureInfo.InvariantCulture) - 1, column);
    }
}
