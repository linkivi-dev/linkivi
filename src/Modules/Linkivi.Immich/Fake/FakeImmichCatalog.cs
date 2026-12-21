using System.Globalization;
using Linkivi.Immich.Contracts;
using SkiaSharp;

namespace Linkivi.Immich;

/// <summary>
/// The albums of the fake Immich (ADR 0039), with neutral names: six albums, one of them past « Afficher plus » and one empty; the photos are
/// drawn on demand, every video is a short real video (<c>Fake/fake-video.mp4</c>).
/// </summary>
internal static class FakeImmichCatalog
{
    private static readonly DateTimeOffset Changed = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Each album: its name, its color, its number of items, and every how many items a video comes (0 for none).</summary>
    private static readonly (string Name, string Color, int Items, int VideoEvery)[] All =
    [
        ("Vie de l'entreprise", "#1F2A44", 24, 10),
        ("Siège", "#00A3B4", 12, 0),
        ("Événements 2026", "#7B5CC4", 70, 20),
        ("Équipes", "#2E7D5B", 8, 4),
        ("Accueil", "#B8860B", 5, 0),
        ("Archives", "#34495E", 0, 0),
    ];

    public static IReadOnlyList<ImmichAlbum> Albums => All.Select((_, n) => Album(n)).ToList();

    public static ImmichAlbum? Album(Guid id) => Index(id, out var album, out _) && album < All.Length ? Album(album) : null;

    /// <summary>The items of an album, the most recent first.</summary>
    public static IEnumerable<ImmichItem> Items(Guid albumId) =>
        Album(albumId) is null ? [] : Enumerable.Range(0, All[AlbumOf(albumId)].Items).Select(i => Item(AlbumOf(albumId), i));

    public static ImmichItem? Item(Guid id) =>
        Index(id, out var album, out var item) && album < All.Length && item >= 0 && item < All[album].Items ? Item(album, item) : null;

    /// <summary>A photo drawn as a JPEG: 320 pixels wide for a thumbnail, 1440 for a preview, 1920 for the full photo.</summary>
    public static byte[] Picture(ImmichItem item, ImmichWanted wanted)
    {
        Index(Guid.Parse(item.Id), out var album, out _);
        var width = wanted switch { ImmichWanted.Thumbnail => 320, ImmichWanted.Preview => 1440, _ => 1920 };
        var height = (int)(width * (double)item.Height / Math.Max(1, item.Width));
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColor.Parse(All[album].Color));
            using var band = new SKPaint { Color = SKColors.White.WithAlpha(40) };
            canvas.DrawRect(0, height * 0.72f, width, height * 0.28f, band);
            using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
            using var title = new SKFont(SKTypeface.Default, Math.Min(width, height) * 0.08f);
            canvas.DrawText(All[album].Name, width * 0.08f, height * 0.45f, SKTextAlign.Left, title, ink);
            canvas.DrawText(item.FileName, width * 0.08f, height * 0.85f, SKTextAlign.Left, title, ink);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 85);
        return encoded.ToArray();
    }

    public static Stream Video() =>
        typeof(FakeImmichCatalog).Assembly.GetManifestResourceStream("Linkivi.Immich.Fake.fake-video.mp4")
        ?? throw new InvalidOperationException("The video of the fake Immich is missing.");

    private static ImmichAlbum Album(int n) =>
        new(Id(n, 0xFFFF_FFFF).ToString(), All[n].Name, All[n].Items, Changed.AddDays(-n), All[n].Items > 0 ? Id(n, 0).ToString() : null);

    private static ImmichItem Item(int album, int n)
    {
        var video = All[album].VideoEvery > 0 && n % All[album].VideoEvery == 3;
        var taken = Changed.DateTime.AddHours(-(6 * n) - album);
        var number = (1000 + n).ToString(CultureInfo.InvariantCulture);
        return video
            ? new ImmichItem(Id(album, n).ToString(), ImmichItemKind.Video, $"VID_{number}.mp4", 1920, 1080, taken, TimeSpan.FromSeconds(12))
            : n % 5 == 4
            ? new ImmichItem(Id(album, n).ToString(), ImmichItemKind.Photo, $"IMG_{number}.jpg", 3024, 4032, taken, TimeSpan.Zero)
            : new ImmichItem(Id(album, n).ToString(), ImmichItemKind.Photo, $"IMG_{number}.jpg", 4032, 3024, taken, TimeSpan.Zero);
    }

    /// <summary>An album has the item number « ffffffff »; its items count from 0.</summary>
    private static Guid Id(int album, uint item) => Guid.Parse($"{album + 1:x8}-0000-4000-8000-0000{item:x8}");

    private static Guid Id(int album, int item) => Id(album, (uint)item);

    private static int AlbumOf(Guid id) => Index(id, out var album, out _) ? album : -1;

    private static bool Index(Guid id, out int album, out int item)
    {
        var text = id.ToString("D");
        album = int.Parse(text[..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture) - 1;
        var last = uint.Parse(text[^8..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        item = last == 0xFFFF_FFFF ? -1 : (int)Math.Min(last, int.MaxValue);
        return album >= 0 && text[9..23] == "0000-4000-8000" && text[24..28] == "0000";
    }
}
