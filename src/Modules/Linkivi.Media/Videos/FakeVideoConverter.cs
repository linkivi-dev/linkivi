using System.Globalization;
using System.Text;
using SkiaSharp;

namespace Linkivi.Media.Videos;

/// <summary>
/// The converter of the tests (Media:Converter = Fake): no ffmpeg. A file is described by a line of text
/// after its first bytes, such as « fake-video duration=42 width=1080 height=1920 sound=0 »; « unreadable »
/// makes it unreadable, « broken » makes its conversion fail and « nofilm » gives only the thumbnail's picture (at 1 s).
/// The converted file is a copy.
/// </summary>
internal sealed class FakeVideoConverter : IVideoConverter
{
    public async Task<VideoProbe?> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        var text = await DescriptionAsync(path, cancellationToken).ConfigureAwait(false);
        if (text.Contains("unreadable", StringComparison.Ordinal))
        {
            return null;
        }

        return new VideoProbe(
            Value(text, "duration") ?? 12.4,
            (int)(Value(text, "width") ?? 1920),
            (int)(Value(text, "height") ?? 1080),
            Value(text, "sound") != 0,
            KeepsPicture: false,
            KeepsSound: false);
    }

    public async Task ConvertAsync(string source, string target, VideoProbe probe, IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var text = await DescriptionAsync(source, cancellationToken).ConfigureAwait(false);
        var wait = TimeSpan.FromMilliseconds(Value(text, "wait") ?? 0);
        foreach (var share in new[] { 0.25, 0.5, 0.75 })
        {
            progress.Report(share);
            await Task.Delay(wait / 3, cancellationToken).ConfigureAwait(false);
        }

        if (text.Contains("broken", StringComparison.Ordinal))
        {
            throw new VideoConversionException("The fake video is broken.");
        }

        File.Copy(source, target, overwrite: true);
        progress.Report(1);
    }

    public async Task<byte[]> FrameAsync(string path, double seconds, CancellationToken cancellationToken)
    {
        if (seconds != 1 && (await DescriptionAsync(path, cancellationToken).ConfigureAwait(false)).Contains("nofilm", StringComparison.Ordinal))
        {
            throw new VideoConversionException("The fake video gives no picture there.");
        }

        using var bitmap = new SKBitmap(320, 180);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(0x7B, 0x5C, 0xC4));
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    private static async Task<string> DescriptionAsync(string path, CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 512));
    }

    private static double? Value(string text, string name)
    {
        var start = text.IndexOf(name + "=", StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        var value = new string(text[(start + name.Length + 1)..].TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray());
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
