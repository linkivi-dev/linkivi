using SkiaSharp;

namespace Linkivi.Media.Images;

/// <summary>
/// The crop, as fractions of the turned image: 0 to 1 from its top left corner. Null when the person did
/// not move the frame: the largest frame of the chosen ratio, centred, is taken.
/// </summary>
internal sealed record CropBox(double X, double Y, double Width, double Height);

/// <summary>
/// What the editor asks (spec medias.md, rule 14): quarter turns to the right, mirrors, a straightening of
/// −45° to 45°, a crop, and three adjustments of −100 to 100, 0 leaving the image as it is.
/// </summary>
internal sealed record Retouch(
    int QuarterTurns = 0, bool FlipHorizontal = false, bool FlipVertical = false, double Straighten = 0,
    double? Ratio = null, CropBox? Crop = null, int Brightness = 0, int Contrast = 0, int Saturation = 0)
{
    public const int AdjustLimit = 100;
    public const double StraightenLimit = 45;

    /// <summary>The same retouch with every value brought back into its range.</summary>
    public Retouch Bounded() => this with
    {
        QuarterTurns = ((QuarterTurns % 4) + 4) % 4,
        Straighten = Math.Clamp(Straighten, -StraightenLimit, StraightenLimit),
        Ratio = Ratio is > 0.05 and < 20 ? Ratio : null,
        Brightness = Math.Clamp(Brightness, -AdjustLimit, AdjustLimit),
        Contrast = Math.Clamp(Contrast, -AdjustLimit, AdjustLimit),
        Saturation = Math.Clamp(Saturation, -AdjustLimit, AdjustLimit),
    };
}

/// <summary>
/// Applies a retouch with SkiaSharp, the library that already reads the images (ADR 0009). The colours follow
/// the CSS filters brightness, contrast and saturate, which the editor uses for its preview.
/// </summary>
internal static class ImageRetouch
{
    /// <summary>The retouched file, in the format of the original; null when the original cannot be read.</summary>
    public static byte[]? Apply(byte[] original, Retouch retouch)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(retouch);
        retouch = retouch.Bounded();
        using var codec = SKCodec.Create(SKData.CreateCopy(original));
        if (codec is null)
        {
            return null;
        }

        using var decoded = SKBitmap.Decode(codec);
        if (decoded is null)
        {
            return null;
        }

        using var upright = codec.EncodedOrigin == SKEncodedOrigin.TopLeft ? null : ImageInspector.Orient(decoded, codec.EncodedOrigin);
        using var turned = Turn(upright ?? decoded, retouch);
        var crop = CropRect(turned.Width, turned.Height, retouch);
        var width = Math.Max(1, (int)Math.Round(crop.Width));
        var height = Math.Max(1, (int)Math.Round(crop.Height));
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var paint = new SKPaint { ColorFilter = Colours(retouch) })
        using (var image = SKImage.FromBitmap(turned))
        {
            surface.Canvas.Clear(SKColors.Transparent);
            surface.Canvas.DrawImage(image, crop, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), paint);
        }

        using var snapshot = surface.Snapshot();
        var format = codec.EncodedFormat is SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp ? codec.EncodedFormat : SKEncodedImageFormat.Jpeg;
        using var encoded = snapshot.Encode(format, 92);
        return encoded?.ToArray();
    }

    /// <summary>
    /// The image turned, then mirrored as seen once turned, then straightened and enlarged just enough to leave
    /// no empty corner. The editor's preview (media-editor.js) draws it in the same order.
    /// </summary>
    internal static SKBitmap Turn(SKBitmap source, Retouch retouch)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(retouch);
        var sideways = retouch.QuarterTurns % 2 == 1;
        var width = sideways ? source.Height : source.Width;
        var height = sideways ? source.Width : source.Height;
        var target = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(width / 2f, height / 2f);
        canvas.RotateDegrees((float)retouch.Straighten);
        var fill = Fill(width, height, retouch.Straighten);
        canvas.Scale(fill, fill);
        canvas.Scale(retouch.FlipHorizontal ? -1 : 1, retouch.FlipVertical ? -1 : 1);
        canvas.RotateDegrees(90 * retouch.QuarterTurns);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None), null);
        return target;
    }

    /// <summary>How much a straightened image grows so that it still covers its frame.</summary>
    internal static float Fill(int width, int height, double degrees)
    {
        var angle = Math.Abs(degrees) * Math.PI / 180;
        var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
        return (float)Math.Max((width * cos + height * sin) / width, (width * sin + height * cos) / height);
    }

    /// <summary>The part kept, in pixels of the turned image: the frame asked, or the largest centred frame of the ratio.</summary>
    internal static SKRect CropRect(int width, int height, Retouch retouch)
    {
        ArgumentNullException.ThrowIfNull(retouch);
        if (retouch.Crop is { } box && box.Width > 0 && box.Height > 0)
        {
            var left = Math.Clamp(box.X, 0, 1) * width;
            var top = Math.Clamp(box.Y, 0, 1) * height;
            var right = Math.Clamp(box.X + box.Width, 0, 1) * width;
            var bottom = Math.Clamp(box.Y + box.Height, 0, 1) * height;
            if (right - left >= 1 && bottom - top >= 1)
            {
                return new SKRect((float)left, (float)top, (float)right, (float)bottom);
            }
        }

        if (retouch.Ratio is not { } ratio)
        {
            return new SKRect(0, 0, width, height);
        }

        var (w, h) = width / (double)height > ratio ? (height * ratio, (double)height) : (width, width / ratio);
        return SKRect.Create((float)((width - w) / 2), (float)((height - h) / 2), (float)w, (float)h);
    }

    /// <summary>Brightness, then contrast, then saturation, as the CSS filters of the preview do; null when nothing changes.</summary>
    internal static SKColorFilter? Colours(Retouch retouch)
    {
        ArgumentNullException.ThrowIfNull(retouch);
        SKColorFilter? filter = null;
        if (retouch.Brightness != 0)
        {
            var k = 1 + (retouch.Brightness / 100f);
            filter = Then(filter, [k, 0, 0, 0, 0, 0, k, 0, 0, 0, 0, 0, k, 0, 0, 0, 0, 0, 1, 0]);
        }

        if (retouch.Contrast != 0)
        {
            var k = 1 + (retouch.Contrast / 100f);
            var shift = 0.5f - (0.5f * k);
            filter = Then(filter, [k, 0, 0, 0, shift, 0, k, 0, 0, shift, 0, 0, k, 0, shift, 0, 0, 0, 1, 0]);
        }

        if (retouch.Saturation != 0)
        {
            var s = 1 + (retouch.Saturation / 100f);
            filter = Then(filter,
            [
                0.213f + (0.787f * s), 0.715f - (0.715f * s), 0.072f - (0.072f * s), 0, 0,
                0.213f - (0.213f * s), 0.715f + (0.285f * s), 0.072f - (0.072f * s), 0, 0,
                0.213f - (0.213f * s), 0.715f - (0.715f * s), 0.072f + (0.928f * s), 0, 0,
                0, 0, 0, 1, 0,
            ]);
        }

        return filter;
    }

    private static SKColorFilter Then(SKColorFilter? first, float[] matrix)
    {
        var next = SKColorFilter.CreateColorMatrix(matrix);
        return first is null ? next : SKColorFilter.CreateCompose(next, first);
    }
}
