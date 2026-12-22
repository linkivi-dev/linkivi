using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Linkivi.Media.Storage;
using Microsoft.Extensions.Options;

namespace Linkivi.Media.Videos;

/// <summary>
/// ffmpeg and ffprobe, run as programs of the server (ADR 0012). Output: MP4, H.264 (yuv420p), AAC
/// stereo, at most 1920 × 1080 (1080 × 1920 upright), at most 30 images per second, upright, with the
/// index at the start so that playing begins before the whole file is read.
/// </summary>
internal sealed class FfmpegVideoConverter(IOptions<MediaOptions> options) : IVideoConverter
{
    private const double MaxRate = 30.5;

    private const string Scale =
        "scale=w='if(gte(iw,ih),min(1920,iw),min(1080,iw))':h='if(gte(iw,ih),min(1080,ih),min(1920,ih))'"
        + ":force_original_aspect_ratio=decrease:force_divisible_by=2";

    public async Task<VideoProbe?> ProbeAsync(string path, CancellationToken cancellationToken)
    {
        var (code, output, _) = await RunAsync(
            options.Value.Ffprobe,
            ["-v", "error", "-print_format", "json", "-show_format", "-show_streams", path],
            null,
            cancellationToken).ConfigureAwait(false);
        return code == 0 ? Read(output) : null;
    }

    public async Task ConvertAsync(string source, string target, VideoProbe probe, IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(progress);
        List<string> arguments = ["-y", "-hide_banner", "-nostdin", "-i", source, "-map", "0:v:0", "-map", "0:a:0?"];
        arguments.AddRange(probe.KeepsPicture
            ? ["-c:v", "copy"]
            : ["-vf", Scale, "-fpsmax", "30", "-c:v", "libx264", "-preset", "veryfast", "-crf", "23", "-pix_fmt", "yuv420p"]);
        arguments.AddRange(probe.KeepsSound
            ? ["-c:a", "copy"]
            : ["-c:a", "aac", "-b:a", "128k", "-ac", "2"]);
        arguments.AddRange(["-movflags", "+faststart", "-progress", "pipe:1", "-nostats", target]);
        var share = new FfmpegProgress(probe.Duration, Math.Min(probe.Rate, 30));
        var (code, _, errors) = await RunAsync(options.Value.Ffmpeg, arguments, line =>
        {
            if (share.Read(line) is { } done)
            {
                progress.Report(done);
            }
        }, cancellationToken).ConfigureAwait(false);
        if (code != 0)
        {
            throw new VideoConversionException($"ffmpeg ended with code {code}: {errors}");
        }
    }

    public async Task<byte[]> FrameAsync(string path, double seconds, CancellationToken cancellationToken)
    {
        var frame = Path.Combine(Path.GetTempPath(), $"linkivi-{Guid.NewGuid():N}.frame.png");
        try
        {
            var (code, _, errors) = await RunAsync(
                options.Value.Ffmpeg,
                ["-y", "-hide_banner", "-nostdin", "-ss", seconds.ToString("0.###", CultureInfo.InvariantCulture), "-i", path, "-frames:v", "1", frame],
                null,
                cancellationToken).ConfigureAwait(false);
            if (code != 0 || !File.Exists(frame))
            {
                throw new VideoConversionException($"No picture taken: {errors}");
            }

            return await File.ReadAllBytesAsync(frame, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            File.Delete(frame);
        }
    }

    /// <summary>The probe of ffprobe's JSON; null without a video stream or a duration.</summary>
    internal static VideoProbe? Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("streams", out var streams))
        {
            return null;
        }

        JsonElement? video = null;
        JsonElement? audio = null;
        foreach (var stream in streams.EnumerateArray())
        {
            var type = Text(stream, "codec_type");
            if (type == "video" && video is null && !IsPicture(stream))
            {
                video = stream;
            }
            else if (type == "audio" && audio is null)
            {
                audio = stream;
            }
        }

        var format = root.TryGetProperty("format", out var f) ? f : default;
        var duration = Number(format, "duration") ?? (video is { } v ? Number(v, "duration") : null);
        if (video is not { } picture || duration is not > 0)
        {
            return null;
        }

        var width = (int)(Number(picture, "width") ?? 0);
        var height = (int)(Number(picture, "height") ?? 0);
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var rotation = Rotation(picture);
        var (shownWidth, shownHeight) = Math.Abs(rotation) % 180 == 90 ? (height, width) : (width, height);
        var rate = Rate(Text(picture, "avg_frame_rate"));
        var container = Text(format, "format_name") ?? "";
        var keepsPicture = (container.Contains("mp4", StringComparison.Ordinal) || container.Contains("matroska", StringComparison.Ordinal))
            && Text(picture, "codec_name") == "h264"
            && Text(picture, "pix_fmt") is "yuv420p" or "yuvj420p"
            && rate <= MaxRate
            && rotation == 0
            && Math.Max(shownWidth, shownHeight) <= 1920 && Math.Min(shownWidth, shownHeight) <= 1080;
        var keepsSound = audio is null || Text(audio.Value, "codec_name") == "aac";
        return new VideoProbe(duration.Value, shownWidth, shownHeight, audio is not null, keepsPicture, keepsSound, rate);
    }

    /// <summary>A cover picture stored as a video stream (in MP4 and MKV files) is not the video.</summary>
    private static bool IsPicture(JsonElement stream) =>
        stream.TryGetProperty("disposition", out var disposition)
        && disposition.TryGetProperty("attached_pic", out var attached)
        && attached.ValueKind == JsonValueKind.Number && attached.GetInt32() == 1;

    private static int Rotation(JsonElement stream)
    {
        if (stream.TryGetProperty("side_data_list", out var sides))
        {
            foreach (var side in sides.EnumerateArray())
            {
                if (Number(side, "rotation") is { } rotation)
                {
                    return (int)rotation;
                }
            }
        }

        return stream.TryGetProperty("tags", out var tags) && Number(tags, "rotate") is { } rotate ? (int)rotate : 0;
    }

    private static double Rate(string? fraction)
    {
        var parts = (fraction ?? "").Split('/');
        return parts.Length == 2
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var top)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var bottom) && bottom > 0
            ? top / bottom
            : double.MaxValue;
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? Number(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null,
        };
    }

    /// <summary>Runs a program; each line of its output goes to <paramref name="onLine"/> (or is kept when null); the end of its errors is kept for the log.</summary>
    private static async Task<(int Code, string Output, string Errors)> RunAsync(
        string program, IEnumerable<string> arguments, Action<string>? onLine, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            throw new VideoConversionException($"{program} could not be started: {error.Message}");
        }

        var output = new System.Text.StringBuilder();
        var errors = new Queue<string>();
        var reading = Task.Run(
            async () =>
            {
                while (await process.StandardOutput.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
                {
                    if (onLine is null)
                    {
                        output.AppendLine(line);
                    }
                    else
                    {
                        onLine(line);
                    }
                }
            },
            cancellationToken);
        var failing = Task.Run(
            async () =>
            {
                while (await process.StandardError.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
                {
                    errors.Enqueue(line);
                    if (errors.Count > 5)
                    {
                        errors.Dequeue();
                    }
                }
            },
            cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            await Task.WhenAll(reading, failing).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, output.ToString(), string.Join(" | ", errors));
    }
}

internal sealed class VideoConversionException(string message) : Exception(message);
