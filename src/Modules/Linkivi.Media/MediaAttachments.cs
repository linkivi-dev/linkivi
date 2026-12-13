using Linkivi.Media.Contracts;

namespace Linkivi.Media;

/// <summary>The files other modules keep with their contents (ADR 0036): imported like the others, out of the library, without a line in the journal.</summary>
internal sealed partial class MediaService : IAttachedMedia
{
    public Task<ImportedFile> AttachAsync(UploadedFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        access.DemandEdit();
        return ImportOneAsync(file, attached: true, cancellationToken);
    }
}
