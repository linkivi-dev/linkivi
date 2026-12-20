using Linkivi.Canva.Contracts;
using SkiaSharp;

namespace Linkivi.Canva;

/// <summary>
/// The designs of the fake Canva, those of the maquette (applications-canva.html), with neutral names: their thumbnails and pages are drawn
/// on demand; the video design gives a short real video (<c>Fake/fake-video.mp4</c>).
/// </summary>
internal static class FakeCanvaCatalog
{
    public const string Thumbnails = "/canva/fake/designs";

    /// <summary>When every design of the fake Canva was last changed, until a test changes one.</summary>
    public static readonly DateTimeOffset Changed = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly (CanvaDesign Design, string Color, string[] Titles)[] All =
    [
        (Design("fake-welcome", "Bienvenue au Siège", CanvaDesignKind.Presentation, 6, 1920, 1080), "#1F2A44",
            ["Bienvenue au Siège", "Le programme du jour", "Wi-Fi invités", "Nos équipes", "Chiffres clés", "Merci de votre visite"]),
        (Design("fake-week", "Accueil — semaine 50", CanvaDesignKind.Presentation, 4, 1920, 1080), "#00A3B4",
            ["Accueil", "Lundi et mardi", "Mercredi et jeudi", "Vendredi"]),
        (Design("fake-open", "Portes ouvertes", CanvaDesignKind.Other, 1, 1080, 1920), "#7B5CC4", ["Portes ouvertes"]),
        (Design("fake-figures", "Chiffres du trimestre", CanvaDesignKind.Video, 1, 1920, 1080), "#2E7D5B", ["Chiffres du trimestre"]),
        (Design("fake-safety", "Consignes de sécurité", CanvaDesignKind.Presentation, 3, 1920, 1080), "#C0392B",
            ["Consignes de sécurité", "En cas d'alarme", "Points de rassemblement"]),
        (Design("fake-year", "Belles fêtes", CanvaDesignKind.Other, 1, 1080, 1080), "#B8860B", ["Belles fêtes"]),
        (Design("fake-report", "Rapport annuel 2026", CanvaDesignKind.Presentation, 12, 1920, 1080), "#34495E",
            [.. Enumerable.Range(1, 12).Select(n => n == 1 ? "Rapport annuel 2026" : $"Horizon SA · {n}")]),
    ];

    /// <summary>The folders of the fake Canva (applications.md, rule 100): each with its parent (« root » for the top) and its designs.</summary>
    private static readonly (CanvaFolder Folder, string Parent, string[] Designs)[] AllFolders =
    [
        (new CanvaFolder("fake-folder-communication", "Communication"), "root", ["fake-safety", "fake-report"]),
        (new CanvaFolder("fake-folder-events", "Événements"), "root", []),
        (new CanvaFolder("fake-folder-fairs", "Salons"), "fake-folder-events", ["fake-year"]),
    ];

    public static IEnumerable<CanvaDesign> Designs => All.Select(d => d.Design);

    /// <summary>The folders and the ids of the designs of a folder; null for a folder that does not exist.</summary>
    public static (IReadOnlyList<CanvaFolder> Folders, IReadOnlyList<string> Designs)? Folder(string id)
    {
        if (id != "root" && FolderName(id) is null)
        {
            return null;
        }

        var placed = AllFolders.SelectMany(f => f.Designs).ToHashSet();
        return (
            AllFolders.Where(f => f.Parent == id).Select(f => f.Folder).ToList(),
            id == "root" ? Designs.Select(d => d.Id).Where(d => !placed.Contains(d)).ToList() : AllFolders.First(f => f.Folder.Id == id).Designs);
    }

    public static string? FolderName(string id) => AllFolders.FirstOrDefault(f => f.Folder.Id == id).Folder?.Name;

    public static CanvaDesign? Find(string id) => All.FirstOrDefault(d => d.Design.Id == id).Design;

    /// <summary>A page of a design as a PNG, at a tenth of its size for a thumbnail.</summary>
    public static byte[] Page(string id, int page, bool thumbnail)
    {
        var (design, color, titles) = All.First(d => d.Design.Id == id);
        var scale = thumbnail ? 0.2f : 1f;
        var (width, height) = ((int)(design.Width * scale), (int)(design.Height * scale));
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColor.Parse(color));
            using var band = new SKPaint { Color = SKColors.White.WithAlpha(40) };
            canvas.DrawRect(0, height * 0.72f, width, height * 0.28f, band);
            using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
            using var title = new SKFont(SKTypeface.Default, Math.Min(width, height) * 0.09f);
            using var small = new SKFont(SKTypeface.Default, Math.Min(width, height) * 0.045f);
            canvas.DrawText(titles[Math.Clamp(page - 1, 0, titles.Length - 1)], width * 0.08f, height * 0.45f, SKTextAlign.Left, title, ink);
            canvas.DrawText($"Horizon SA · {page} / {design.Pages}", width * 0.08f, height * 0.85f, SKTextAlign.Left, small, ink);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>The video of the video design.</summary>
    public static Stream Video() =>
        typeof(FakeCanvaCatalog).Assembly.GetManifestResourceStream("Linkivi.Canva.Fake.fake-video.mp4")
        ?? throw new InvalidOperationException("The video of the fake Canva is missing.");

    private static CanvaDesign Design(string id, string title, CanvaDesignKind kind, int pages, int width, int height) =>
        new(id, title, kind, pages, width, height, $"{Thumbnails}/{id}.png", Changed, $"https://www.canva.com/design/{id}/edit");
}
