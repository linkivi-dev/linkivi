using System.Text.Json.Serialization;
using Linkivi.Google.Contracts;

namespace Linkivi.Playlists;

/// <summary>
/// The settings of a Google Drive content, kept as JSON in the content (applications.md, rules 130 to 130 quater): the files chosen, in order, each with
/// the copy it shows, and how they are shown. The pictures are written once every copy asked for is done.
/// </summary>
public sealed record GoogleDriveSettings
{
    /// <summary>The files, and the images, videos and pages they make, at most in a content (rule 130 quater).</summary>
    public const int MaxFiles = PagesSettings.MaxPages;

    public IReadOnlyList<GoogleDriveFile> Files { get; init; } = [];

    /// <summary><see cref="SlideshowSettings.Sequence"/> (the default) or <see cref="SlideshowSettings.Random"/>.</summary>
    public string Order { get; init; } = SlideshowSettings.Sequence;

    /// <summary>How long each image and each page of a PDF stays; the videos play whole, once.</summary>
    public int SecondsPerImage { get; init; } = 10;

    /// <summary>The videos: 0 without sound (the default), otherwise 1 to 100 %.</summary>
    public int Volume { get; init; }

    public string Transition { get; init; } = SlideshowSettings.Fade;

    /// <summary><see cref="SlideshowSettings.Slow"/>, <see cref="SlideshowSettings.NormalSpeed"/> (the default) or <see cref="SlideshowSettings.Fast"/> (rule 39 bis).</summary>
    public string TransitionSpeed { get; init; } = SlideshowSettings.NormalSpeed;

    /// <summary><see cref="ContentSettings.Whole"/> (the default) or <see cref="ContentSettings.Fill"/>.</summary>
    public string Fit { get; init; } = ContentSettings.Whole;

    /// <summary>Around a picture shown whole: null for the usual one, blurred, black or a colour.</summary>
    public string? Background { get; init; }

    public string? BackgroundColor { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>The name in the playlist; null for <see cref="Title"/>.</summary>
    public string? Name { get; init; }

    /// <summary>The name of the first file, « Façade.jpg +5 » when there are others.</summary>
    [JsonIgnore]
    public string Title => Files switch { [] => "Google Drive", [var one] => one.Name, [var first, ..] => $"{first.Name} +{Files.Count - 1}" };

    [JsonIgnore]
    public string NameShown => Name ?? Title;

    [JsonIgnore]
    public string BackgroundShown => Background ?? ContentSettings.Blur;

    /// <summary>What passes, in order: an image, a video, or each page of a PDF, of the files ticked and already copied.</summary>
    [JsonIgnore]
    public IReadOnlyList<GoogleDrivePicture> Played =>
        Files.Where(f => !f.Out).SelectMany(f => f.Pages.Select(p => new GoogleDrivePicture(p, f.Form == DriveForm.Video, f.Seconds))).ToList();

    /// <summary>How long the content lasts; a file not copied yet counts as one image.</summary>
    [JsonIgnore]
    public int TotalSeconds => Math.Max(Applications.MinSeconds, Files.Where(f => !f.Out).Sum(f => f.LastsFor(SecondsPerImage)));

    /// <summary>More than 100 pictures or 60 minutes, found out by the copy: the content stays out of the screens (rule 130 quater).</summary>
    [JsonIgnore]
    public bool TooMuch => Played.Count > MaxFiles || TotalSeconds > Applications.MaxSeconds;

    /// <summary>When the last file was taken from Google; null while none was.</summary>
    [JsonIgnore]
    public DateTimeOffset? CopiedAt => Files.Max(f => f.CopiedAt);
}

/// <summary>A picture of a Google Drive content: its media, and the length of a video in seconds.</summary>
public sealed record GoogleDrivePicture(Guid MediaId, bool Video, int Seconds);

/// <summary>A file of a Google Drive content, with the copy whose pictures it shows, as <see cref="GooglePagesSettings"/> for the pages of a file.</summary>
public sealed record GoogleDriveFile
{
    public string FileId { get; init; } = "";

    public string Name { get; init; } = "";

    public DriveForm Form { get; init; }

    /// <summary>Unticked in the strip: kept in the content, out of the screens.</summary>
    public bool Out { get; init; }

    public Guid CopyId { get; init; }

    public DateTimeOffset? CopiedAt { get; init; }

    /// <summary>When the file copied was last changed in Google: a later change is taken again.</summary>
    public DateTimeOffset? FileUpdatedAt { get; init; }

    /// <summary>The copy of an update while it runs, or once it failed; the pictures shown stay those of <see cref="CopyId"/>.</summary>
    public Guid? UpdateId { get; init; }

    /// <summary>The copy « Mise à jour automatique » started.</summary>
    public Guid? AutoCopyId { get; init; }

    /// <summary>The media: one for an image or a video, one per page for a PDF.</summary>
    public IReadOnlyList<Guid> Pages { get; init; } = [];

    /// <summary>The length of a video.</summary>
    public int Seconds { get; init; }

    /// <summary>The copy the file waits for: its update, or its first one; null when it waits for none.</summary>
    [JsonIgnore]
    public Guid? Awaited => UpdateId ?? (CopiedAt is null ? CopyId : null);

    public int LastsFor(int secondsPerImage) =>
        Form == DriveForm.Video ? Math.Max(Applications.MinSeconds, Seconds) : Math.Max(1, Pages.Count) * secondsPerImage;
}
