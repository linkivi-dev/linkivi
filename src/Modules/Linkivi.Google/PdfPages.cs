using Linkivi.Google.Contracts;
using PDFtoImage;
using PDFtoImage.Exceptions;
using SkiaSharp;

// PDFtoImage has its library for Linux, Windows and macOS, all Linkivi runs on.
#pragma warning disable CA1416

namespace Linkivi.Google;

/// <summary>
/// The pages of a PDF as images (applications.md, rule 129; ADR 0045), sharp enough for a page as wide as a screen, with where their text and
/// pictures are. A PDF that cannot be read is refused (<see cref="GoogleFileRefusedException"/>).
/// </summary>
internal static class PdfPages
{
    /// <summary>The width of the image of a page, in pixels.</summary>
    private const int Width = 2000;

    /// <summary>The longest side: a very long page gets narrower.</summary>
    private const int MaxHeight = 4000;

    /// <summary>A pixel lighter than this is paper.</summary>
    private const byte Paper = 245;

    public static int Count(byte[] pdf) => Read(() => Conversion.GetPageCount(pdf));

    /// <summary>The page <paramref name="number"/>, from 1, as a PNG.</summary>
    public static (Stream Png, PageShape Shape) Draw(byte[] pdf, int number) =>
        Read(() =>
        {
            var size = Conversion.GetPageSize(pdf, number - 1);
            if (size.Width <= 0 || size.Height <= 0)
            {
                throw new GoogleFileRefusedException("A page of the document has no size.");
            }

            var ratio = (double)size.Height / size.Width;
            var width = (int)Math.Max(1, Math.Min(Width, MaxHeight / ratio));
            using var bitmap = Conversion.ToImage(pdf, number - 1, options: new RenderOptions(Width: width, WithAspectRatio: true, WithAnnotations: true, BackgroundColor: SKColors.White));
            using var image = SKImage.FromBitmap(bitmap);
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            return ((Stream)new MemoryStream(encoded.ToArray()), ShapeOf(bitmap));
        });

    /// <summary>The box of what is not white paper.</summary>
    internal static PageShape ShapeOf(SKBitmap page)
    {
        var (width, height) = (page.Width, page.Height);
        var (left, top, right, bottom) = (width, height, -1, -1);
        var pixels = page.GetPixelSpan();
        for (var y = 0; y < height; y++)
        {
            var row = pixels.Slice(y * page.RowBytes, width * 4);
            for (var x = 0; x < width; x++)
            {
                if (row[x * 4] < Paper || row[(x * 4) + 1] < Paper || row[(x * 4) + 2] < Paper)
                {
                    (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), y);
                }
            }
        }

        var ratio = Math.Round((double)height / width, 4);
        return right < 0
            ? new PageShape(ratio, 0, 0, 1, 1, Blank: true)
            : new PageShape(ratio, Share(left, width), Share(top, height), Share(right + 1, width), Share(bottom + 1, height));
    }

    private static double Share(int at, int of) => Math.Round((double)at / of, 4);

    private static T Read<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (PdfException error)
        {
            throw new GoogleFileRefusedException($"The PDF Google gave cannot be read: {error.Message}");
        }
    }
}
