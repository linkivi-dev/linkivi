namespace Linkivi.Media.Contracts;

/// <summary>Why a file was not imported (spec medias.md, rule 2).</summary>
public enum ImportRefusal
{
    UnsupportedType,
    TooHeavy,
    Unreadable,
    TooLarge,
    StorageFailed,
}

/// <summary>What one import takes.</summary>
public static class ImportLimits
{
    public const int MaxFiles = 20;

    public const long MaxBytes = 25L * 1024 * 1024;

    /// <summary>The largest form that carries an import.</summary>
    public const long MaxRequestBytes = (MaxFiles * MaxBytes) + (1024 * 1024);
}

/// <summary>A file sent by the person, read once by the import.</summary>
public sealed record UploadedFile(string FileName, long Length, Func<Stream> OpenRead);

/// <summary>The outcome for one file: the new media, or the reason it was refused.</summary>
public sealed record ImportedFile(string FileName, ImportRefusal? Refusal, Guid? Id = null);
