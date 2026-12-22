namespace Linkivi.Media.Contracts;

/// <summary>The storage the current organization uses (medias.md, rule 10).</summary>
public interface IMediaSpace
{
    /// <summary>Every stored file, the originals kept and the files of the contents included; a video being converted counts for what was sent.</summary>
    Task<long> UsedAsync(CancellationToken cancellationToken = default);
}
