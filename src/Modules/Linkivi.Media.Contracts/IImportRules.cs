namespace Linkivi.Media.Contracts;

/// <summary>What the offer of the current organization lets into its library (medias.md, rules 10 to 10 ter; ADR 0042).</summary>
public interface IImportRules
{
    /// <summary>
    /// The limit of the offer a file goes over, with what is known of it before it arrives: <paramref name="size"/> in bytes and
    /// <paramref name="seconds"/> are 0 when they are not known. The import checks again.
    /// </summary>
    Task<ImportRefusal?> RefusedAsync(bool video, long size, double seconds, CancellationToken cancellationToken = default);

    /// <summary>The heaviest file worth receiving.</summary>
    Task<long> MaxBytesAsync(bool video, CancellationToken cancellationToken = default);

    /// <summary>Why the offer refused some of the files, and what the person may do; null when the offer has nothing to do with it.</summary>
    Task<ImportNote?> ExplainAsync(IReadOnlyList<ImportedFile> files, CancellationToken cancellationToken = default);
}

/// <summary>« « Tournage 4K » pèse 780 Mo : 500 Mo au plus par vidéo avec Essentiel. » and « Passer à Pro », for the owner.</summary>
public sealed record ImportNote(string Text, string? LinkText = null, string? Link = null);
