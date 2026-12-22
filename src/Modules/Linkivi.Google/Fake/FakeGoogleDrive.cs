using System.Collections.Concurrent;
using Linkivi.Google.Contracts;
using SkiaSharp;

namespace Linkivi.Google;

/// <summary>
/// The images, videos and PDFs of the fake Google Drive, those of the maquette (applications-google.html, section 8), with neutral names. The
/// tests give a file another content, or make Google refuse it.
/// </summary>
internal sealed class FakeGoogleDrive
{
    private static readonly FakeDriveFile[] Files =
    [
        new("drive-front", "Façade.jpg", DriveForm.Image, "#2E5A88"),
        new("drive-hall", "Hall.png", DriveForm.Image, "#7B5CC4"),
        new("drive-visit", "Visite des locaux.mp4", DriveForm.Video, "#1F2A44"),
        new("drive-plan", "Plan d’accès.pdf", DriveForm.Pdf, "#C0392B"),
        new("drive-team", "Équipe.jpg", DriveForm.Image, "#2E7D5B"),
        new("drive-terrace", "Terrasse.jpg", DriveForm.Image, "#B7791F"),
        new("drive-heavy", "Film complet.mp4", DriveForm.Video, "#34495E") { Size = 3L * 1024 * 1024 * 1024 },
    ];

    /// <summary>How many pages the PDF of the maquette has, for the tests that change it.</summary>
    public int PlanPages { get; set; } = 2;

    /// <summary>The files Google does not give, although it lists them.</summary>
    public ConcurrentDictionary<string, bool> Refused { get; } = new();

    /// <summary>The files whose download is cut in the middle.</summary>
    public ConcurrentDictionary<string, bool> Cut { get; } = new();

    public static IEnumerable<(string Id, string Name)> All => Files.Select(f => (f.Id, f.Name));

    public static FakeDriveFile? Find(string fileId) => Array.Find(Files, f => f.Id == fileId);

    public Stream Content(FakeDriveFile file) => file.Form switch
    {
        DriveForm.Video => typeof(FakeGoogleDrive).Assembly.GetManifestResourceStream("Linkivi.Google.Fake.fake-video.mp4")
            ?? throw new InvalidOperationException("The video of the fake Google Drive is missing."),
        DriveForm.Pdf => new MemoryStream(FakeGoogleDocs.Write(file.Name, PlanPages, landscape: true)),
        _ => new MemoryStream(file.Draw(1600, 900)),
    };
}

internal sealed record FakeDriveFile(string Id, string Name, DriveForm Form, string Color)
{
    public long Size { get; init; } = 200_000;

    public GoogleFound Found(DateTimeOffset at) => new(Id, Name, at, GoogleFileKind.Drive) { Form = Form, Extension = Path.GetExtension(Name), Size = Size };

    public byte[] Thumbnail() => Form == DriveForm.Pdf ? FakeGoogleDocs.Thumbnail(Name) : Draw(320, 180);

    public byte[] Draw(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColor.Parse(Color));
            using var band = new SKPaint { Color = SKColors.White.WithAlpha(40) };
            canvas.DrawRect(0, height * 0.72f, width, height * 0.28f, band);
            using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
            using var title = new SKFont(SKTypeface.Default, height * 0.09f);
            canvas.DrawText(Path.GetFileNameWithoutExtension(Name), width * 0.08f, height * 0.5f, SKTextAlign.Left, title, ink);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(Name.EndsWith(".png", StringComparison.Ordinal) ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, 85);
        return encoded.ToArray();
    }
}
