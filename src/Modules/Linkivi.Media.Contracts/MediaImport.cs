namespace Linkivi.Media.Contracts;

/// <summary>Why a file was not imported (spec medias.md, rule 2).</summary>
public enum ImportRefusal
{
    UnsupportedType,
    TooHeavy,
    Unreadable,
    TooLarge,
    StorageFailed,
    TooLong,
    VideosUnavailable,

    /// <summary>The media library holds as many bytes as the offer allows (facturation.md, rule 2).</summary>
    LibraryFull,

    /// <summary>The media library holds as many media as the offer allows.</summary>
    MediaLimit,
}

/// <summary>What one import takes.</summary>
public static class ImportLimits
{
    public const int MaxFiles = 20;

    /// <summary>The heaviest image.</summary>
    public const long MaxBytes = 25L * 1024 * 1024;

    /// <summary>The heaviest video (decision 7 of the maquette listes-applications-videos).</summary>
    public const long MaxVideoBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>The longest video: two hours.</summary>
    public const int MaxVideoSeconds = 2 * 60 * 60;

    /// <summary>The largest form that carries an import: one video at its largest and the other files as images.</summary>
    public const long MaxRequestBytes = MaxVideoBytes + (MaxFiles * MaxBytes) + (1024 * 1024);
}

/// <summary>A file sent by the person, read once by the import.</summary>
public sealed record UploadedFile(string FileName, long Length, Func<Stream> OpenRead);

/// <summary>The outcome for one file: the new media, or the reason it was refused.</summary>
public sealed record ImportedFile(string FileName, ImportRefusal? Refusal, Guid? Id = null);
