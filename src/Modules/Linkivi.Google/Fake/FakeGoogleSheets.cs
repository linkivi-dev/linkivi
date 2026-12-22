using System.Collections.Concurrent;
using Linkivi.Google.Contracts;
using SkiaSharp;

namespace Linkivi.Google;

/// <summary>
/// The spreadsheets of the fake Google Drive, those of the maquette (applications-google.html) with neutral names. The tests change a cell or
/// delete a tab.
/// </summary>
internal sealed class FakeGoogleSheets
{
    private const string Green = "#D9EAD3";

    private static readonly FakeSheet[] Sheets =
    [
        new("fake-rooms", "Planning des salles",
        [
            new(0, "Aujourd’hui",
            [
                ["Heure", "Salle", "Réunion", "Organisateur", "État"],
                ["08:30", "Alpha", "Point d’équipe", "Claire Martin", "En cours"],
                ["09:30", "Beta", "Entretien", "Marc Dubois", "Confirmé"],
                ["10:00", "Alpha", "Point général", "Inès Roux", "Confirmé"],
                ["11:15", "Gamma", "Visite du Siège", "Accueil", "Déplacé"],
                ["13:30", "Beta", "Formation accueil", "Marc Dubois", "Confirmé"],
                ["15:00", "Alpha", "Comité", "Claire Martin", "Confirmé"],
                ["16:30", "Gamma", "Point fournisseur", "Inès Roux", "Annulé"],
            ]),
            new(11, "Demain",
            [
                ["Heure", "Salle", "Réunion", "Organisateur", "État"],
                ["09:00", "Alpha", "Revue du trimestre", "Claire Martin", "Confirmé"],
                ["14:00", "Beta", "Atelier", "Inès Roux", "Confirmé"],
            ]),
            new(12, "Semaine", [["Jour", "Heure", "Réunion"], .. Enumerable.Range(1, 23).Select(n => new[] { $"Jour {((n - 1) / 5) + 1}", $"{8 + (n % 9):00}:00", $"Réunion {n}" })]),
        ]),
        new("fake-figures", "Chiffres du mois", [new(0, "Décembre", [["Site", "Visiteurs"], ["Siège", "1240"], ["Atelier", "860"]]), new(5, "Janvier", [])]),
    ];

    private readonly ConcurrentDictionary<(string File, int Tab, int Row, int Column), string> changed = new();
    private readonly ConcurrentDictionary<(string File, int Tab), bool> deleted = new();
    private readonly ConcurrentDictionary<(string File, int Tab), string> renamed = new();

    /// <summary>The times the cells were read, for the tests.</summary>
    public int Reads { get; private set; }

    public static IEnumerable<(string Id, string Name)> All => Sheets.Select(s => (s.Id, s.Name));

    public static string? NameOf(string fileId) => Array.Find(Sheets, s => s.Id == fileId)?.Name;

    /// <summary>Another text in a cell, counted from 0.</summary>
    public void Write(string fileId, int tab, int row, int column, string text) => changed[(fileId, tab, row, column)] = text;

    public void DeleteTab(string fileId, int tab) => deleted[(fileId, tab)] = true;

    public void RenameTab(string fileId, int tab, string name) => renamed[(fileId, tab)] = name;

    public IReadOnlyList<GoogleTab> Tabs(string fileId) =>
        Array.Find(Sheets, s => s.Id == fileId)!.Tabs.Where(t => !deleted.ContainsKey((fileId, t.Id))).Select(t => new GoogleTab(t.Id, renamed.GetValueOrDefault((fileId, t.Id), t.Name))).ToList();

    public GoogleCells Cells(string fileId, int tab, CellRange? range, CellLimit limit)
    {
        Reads++;
        if (Tabs(fileId).All(t => t.Id != tab))
        {
            return new GoogleCells([], NameOf(fileId)!, Tabs(fileId), GoneTab: true);
        }

        var rows = Array.Find(Array.Find(Sheets, s => s.Id == fileId)!.Tabs, t => t.Id == tab)!.Rows;
        var (top, left) = (range?.FirstRow ?? 0, range?.FirstColumn ?? 0);
        var height = Math.Min(limit.Rows, range is null || range.LastRow == CellRange.Open ? limit.Rows : range.LastRow - top + 1);
        var width = Math.Min(limit.Columns, range is null ? limit.Columns : range.LastColumn - left + 1);
        return new GoogleCells(rows.Select((cells, row) => (cells, row)).Skip(top).Take(height)
            .Select(r => (IReadOnlyList<GoogleCell>)r.cells.Select((text, column) => Cell(changed.GetValueOrDefault((fileId, tab, r.row, column), text), r.row))
                .Skip(left).Take(width).ToList()).ToList(), NameOf(fileId)!, Tabs(fileId));
    }

    public static byte[] Thumbnail(string name)
    {
        using var bitmap = new SKBitmap(384, 216);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var line = new SKPaint { Color = SKColor.Parse("#D0D0D0") };
            using var head = new SKPaint { Color = SKColor.Parse("#188038") };
            using var ink = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            using var font = new SKFont(SKTypeface.Default, 18);
            canvas.DrawRect(0, 40, 384, 22, head);
            canvas.DrawText(name, 12, 27, SKTextAlign.Left, font, ink);
            for (var row = 1; row < 8; row++)
            {
                canvas.DrawRect(0, 40 + (row * 22), 384, 1, line);
            }

            for (var column = 1; column < 5; column++)
            {
                canvas.DrawRect(column * 77, 40, 1, 176, line);
            }
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>The titles white on green, one row out of two pale green, the states in their colour, the figures on the right.</summary>
    private static GoogleCell Cell(string text, int row) => row == 0
        ? new GoogleCell(text, "#188038", "#FFFFFF", Bold: true)
        : new GoogleCell(
            text,
            text switch { "En cours" => "#F2A81D", "Confirmé" => "#CDE9D8", "Déplacé" => "#FBE3B4", "Annulé" => "#F6C9C5", _ => row % 2 == 0 ? Green : "#FFFFFF" },
            text == "Annulé" ? "#B3261E" : "#000000",
            Align: text.Length > 0 && text.All(char.IsAsciiDigit) ? "right" : null);

    private sealed record FakeSheet(string Id, string Name, FakeTab[] Tabs);

    private sealed record FakeTab(int Id, string Name, string[][] Rows);
}
