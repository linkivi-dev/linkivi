using SkiaSharp;

namespace Linkivi.Media.Images;

internal enum ImageRefusal
{
    UnsupportedType,
    Unreadable,
    TooLarge,
}

/// <summary>
/// An image accepted for the library. <see cref="Upright"/> holds the file turned upright when its
/// EXIF orientation was not « normal », null when the original is kept as it is.
/// </summary>
internal sealed record InspectedImage(string ContentType, string Extension, int Width, int Height, byte[]? Upright, byte[] Thumbnail);

/// <summary>
/// Reads an imported file (spec medias.md, rules 2 to 4): its type from its content, its
/// dimensions and orientation, and makes its thumbnail. SkiaSharp does the work (ADR 0009).
/// </summary>
internal static class ImageInspector
{
    public const int MaxSide = 8000;
    public const int ThumbnailWidth = 400;

    private static readonly Dictionary<SKEncodedImageFormat, (string ContentType, string Extension)> Accepted = new()
    {
        [SKEncodedImageFormat.Jpeg] = ("image/jpeg", ".jpg"),
        [SKEncodedImageFormat.Png] = ("image/png", ".png"),
        [SKEncodedImageFormat.Gif] = ("image/gif", ".gif"),
        [SKEncodedImageFormat.Webp] = ("image/webp", ".webp"),
    };

    public static (InspectedImage? Image, ImageRefusal? Refusal) Inspect(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!LooksLikeAcceptedImage(content))
        {
            return (null, ImageRefusal.UnsupportedType);
        }

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null || !Accepted.TryGetValue(codec.EncodedFormat, out var type))
        {
            return (null, ImageRefusal.Unreadable);
        }

        if (codec.Info.Width > MaxSide || codec.Info.Height > MaxSide)
        {
            return (null, ImageRefusal.TooLarge);
        }

        using var decoded = Decode(codec);
        if (decoded is null)
        {
            return (null, ImageRefusal.Unreadable);
        }

        var origin = codec.EncodedFormat == SKEncodedImageFormat.Gif ? SKEncodedOrigin.TopLeft : codec.EncodedOrigin;
        using var upright = origin == SKEncodedOrigin.TopLeft ? null : Orient(decoded, origin);
        var shown = upright ?? decoded;
        return (new InspectedImage(
            type.ContentType,
            type.Extension,
            shown.Width,
            shown.Height,
            upright is null ? null : Encode(upright, codec.EncodedFormat),
            Thumbnail(shown)), null);
    }

    /// <summary>The thumbnail of a picture taken from a video (a PNG frame); null when it cannot be read.</summary>
    public static byte[]? ThumbnailOf(byte[] picture)
    {
        using var decoded = SKBitmap.Decode(picture);
        return decoded is null ? null : Thumbnail(decoded);
    }

    /// <summary>The signature of a JPEG, PNG, GIF or WebP file: anything else (PDF, SVG…) is not an image we take.</summary>
    private static bool LooksLikeAcceptedImage(byte[] content)
    {
        ReadOnlySpan<byte> head = content.AsSpan(0, Math.Min(content.Length, 12));
        return head.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })
            || head.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
            || head.StartsWith("GIF87a"u8) || head.StartsWith("GIF89a"u8)
            || (head.Length == 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..].SequenceEqual("WEBP"u8));
    }

    /// <summary>The whole first frame, or null when the file stops before its end.</summary>
    private static SKBitmap? Decode(SKCodec codec)
    {
        var info = codec.Info.WithColorType(SKImageInfo.PlatformColorType).WithAlphaType(SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) == SKCodecResult.Success)
        {
            return bitmap;
        }

        bitmap.Dispose();
        return null;
    }

    /// <summary>Applies the EXIF orientation: Chromium 80 (the oldest player) would show the photo sideways.</summary>
    internal static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var target = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(target);
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(target.Width, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(target.Width, target.Height);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, target.Height);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(target.Width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(target.Width, target.Height);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, target.Height);
                canvas.RotateDegrees(270);
                break;
        }

        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
        return target;
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format == SKEncodedImageFormat.Png ? SKEncodedImageFormat.Png : format, 90)
            ?? image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    /// <summary>A JPEG at most 400 px wide, on white so that transparent images stay readable.</summary>
    private static byte[] Thumbnail(SKBitmap shown)
    {
        var width = Math.Min(ThumbnailWidth, shown.Width);
        var height = Math.Max(1, (int)Math.Round(shown.Height * (double)width / shown.Width));
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear(SKColors.White);
        using var image = SKImage.FromBitmap(shown);
        surface.Canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, 80);
        return encoded.ToArray();
    }
}
