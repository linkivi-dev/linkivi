namespace Linkivi.Media.Contracts;

/// <summary>
/// Files kept with a content of another module, such as the pages of a Canva design (applications.md, rule 93; ADR 0036): media like the
/// others for the screens and the thumbnails, never shown in the library nor offered in the add windows.
/// </summary>
public interface IAttachedMedia
{
    /// <summary>Takes or refuses the file as an import does (medias.md, rule 2); a video is converted in the background. Owner, administrators and editors.</summary>
    Task<ImportedFile> AttachAsync(UploadedFile file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the files kept with contents that no longer use them (rule 93): pages replaced by an update or of a content removed, once no
    /// draft, no published version and no export running uses them (<see cref="IMediaUsage"/>). Owner, administrators and editors.
    /// </summary>
    Task<int> ForgetUnusedAsync(CancellationToken cancellationToken = default);
}
