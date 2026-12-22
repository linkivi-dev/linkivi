namespace Linkivi.Media.Videos;

/// <summary>
/// What the converter reads of a video. <paramref name="Width"/> and <paramref name="Height"/> are as
/// shown, orientation applied. <paramref name="KeepsPicture"/> says the images can be kept as they are
/// (H.264, 1080p and 30 images per second at most, upright), <paramref name="KeepsSound"/> the same of the
/// sound (AAC, or none): what is kept is copied without loss, only the rest is encoded.
/// </summary>
internal sealed record VideoProbe(double Duration, int Width, int Height, bool HasSound, bool KeepsPicture, bool KeepsSound, double Rate = 30);

/// <summary>
/// Converts the videos for the screens (spec medias.md, rule 11; ADR 0012). ffmpeg on the server;
/// the tests use a fake converter.
/// </summary>
internal interface IVideoConverter
{
    /// <summary>What the file holds, or null when it is not a readable video.</summary>
    Task<VideoProbe?> ProbeAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Writes <paramref name="target"/> as an MP4 the screens play, encoding only the images or the
    /// sound that cannot be kept (<see cref="VideoProbe"/>). Reports the share done, from 0 to 1.
    /// </summary>
    Task ConvertAsync(string source, string target, VideoProbe probe, IProgress<double> progress, CancellationToken cancellationToken);

    /// <summary>The picture at <paramref name="seconds"/>, as a PNG.</summary>
    Task<byte[]> FrameAsync(string path, double seconds, CancellationToken cancellationToken);
}
