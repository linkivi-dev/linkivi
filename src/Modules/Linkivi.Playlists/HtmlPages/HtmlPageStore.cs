using System.Text.Json;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>
/// The packages of the pages in the storage (ADR 0053): one per save, never changed, so that a screen keeps the page it was sent. A replaced
/// one goes once no published list shows it.
/// </summary>
internal sealed partial class HtmlPageStore(PlaylistsDbContext db, IStoredFiles files, TimeProvider clock, ILogger<HtmlPageStore> logger) : IHtmlDocuments
{
    private const string Extension = ".page.json";

    /// <summary>A package just replaced may still be on its way to a screen.</summary>
    private static readonly TimeSpan Settling = TimeSpan.FromMinutes(30);

    /// <summary>Writes the package; its row is saved with the next change.</summary>
    public async Task<Guid> WriteAsync(HtmlPackage package, CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();
        using var content = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(package, HtmlPackage.Json));
        await files.WriteAsync(id, Extension, content, cancellationToken).ConfigureAwait(false);
        db.HtmlPageDocuments.Add(new HtmlPageDocument { Id = id, CreatedAt = clock.GetUtcNow() });
        return id;
    }

    public async Task<Stream?> OpenAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        await db.HtmlPageDocuments.AnyAsync(d => d.Id == documentId, cancellationToken).ConfigureAwait(false)
            ? await files.OpenAsync(documentId, Extension, cancellationToken).ConfigureAwait(false)
            : null;

    public async Task<HtmlPackage?> ReadAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var stream = await OpenAsync(documentId, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        await using (stream.ConfigureAwait(false))
        {
            return await JsonSerializer.DeserializeAsync<HtmlPackage>(stream, HtmlPackage.Json, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Deletes a package whose save was refused at the last moment: it has no row.</summary>
    public Task ForgetAsync(Guid documentId, CancellationToken cancellationToken) => files.DeleteAsync(documentId, Extension, cancellationToken);

    /// <summary>
    /// Deletes the packages that neither a page nor a published list shows any more. The page is already saved: what cannot be deleted now
    /// waits for the next time, and nobody is told that the save failed.
    /// </summary>
    public async Task TidyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await DeleteOldAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            LogTidy(logger, error);
        }
    }

    private async Task DeleteOldAsync(CancellationToken cancellationToken)
    {
        var settled = clock.GetUtcNow() - Settling;
        var old = await db.HtmlPageDocuments.Where(d => d.CreatedAt < settled && !db.HtmlPages.Any(p => p.DocumentId == d.Id))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (old.Count == 0)
        {
            return;
        }

        var shown = (await db.Playlists.AsNoTracking().Where(p => p.PublishedContent != null).Select(p => p.PublishedContent).ToListAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(Applications.Deserialize).Select(i => Applications.ReadHtmlPage(i.Application, i.Settings)?.DocumentId).OfType<Guid>().ToHashSet();
        foreach (var document in old.Where(d => !shown.Contains(d.Id)))
        {
            await files.DeleteAsync(document.Id, Extension, cancellationToken).ConfigureAwait(false);
            db.HtmlPageDocuments.Remove(document);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The old packages of the pages could not be deleted; tried again at the next save.")]
    private static partial void LogTidy(ILogger logger, Exception error);
}

/// <summary>The pages count in the storage of the offer (medias.md, rule 10).</summary>
internal sealed class HtmlPageSpace(PlaylistsDbContext db) : IStoredSpace
{
    public Task<long> UsedAsync(CancellationToken cancellationToken = default) => db.HtmlPages.SumAsync(p => p.Size, cancellationToken);
}
