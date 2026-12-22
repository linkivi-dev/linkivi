using System.Collections.Concurrent;
using SkiaSharp;

namespace Linkivi.Google;

/// <summary>
/// The documents of the fake Google Drive, those of the maquette (applications-google.html, section 6), as real PDFs: A4 pages with a title,
/// paragraphs and wide margins. The tests make one shorter or give a file that is not a PDF.
/// </summary>
internal sealed class FakeGoogleDocs
{
    private const float PageWidth = 595;

    private const float PageHeight = 842;

    private const float Margin = 71;

    private static readonly FakeDoc[] Docs =
    [
        new("doc-news", "Informations internes", 3),
        new("doc-visit", "Consignes de visite", 1),
        new("doc-menu", "Programme de la journée", 2, Landscape: true),
        new("doc-long", "Règlement complet", 101),
    ];

    private static readonly (string Title, string Text)[] Parts =
    [
        ("Semaine 52", "Le Siège reste ouvert jusqu’au 24 décembre à midi. L’accueil reprend le lundi 4 janvier."),
        ("Horaires des fêtes", "Le parking nord ferme le 23 décembre au soir. Merci d’utiliser l’entrée du Siège."),
        ("Nouveaux badges", "Les badges bleus sont à retirer à l’accueil dès le 5 janvier."),
        ("Contacts utiles", "Accueil du Siège, du lundi au vendredi, de 8 h à 18 h."),
        ("Prochaines dates", "Point général le 7 janvier à 10 h, salle Alpha. Portes ouvertes le 20 mars."),
    ];

    private readonly ConcurrentDictionary<string, int> pages = new();

    /// <summary>Google gives something that is not a PDF.</summary>
    public bool Broken { get; set; }

    public static IEnumerable<(string Id, string Name)> All => Docs.Select(d => (d.Id, d.Name));

    public static string? NameOf(string fileId) => Array.Find(Docs, d => d.Id == fileId)?.Name;

    /// <summary>The document now has this many pages.</summary>
    public void Resize(string fileId, int count) => pages[fileId] = count;

    public byte[] Pdf(string fileId)
    {
        if (Broken)
        {
            return "This is not a PDF."u8.ToArray();
        }

        var doc = Array.Find(Docs, d => d.Id == fileId)!;
        return Write(doc.Name, pages.TryGetValue(fileId, out var changed) ? changed : doc.Pages, doc.Landscape);
    }

    /// <summary>A PDF of this many pages.</summary>
    public static byte[] Write(string name, int count, bool landscape)
    {
        using var file = new MemoryStream();
        using (var pdf = SKDocument.CreatePdf(file))
        {
            var (width, height) = landscape ? (PageHeight, PageWidth) : (PageWidth, PageHeight);
            for (var page = 1; page <= count; page++)
            {
                Draw(pdf.BeginPage(width, height), width, name, page, last: page == count && count > 1);
                pdf.EndPage();
            }

            pdf.Close();
        }

        return file.ToArray();
    }

    /// <summary>The first page, small.</summary>
    public static byte[] Thumbnail(string name)
    {
        using var bitmap = new SKBitmap(210, 297);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(210 / PageWidth);
            Draw(canvas, PageWidth, name, 1, last: false);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>The last page is half empty, as the end of most documents.</summary>
    private static void Draw(SKCanvas canvas, float width, string name, int page, bool last)
    {
        using var ink = new SKPaint { Color = SKColor.Parse("#202124"), IsAntialias = true };
        using var blue = new SKPaint { Color = SKColor.Parse("#1F5A8F"), IsAntialias = true };
        using var title = new SKFont(SKTypeface.Default, 26);
        using var heading = new SKFont(SKTypeface.Default, 17);
        using var text = new SKFont(SKTypeface.Default, 12);
        var y = Margin + 26;
        if (page == 1)
        {
            canvas.DrawText(name, Margin, y, SKTextAlign.Left, title, ink);
            y += 40;
        }

        for (var part = 0; part < (last ? 2 : width > PageWidth ? 3 : 5); part++)
        {
            var (head, body) = Parts[(part + page - 1) % Parts.Length];
            canvas.DrawText(head, Margin, y, SKTextAlign.Left, heading, blue);
            y += 22;
            foreach (var line in Lines(body + " " + body, text, width - (2 * Margin)))
            {
                canvas.DrawText(line, Margin, y, SKTextAlign.Left, text, ink);
                y += 17;
            }

            y += 22;
        }
    }

    private static IEnumerable<string> Lines(string body, SKFont font, float width)
    {
        var line = "";
        foreach (var word in body.Split(' '))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (font.MeasureText(longer) > width)
            {
                yield return line;
                longer = word;
            }

            line = longer;
        }

        yield return line;
    }

    private sealed record FakeDoc(string Id, string Name, int Pages, bool Landscape = false);
}
