using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Picked;

/// <summary>
/// The images and videos the add window takes from Immich, Google Drive and Canva (applications.md, rules 131 to 137; ADR 0048): one row per
/// file, found again when another content already shows it, and what the pages say of each.
/// </summary>
internal sealed class PickedFiles(
    PlaylistsDbContext db, PlaylistAccess access, ApplicationSettings applications, ICanvaDesigns designs, IGoogleFiles files, IImmichCopies immich,
    IMediaLibrary library, IImportRules rules, TimeProvider clock)
{
    /// <summary>The sources, in the order of the page Médias.</summary>
    public static readonly IReadOnlyList<string> Sources = [Applications.Canva, Applications.Immich, Applications.GoogleDrive];

    /// <summary>
    /// The choices of the add window, in their order, as the contents keep them: a media of the library, the copy of a file already shown
    /// elsewhere, or what stands for it. A Canva design gives every page in a slideshow (<paramref name="several"/>), otherwise
    /// <paramref name="page"/> alone (rule 133). Nothing is copied yet.
    /// </summary>
    public async Task<PickedChoice> ResolveAsync(IReadOnlyList<string> values, MediaType type, bool several, int page = 1, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        try
        {
            return await ReadAsync(values, type, several, page, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Someone chose the same file at the same moment: its row is there now.
            db.ChangeTracker.Clear();
            return await ReadAsync(values, type, several, page, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<PickedChoice> ReadAsync(IReadOnlyList<string> values, MediaType type, bool several, int page, CancellationToken cancellationToken)
    {
        var chosen = new List<Func<Guid>>();
        var missing = false;
        IReadOnlyList<GoogleFile>? drive = null;
        var wanted = values.Distinct().ToList();
        if (wanted.Count > SlideshowSettings.MaxMedia)
        {
            return new PickedChoice([], PickProblem.TooMany);
        }

        foreach (var value in wanted)
        {
            if (Guid.TryParse(value, out var media))
            {
                chosen.Add(() => media);
                continue;
            }

            if (PickedToken.Read(value) is not var (source, fileId))
            {
                continue;
            }

            if (!await applications.IsOnAsync(source, cancellationToken).ConfigureAwait(false))
            {
                return new PickedChoice([], PickProblem.Gone, source);
            }

            var video = type == MediaType.Video;
            string? name;
            var pages = 0;
            PickProblem? problem = null;
            if (source == Applications.Canva)
            {
                var found = await designs.FindAsync(fileId, cancellationToken).ConfigureAwait(false);
                problem = found.Reach switch { CanvaReach.Ready => null, CanvaReach.Down => PickProblem.Down, _ => PickProblem.Lost };
                name = found.Design is { } design && (video || design.Kind != CanvaDesignKind.Video) ? design.Title : null;
                pages = video ? 0 : Math.Clamp(found.Design?.Pages ?? 1, 1, ICanvaDesigns.MaxPages);
            }
            else if (source == Applications.Immich)
            {
                var (reach, item) = await immich.ItemAsync(fileId, cancellationToken).ConfigureAwait(false);
                problem = reach switch { ImmichReach.Ready => null, ImmichReach.Down => PickProblem.Down, _ => PickProblem.Lost };
                name = item is not null && item.Kind == ImmichItemKind.Video == video ? Path.GetFileNameWithoutExtension(item.FileName) : null;
            }
            else
            {
                drive ??= (await files.ListAsync(GoogleFileKind.Drive, cancellationToken).ConfigureAwait(false)).Files;
                name = Path.GetFileNameWithoutExtension(drive.FirstOrDefault(f => f.Id == fileId && f.Form == (video ? DriveForm.Video : DriveForm.Image))?.Name);
            }

            if ((problem ?? (name is null ? PickProblem.Gone : null)) is { } refused)
            {
                return new PickedChoice([], refused, source);
            }

            var rows = await RowsAsync(source, fileId, video, pages, name!, cancellationToken).ConfigureAwait(false);
            var taken = several || pages == 0 ? rows : [rows[Math.Clamp(page, 1, rows.Count) - 1]];
            missing |= taken.Any(r => r.MediaId is null && !r.Running);
            chosen.AddRange(taken.Select(r => (Func<Guid>)(() => r.Shown)));
        }

        if (chosen.Count > SlideshowSettings.MaxMedia)
        {
            db.ChangeTracker.Clear();
            return new PickedChoice([], PickProblem.TooMany);
        }

        if (missing && await rules.RefusedAsync(type == MediaType.Video, 0, 0, cancellationToken).ConfigureAwait(false) == ImportRefusal.StorageFull)
        {
            db.ChangeTracker.Clear();
            return new PickedChoice([], PickProblem.StorageFull);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new PickedChoice(chosen.Select(c => c()).ToList());
    }

    /// <summary>The rows of a file, one per page of a Canva design, in order; a copy deleted since then is made again.</summary>
    private async Task<List<PickedFile>> RowsAsync(string source, string fileId, bool video, int pages, string name, CancellationToken cancellationToken)
    {
        var known = await db.PickedFiles.Where(f => f.Source == source && f.FileId == fileId && f.Video == video && f.Page <= pages).ToDictionaryAsync(f => f.Page, cancellationToken)
            .ConfigureAwait(false);
        var there = await library.FindAsync(known.Values.Select(f => f.MediaId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var rows = new List<PickedFile>();
        foreach (var page in pages == 0 ? [0] : Enumerable.Range(1, pages))
        {
            if (!known.TryGetValue(page, out var row))
            {
                row = new PickedFile { Id = Guid.CreateVersion7(), Source = source, FileId = fileId, Page = page, Video = video, Name = name };
                db.PickedFiles.Add(row);
            }

            row.Name = NameOf(name, page, pages);
            if (row.MediaId is { } media && !there.ContainsKey(media))
            {
                (row.MediaId, row.SourceUpdatedAt, row.CopiedVersion, row.CopiedAt) = (null, null, null, null);
            }

            if (row.MediaId is null && !row.Running)
            {
                (row.RequestedAt, row.RequestedBy, row.Problem) = (clock.GetUtcNow(), access.AccountId, LibraryCopyProblem.None);
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>« Carte d'automne · 2 » for a page of a design that has several.</summary>
    public static string NameOf(string name, int page, int pages)
    {
        var kept = name.Length > PickedFile.NameMaxLength - 6 ? name[..(PickedFile.NameMaxLength - 6)] : name;
        return pages > 1 ? $"{kept} · {page}" : kept;
    }

    /// <summary>Where the media of some contents come from, by the id the contents keep; the media of the library are not in it.</summary>
    public async Task<IReadOnlyDictionary<Guid, PickedView>> ViewsAsync(IEnumerable<Guid> mediaIds, CancellationToken cancellationToken = default)
    {
        var wanted = mediaIds.Distinct().ToList();
        var rows = await db.PickedFiles.AsNoTracking().Where(f => wanted.Contains(f.Id) || (f.MediaId != null && wanted.Contains(f.MediaId.Value)))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var canva = rows.Where(f => f.Page > 0).Select(f => f.FileId).Distinct().ToList();
        var pages = canva.Count == 0 ? [] : await db.PickedFiles.Where(f => f.Source == Applications.Canva && f.Page > 0 && canva.Contains(f.FileId) && f.Problem != LibraryCopyProblem.Gone)
            .GroupBy(f => f.FileId).ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken).ConfigureAwait(false);
        return rows.ToDictionary(f => wanted.Contains(f.Id) ? f.Id : f.MediaId!.Value, f => new PickedView(
            f.Id, f.Source, f.FileId, f.Name, f.Video, f.Page, f.Page > 0 ? pages.GetValueOrDefault(f.FileId, 1) : 0,
            f.NextMediaId is not null ? PickedState.Converting : f.CopyId is not null ? PickedState.Copying : f.MediaId is null ? PickedState.Failed : PickedState.Ready,
            f.Problem, f.MediaId is null ? null : f.CopiedAt));
    }

    /// <summary>What a window opened before some copies were ready posts for them, with the copies that took their place since (rule 135).</summary>
    public Task<Dictionary<Guid, Guid>> ArrivedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        db.PickedFiles.Where(f => ids.Contains(f.Id) && f.MediaId != null).ToDictionaryAsync(f => f.Id, f => f.MediaId!.Value, cancellationToken);

    /// <summary>How far some copies went, in percent, for the rows that follow them; <c>Done</c> once none runs any more.</summary>
    public async Task<(bool Done, bool Converting, int Percent)> ProgressAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var rows = await db.PickedFiles.AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        var running = rows.Where(f => f.Running).ToList();
        if (running.Count == 0)
        {
            return (true, false, 100);
        }

        var media = await library.FindAsync(running.Select(f => f.NextMediaId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var exports = await designs.FindExportsAsync(CopiesOf(Applications.Canva), cancellationToken).ConfigureAwait(false);
        var kept = await immich.FindKeptAsync(CopiesOf(Applications.Immich), cancellationToken).ConfigureAwait(false);
        var parts = running.Select(f =>
            f.NextMediaId is { } next ? media.GetValueOrDefault(next)?.Progress ?? 0
            : exports.GetValueOrDefault(f.CopyId!.Value) is { PageCount: > 0 } export ? 100 * export.PagesDone / export.PageCount
            : kept.GetValueOrDefault(f.CopyId!.Value)?.Percent ?? 0);
        return (false, running.All(f => f.NextMediaId is not null), (parts.Sum() + (100 * (rows.Count - running.Count))) / rows.Count);

        IEnumerable<Guid> CopiesOf(string source) => running.Where(f => f.Source == source).Select(f => f.CopyId).OfType<Guid>();
    }
}
