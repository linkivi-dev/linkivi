using System.Text.RegularExpressions;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Compositions;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.HtmlPages;

/// <summary>A page of the library: its last change and the lists that use it (applications.md, rule 144).</summary>
public sealed record HtmlPageCard(Guid Id, string Name, Guid DocumentId, uint Version, DateTimeOffset UpdatedAt, IReadOnlyList<PlaylistRef> Lists);

internal enum HtmlPageOutcome
{
    Done,
    NotFound,

    /// <summary>Someone saved it meanwhile.</summary>
    Changed,
    NameMissing,

    /// <summary>A code, a file or a path that cannot be a page's.</summary>
    Unreadable,

    /// <summary>Over 20 MB, or too many files.</summary>
    TooHeavy,

    /// <summary>No room left in the storage of the offer.</summary>
    StorageFull,
}

internal sealed record HtmlPageSaved(HtmlPageOutcome Outcome, Guid? Id = null, uint Version = 0, long Size = 0);

/// <summary>
/// The web pages of the company (applications.md, rules 139 to 150; ADR 0053): list, save, duplicate, delete. A change raises the draft of every
/// list that shows the page. Nothing is written while the application is off, or when the offer does not have it.
/// </summary>
internal sealed partial class HtmlPageLibrary(
    PlaylistsDbContext db, HtmlPageStore store, PlaylistChanges changes, PlaylistAccess access, ApplicationSettings applications, IImportRules rules, TimeProvider clock)
{
    public async Task<IReadOnlyList<HtmlPageCard>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var uses = await HtmlPageUses.ListAsync(db, cancellationToken).ConfigureAwait(false);
        return (await db.HtmlPages.AsNoTracking().OrderByDescending(p => p.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(p => new HtmlPageCard(p.Id, p.Name, p.DocumentId, p.Version, p.UpdatedAt, uses.GetValueOrDefault(p.Id) ?? [])).ToList();
    }

    /// <summary>The page and what it is made of; null when it is gone.</summary>
    public async Task<(HtmlPageCard Card, HtmlPackage Package)?> ReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        return await db.HtmlPages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is { } page
            && await store.ReadAsync(page.DocumentId, cancellationToken).ConfigureAwait(false) is { } package
            ? (new HtmlPageCard(page.Id, page.Name, page.DocumentId, page.Version, page.UpdatedAt, []), package)
            : null;
    }

    /// <summary>Saves the name and the code of a page, or of a new one when <paramref name="id"/> is null; refused when it changed since <paramref name="version"/>.</summary>
    public async Task<HtmlPageSaved> SaveAsync(Guid? id, uint version, string? name, HtmlPackage? sent, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (!await applications.IsOnAsync(Applications.HtmlPage, cancellationToken).ConfigureAwait(false))
        {
            return new(HtmlPageOutcome.NotFound);
        }

        if (name?.Trim() is not { Length: > 0 and <= HtmlPage.NameMaxLength } trimmed)
        {
            return new(HtmlPageOutcome.NameMissing);
        }

        var page = id is null ? null : await db.HtmlPages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false);
        if (id is not null && page?.Version != version)
        {
            return new(page is null ? HtmlPageOutcome.NotFound : HtmlPageOutcome.Changed);
        }

        var saved = page is null ? null : await store.ReadAsync(page.DocumentId, cancellationToken).ConfigureAwait(false);
        var (outcome, package, size) = Check(sent, saved);
        if (outcome != HtmlPageOutcome.Done)
        {
            return new(outcome, Size: size);
        }

        var more = size - (page?.Size ?? 0);
        if (more > 0 && await rules.RefusedAsync(video: false, more, 0, cancellationToken).ConfigureAwait(false) is not null)
        {
            return new(HtmlPageOutcome.StorageFull, Size: size);
        }

        var now = clock.GetUtcNow();
        var document = await store.WriteAsync(package!, cancellationToken).ConfigureAwait(false);
        if (page is null)
        {
            page = new HtmlPage { Id = Guid.CreateVersion7(), Name = trimmed, CreatedAt = now, CreatedBy = access.AccountId };
            db.HtmlPages.Add(page);
        }
        else
        {
            await TouchAsync(page.Id, now, cancellationToken).ConfigureAwait(false);
        }

        page.Name = trimmed;
        page.DocumentId = document;
        page.Size = size;
        page.UpdatedAt = now;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            await store.ForgetAsync(document, cancellationToken).ConfigureAwait(false);
            return new(HtmlPageOutcome.Changed);
        }

        await store.TidyAsync(cancellationToken).ConfigureAwait(false);
        return new(HtmlPageOutcome.Done, page.Id, page.Version, size);
    }

    /// <summary>« Dupliquer »: « Copie de … », in no list.</summary>
    public async Task<HtmlPageSaved> DuplicateAsync(Guid id, Func<string, string> copyOf, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await ReadAsync(id, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return new(HtmlPageOutcome.NotFound);
        }

        var copy = copyOf(found.Card.Name);
        return await SaveAsync(null, 0, copy.Length > HtmlPage.NameMaxLength ? copy[..HtmlPage.NameMaxLength] : copy, found.Package, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>« Supprimer »: taken out of the lists that show it, which wait for « Publier ».</summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.HtmlPages.SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } page)
        {
            return false;
        }

        await changes.TakeOutAsync(Applications.HtmlPage, i => Applications.ReadHtmlPage(i.Application, i.Settings)?.PageId == id, cancellationToken).ConfigureAwait(false);
        db.HtmlPages.Remove(page);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await store.TidyAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task TouchAsync(Guid page, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lists = ((await HtmlPageUses.ListAsync(db, cancellationToken).ConfigureAwait(false)).GetValueOrDefault(page) ?? []).Select(l => l.Id).ToList();
        foreach (var playlist in await db.Playlists.Where(p => lists.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
            playlist.UpdatedAt = now;
        }
    }

    /// <summary>
    /// The package as kept: nothing the browser says of a file is believed but its bytes; a file sent without them is the one of the page as
    /// <paramref name="saved"/>. The size counts the code and the bytes of the files.
    /// </summary>
    internal static (HtmlPageOutcome Outcome, HtmlPackage? Package, long Size) Check(HtmlPackage? sent, HtmlPackage? saved)
    {
        if (sent is not { Html: not null, Css: not null, Js: not null })
        {
            return (HtmlPageOutcome.Unreadable, null, 0);
        }

        long size = sent.CodeBytes;
        var files = new Dictionary<string, HtmlFile>(StringComparer.Ordinal);
        foreach (var (name, file) in sent.Files ?? new Dictionary<string, HtmlFile>())
        {
            var data = file?.Data ?? saved?.Files.GetValueOrDefault(name)?.Data;
            if (HtmlFiles.PathOf(name) is not { } path || HtmlFiles.TypeOf(path) is not { } type || data is null || !Base64().IsMatch(data) || data.Length % 4 != 0)
            {
                return (HtmlPageOutcome.Unreadable, null, size);
            }

            files[path] = new HtmlFile(type, data);
            size += (data.Length / 4 * 3) - (data.EndsWith("==", StringComparison.Ordinal) ? 2 : data.EndsWith('=') ? 1 : 0);
        }

        return size > HtmlPackage.MaxBytes || sent.CodeBytes > HtmlPackage.MaxCode || files.Count > HtmlPackage.MaxFiles
            ? (HtmlPageOutcome.TooHeavy, null, size)
            : (HtmlPageOutcome.Done, new HtmlPackage(sent.Html, sent.Css, sent.Js, files) { Still = sent.Still is { Length: <= HtmlPackage.MaxStill } still ? still : null }, size);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9+/]*={0,2}\z", RegexOptions.NonBacktracking)]
    private static partial Regex Base64();
}
