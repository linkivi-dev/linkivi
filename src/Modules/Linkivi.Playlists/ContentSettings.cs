namespace Linkivi.Playlists;

/// <summary>
/// The settings of an Image or Video content, kept as JSON in the content (spec applications.md, rules 1 to 9).
/// A setting missing from the JSON reads as its default, so a content added before these settings reads as all defaults.
/// </summary>
public sealed record ContentSettings
{
    public const string Whole = "whole";
    public const string Fill = "fill";
    public const string Blur = "blur";
    public const string Black = "black";
    public const string Color = "color";
    public const string NoMotion = "none";
    public const string ZoomIn = "zoom-in";
    public const string ZoomOut = "zoom-out";
    public const int MaxPlays = 10;
    public const int NameMaxLength = 60;

    /// <summary>The eight colours of the charte offered for the background (decision 9).</summary>
    public static readonly IReadOnlyList<string> Swatches = ["#FFFFFF", "#0B1F3A", "#5A6B80", "#2F6FAD", "#1E8E5A", "#CC8400", "#C8372D", "#7B5CC4"];

    public Guid MediaId { get; init; }

    /// <summary><see cref="Whole"/> or <see cref="Fill"/> (rule 5).</summary>
    public string Fit { get; init; } = Whole;

    /// <summary><see cref="Blur"/>, <see cref="Black"/> or <see cref="Color"/>; null for the application's default.</summary>
    public string? Background { get; init; }

    /// <summary>« #RRGGBB », when <see cref="Background"/> is <see cref="Color"/>.</summary>
    public string? BackgroundColor { get; init; }

    /// <summary>The point kept when the content fills the screen, in percent of the width and height.</summary>
    public int FocusX { get; init; } = 50;

    public int FocusY { get; init; } = 50;

    /// <summary>Images only (rule 6).</summary>
    public string Motion { get; init; } = NoMotion;

    /// <summary>Videos only: where the extract starts and ends, in seconds; null for the start and the end of the video (rule 4).</summary>
    public int? Start { get; init; }

    public int? End { get; init; }

    public int Plays { get; init; } = 1;

    /// <summary>Videos only: 0 without sound, otherwise 1 to 100 % of the device's volume (rule 7).</summary>
    public int Volume { get; init; }

    /// <summary>The first and last day the content is shown, both included (rule 8).</summary>
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist; null for the media's name (rule 9).</summary>
    public string? Name { get; init; }

    /// <summary>Blurred around an image, black around a video, unless chosen (rule 5).</summary>
    public string BackgroundFor(string application) => Background ?? (application == Applications.Video ? Black : Blur);

    /// <summary>The extract of a video of <paramref name="length"/> seconds: the whole video, or its first 60 minutes.</summary>
    public (int Start, int End) ExtractOf(int length)
    {
        var start = Math.Clamp(Start ?? 0, 0, Math.Max(0, length - 1));
        var end = Math.Clamp(End ?? Math.Min(length, start + Applications.MaxSeconds), start + 1, Math.Max(start + 1, length));
        return (start, end);
    }

    /// <summary>The extract times the number of plays (rule 4); 0 while the video is being prepared, its length unknown (rule 135).</summary>
    public int VideoSeconds(int length)
    {
        if (length == 0)
        {
            return 0;
        }

        var (start, end) = ExtractOf(length);
        return (end - start) * Plays;
    }
}
