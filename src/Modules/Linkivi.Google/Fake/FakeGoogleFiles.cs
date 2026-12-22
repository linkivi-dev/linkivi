using System.Collections.Concurrent;
using Linkivi.Google.Contracts;
using SkiaSharp;

namespace Linkivi.Google;

/// <summary>
/// The files of the fake Google Drive, its spreadsheets in <see cref="Sheets"/> its documents in <see cref="Docs"/> and its images, videos and PDFs in <see cref="Drive"/>; its presentations are those of the maquette (applications-google.html), with neutral names: their slides are drawn on
/// demand. The tests change, delete or break them.
/// </summary>
internal sealed class FakeGoogleFiles : IGoogleFileSource
{
    /// <summary>When every file was last changed, until a test changes one.</summary>
    public static readonly DateTimeOffset Changed = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly FakeDeck[] Decks =
    [
        new("fake-home", "Écran d’accueil", "#1F2A44", ["Bienvenue au Siège", "Cette semaine", "Satisfaction des visiteurs", "Nouveaux collègues", "Consignes d’accès", "Merci de votre visite"], Skipped: 5),
        new("fake-quarter", "Résultats du trimestre", "#2E7D5B", [.. Enumerable.Range(1, 12).Select(n => n == 1 ? "Résultats du trimestre" : $"Horizon SA · {n}")]),
        new("fake-people", "Nouveaux collègues", "#7B5CC4", ["Bienvenue à Claire, Marc et Inès", "Claire", "Marc", "Inès"]),
        new("fake-open", "Portes ouvertes 2027", "#C0392B", ["Portes ouvertes 2027", "Le programme"], Portrait: true),
        new("fake-long", "Formation accueil", "#34495E", [.. Enumerable.Range(1, 101).Select(n => $"Formation · {n}")]),
    ];

    private readonly ConcurrentDictionary<string, DateTimeOffset> changed = new();
    private readonly ConcurrentDictionary<string, bool> deleted = new();
    private readonly ConcurrentDictionary<string, bool> shorter = new();

    public FakeGoogleSheets Sheets { get; } = new();

    public FakeGoogleDocs Docs { get; } = new();

    public FakeGoogleDrive Drive { get; } = new();

    /// <summary>Google does not answer.</summary>
    public bool Down { get; set; }

    /// <summary>Google gives no image of the slides.</summary>
    public bool RefusesSlides { get; set; }

    /// <summary>Google stops answering at this slide.</summary>
    public int? DownAtSlide { get; set; }

    /// <summary>Google keeps making this slide, until set back to null.</summary>
    public int? HoldsAtSlide { get; set; }

    public static IEnumerable<(string Id, string Name, GoogleFileKind Kind)> All =>
        Decks.Select(d => (d.Id, d.Name, GoogleFileKind.Slides)).Concat(FakeGoogleSheets.All.Select(s => (s.Id, s.Name, GoogleFileKind.Sheets)))
            .Concat(FakeGoogleDocs.All.Select(d => (d.Id, d.Name, GoogleFileKind.Docs)))
            .Concat(FakeGoogleDrive.All.Select(f => (f.Id, f.Name, GoogleFileKind.Drive)));

    /// <summary>A file changed in Google at <paramref name="at"/>.</summary>
    public void Change(string fileId, DateTimeOffset at) => changed[fileId] = at;

    /// <summary>The first slide of a file taken out in Google, at <paramref name="at"/>: the others keep their ids.</summary>
    public void RemoveFirstSlide(string fileId, DateTimeOffset at) => (shorter[fileId], changed[fileId]) = (true, at);

    public void Delete(string fileId) => deleted[fileId] = true;

