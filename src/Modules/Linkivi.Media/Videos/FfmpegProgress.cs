using System.Globalization;

namespace Linkivi.Media.Videos;

/// <summary>
/// The share done, from the lines ffmpeg writes with « -progress ». Its time is the one of the track the least
/// advanced: since ffmpeg 7 it stays « N/A », or stops, when the sound is empty or ends before the images. The
/// images written are counted too, and the larger share wins.
/// </summary>
internal sealed class FfmpegProgress(double duration, double rate)
{
    private double done;

    /// <summary>The share done, from 0 to 1, when <paramref name="line"/> moves it forward; null otherwise.</summary>
    public double? Read(string line)
    {
        var share = Value(line, "out_time_us=") / 1_000_000 / duration ?? Value(line, "frame=") / rate / duration;
        if (share is not { } value || !double.IsFinite(value) || value <= done)
        {
            return null;
        }

        done = Math.Min(value, 1);
        return done;
    }

    private static double? Value(string line, string name) =>
        line.StartsWith(name, StringComparison.Ordinal)
        && long.TryParse(line.AsSpan(name.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
