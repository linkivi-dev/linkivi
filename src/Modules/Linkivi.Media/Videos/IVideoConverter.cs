namespace Linkivi.Media.Videos;

/// <summary>
/// What the converter reads of a video. <paramref name="Width"/> and <paramref name="Height"/> are as
/// shown, orientation applied; <paramref name="Ready"/> says the file can be kept as it is (MP4 H.264,
/// AAC or no sound, 1080p and 30 images per second at most, upright).
/// </summary>
internal sealed record VideoProbe(double Duration, int Width, int Height, bool HasSound, bool Ready);

/// <summary>
/// Converts the videos for the screens (spec medias.md, rule 11; ADR 0012). ffmpeg on the server;
/// the tests use a fake converter.
/// </summary>
internal interface IVideoConverter
{
    /// <summary>What the file holds, or null when it is not a readable video.</summary>
    Task<VideoProbe?> ProbeAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="target"/> as an MP4 the screens play; only rewrites the container when
    /// the video is already <see cref="VideoProbe.Ready"/>. Reports the share done, from 0 to 1.
    /// </summary>
    Task ConvertAsync(string source, string target, VideoProbe probe, IProgress<double> progress, CancellationToken cancellationToken);

    /// <summary>The picture at <paramref name="seconds"/>, as a PNG.</summary>
    Task<byte[]> FrameAsync(string path, double seconds, CancellationToken cancellationToken);
}