    public Task<DateTimeOffset?> ChangedAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        Answer();
        return Task.FromResult(Find(fileId) is null && Sheet(fileId) is null && Doc(fileId) is null && Kept(fileId) is null ? (DateTimeOffset?)null : At(fileId));
    }

    public Task<GoogleFound?> FindAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        Answer();
        return Task.FromResult(Find(fileId) is { } deck
            ? new GoogleFound(deck.Id, deck.Name, At(fileId), GoogleFileKind.Slides)
            {
                Width = deck.Portrait ? 1080 : 1920,
                Height = deck.Portrait ? 1920 : 1080,
                Slides = deck.Titles.Select((_, i) => new GoogleSlide($"slide-{i + 1}", i + 1 == deck.Skipped)).Skip(shorter.ContainsKey(fileId) ? 1 : 0).ToList(),
            }
            : Sheet(fileId) is { } sheet
                ? new GoogleFound(fileId, sheet, At(fileId), GoogleFileKind.Sheets) { Tabs = Sheets.Tabs(fileId) }
                : Doc(fileId) is { } doc ? new GoogleFound(fileId, doc, At(fileId), GoogleFileKind.Docs)
                : Kept(fileId)?.Found(At(fileId)));
    }

    public Task<GoogleCells?> CellsAsync(string access, string fileId, int tab, CellRange? range, CellLimit limit, CancellationToken cancellationToken)
    {
        Answer();
        return Task.FromResult(Sheet(fileId) is null ? null : Sheets.Cells(fileId, tab, range, limit));
    }

    public Task<byte[]?> PdfAsync(string access, string fileId, CancellationToken cancellationToken)
    {
        Answer();
        return Task.FromResult(Doc(fileId) is null ? null : Docs.Pdf(fileId));
    }

    public Task<Stream> ContentAsync(string access, string fileId, long maxBytes, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        Answer();
        if (Drive.Cut.ContainsKey(fileId))
        {
            throw new IOException("The fake Google stops in the middle of this file.");
        }

        return Kept(fileId) is { } file && !Drive.Refused.ContainsKey(fileId)
            ? Task.FromResult(Drive.Content(file))
            : throw new GoogleFileRefusedException("The fake Google does not give this file.");
    }

    public async Task<Stream> SlideAsync(string access, string fileId, string slideId, long maxBytes, CancellationToken cancellationToken)
    {
        Answer();
        if (slideId == $"slide-{DownAtSlide}")
        {
            throw new HttpRequestException("The fake Google is down.");
        }

        while (slideId == $"slide-{HoldsAtSlide}")
        {
            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
        }

        return RefusesSlides || Find(fileId) is not { } deck
            ? throw new GoogleFileRefusedException("The fake Google gives no image.")
            : new MemoryStream(deck.Draw(int.Parse(slideId["slide-".Length..], System.Globalization.CultureInfo.InvariantCulture), 1f));
    }

    public Task<Stream?> ThumbnailAsync(string access, string fileId, bool large, CancellationToken cancellationToken)
    {
        Answer();
        return Task.FromResult<Stream?>(Find(fileId) is { } deck ? new MemoryStream(deck.Draw(1, 0.2f))
            : Sheet(fileId) is { } sheet ? new MemoryStream(FakeGoogleSheets.Thumbnail(sheet))
            : Doc(fileId) is { } doc ? new MemoryStream(FakeGoogleDocs.Thumbnail(doc))
            : Kept(fileId) is { } file ? new MemoryStream(large && file.Form != DriveForm.Pdf ? file.Draw(1600, 900) : file.Thumbnail()) : null);
    }

    private FakeDeck? Find(string fileId) => deleted.ContainsKey(fileId) ? null : Array.Find(Decks, d => d.Id == fileId);

    /// <summary>The name of a spreadsheet; null for another file or a deleted one.</summary>
    private string? Sheet(string fileId) => deleted.ContainsKey(fileId) ? null : FakeGoogleSheets.NameOf(fileId);

    private string? Doc(string fileId) => deleted.ContainsKey(fileId) ? null : FakeGoogleDocs.NameOf(fileId);

    private FakeDriveFile? Kept(string fileId) => deleted.ContainsKey(fileId) ? null : FakeGoogleDrive.Find(fileId);

    private DateTimeOffset At(string fileId) => changed.TryGetValue(fileId, out var at) ? at : Changed;

    private void Answer()
    {
        if (Down)
        {
            throw new HttpRequestException("The fake Google is down.");
        }
    }

    private sealed record FakeDeck(string Id, string Name, string Color, string[] Titles, int Skipped = 0, bool Portrait = false)
    {
        public byte[] Draw(int slide, float scale)
        {
            var (width, height) = Portrait ? (1080 * scale, 1920 * scale) : (1920 * scale, 1080 * scale);
            using var bitmap = new SKBitmap((int)width, (int)height);
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColor.Parse(Color));
                using var band = new SKPaint { Color = SKColors.White.WithAlpha(40) };
                canvas.DrawRect(0, height * 0.72f, width, height * 0.28f, band);
                using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
                using var title = new SKFont(SKTypeface.Default, Math.Min(width, height) * 0.08f);
                using var small = new SKFont(SKTypeface.Default, Math.Min(width, height) * 0.045f);
                canvas.DrawText(Titles[slide - 1], width * 0.08f, height * 0.45f, SKTextAlign.Left, title, ink);
                canvas.DrawText($"Horizon SA · {slide} / {Titles.Length}", width * 0.08f, height * 0.85f, SKTextAlign.Left, small, ink);
            }

            using var image = SKImage.FromBitmap(bitmap);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            return encoded.ToArray();
        }
    }
}
