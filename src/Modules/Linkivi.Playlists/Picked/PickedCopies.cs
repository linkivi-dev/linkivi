using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Picked;

/// <summary>
/// The copies of the files picked in Immich, Google Drive and Canva (applications.md, rules 134 to 136; ADR 0048): started through the module of
/// their source, followed until they can play, then put in the contents that wait for them.
/// </summary>
internal sealed class PickedCopies(
    PlaylistsDbContext db, PickedDrafts drafts, ApplicationSettings applications, ICanvaDesigns designs, IGoogleFiles files, IImmichCopies immich, IMediaLibrary library, IAttachedMedia attached,
    TimeProvider clock)
{
    /// <summary>After the contents are saved: starts the copies nobody makes yet, and gives the contents those that got ready meanwhile.</summary>
    public async Task StartAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var rows = await db.PickedFiles.Where(f => ids.Contains(f.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);
        await StartAsync(rows.Where(f => f.MediaId is null && !f.Running).ToList(), cancellationToken).ConfigureAwait(false);
        await JoinAsync(ids, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>After contents are saved with files that were waiting: those whose copy got ready meanwhile take it.</summary>
    public async Task JoinAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (await db.PickedFiles.AnyAsync(f => ids.Contains(f.Id) && f.MediaId != null, cancellationToken).ConfigureAwait(false))
        {
            await RetriedAsync(() => JoinReadyAsync(ids, cancellationToken)).ConfigureAwait(false);
        }
    }

    /// <summary>« Réessayer » of a content or of a slide (rule 135); the source that is uninstalled or off, which then copies nothing, otherwise null.</summary>
    public async Task<string?> RetryAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default)
    {
        if (await db.PickedFiles.SingleOrDefaultAsync(f => f.Id == id, cancellationToken).ConfigureAwait(false) is { Running: false } row)
        {
            if (!await applications.IsOnAsync(row.Source, cancellationToken).ConfigureAwait(false))
            {
                return row.Source;
            }

            row.RequestedBy = accountId;
            await StartAsync([row], cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    /// <summary>The copies no content shows any more are deleted (rule 134).</summary>
    public Task TidyAsync(CancellationToken cancellationToken = default) => attached.ForgetUnusedAsync(cancellationToken);

    /// <summary>Asks the sources to copy these files again: one export for all the pages of a design.</summary>
    public async Task StartAsync(IReadOnlyCollection<PickedFile> rows, CancellationToken cancellationToken)
    {
        foreach (var design in rows.Where(f => f.Source == Applications.Canva).GroupBy(f => (f.FileId, f.Video)))
        {
            var pages = await db.PickedFiles.Where(f => f.Source == Applications.Canva && f.FileId == design.Key.FileId && f.Video == design.Key.Video && f.CopyId == null && f.NextMediaId == null)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            var start = await designs.ExportAsync(design.Key.FileId, design.Key.Video, cancellationToken).ConfigureAwait(false);
            var problem = start.Reach switch
            {
                CanvaReach.Down => LibraryCopyProblem.Down,
                CanvaReach.Ready => start.Design is null ? LibraryCopyProblem.Gone : LibraryCopyProblem.None,
                _ => LibraryCopyProblem.Lost,
            };
            await AskedAsync(pages, _ => problem == LibraryCopyProblem.None ? start.ExportId : null, problem, design.First().RequestedBy, cancellationToken).ConfigureAwait(false);
            if (problem == LibraryCopyProblem.None)
            {
                await designs.StartAsync(start.ExportId, keep: true, cancellationToken).ConfigureAwait(false);
            }
        }

        var drive = rows.Where(f => f.Source == Applications.GoogleDrive).ToList();
        if (drive.Count > 0)
        {
            var starts = (await files.CopyManyAsync(drive.Select(f => f.FileId).ToList(), cancellationToken).ConfigureAwait(false)).ToDictionary(s => s.File!.Id, s => s.CopyId);
            await AskedAsync(drive, f => starts.TryGetValue(f.FileId, out var id) ? id : null, LibraryCopyProblem.Gone, null, cancellationToken).ConfigureAwait(false);
            await files.StartAsync(starts.Values, keep: true, cancellationToken).ConfigureAwait(false);
        }

        var items = rows.Where(f => f.Source == Applications.Immich).ToList();
        if (items.Count > 0)
        {
            var start = await immich.KeepAsync(items.Select(f => new ImmichKeepItem(f.FileId, f.Name, f.Video)).ToList(), cancellationToken).ConfigureAwait(false);
            var problem = start.Reach switch { ImmichReach.Ready => LibraryCopyProblem.Gone, ImmichReach.Down => LibraryCopyProblem.Down, _ => LibraryCopyProblem.Lost };
            await AskedAsync(items, f => start.Copies.TryGetValue(f.FileId, out var id) ? id : null, problem, null, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The rows wait for their copy, or say why there is none.</summary>
    private async Task AskedAsync(
        IEnumerable<PickedFile> rows, Func<PickedFile, Guid?> copyOf, LibraryCopyProblem otherwise, Guid? requestedBy, CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            row.CopyId = copyOf(row);
            row.Problem = row.CopyId is null ? otherwise : LibraryCopyProblem.None;
            row.RequestedAt = clock.GetUtcNow();
            row.RequestedBy = requestedBy ?? row.RequestedBy;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads how the awaited copies went; those that can play take their place in the drafts, whose lists then wait for « Publier ».</summary>
    public async Task SettleAsync(CancellationToken cancellationToken = default)
    {
        if (!await RetriedAsync(() => SettleOnceAsync(cancellationToken)).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            await attached.ForgetUnusedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
            // The member who asked lost the right to: the next copy tidies.
        }
    }

    /// <summary>Someone changed one of the lists at the same moment: read again, so that nothing they saved is lost.</summary>
    private async Task<bool> RetriedAsync(Func<Task<bool>> run)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            try
            {
                return await run().ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
            }
        }
    }

    private async Task<bool> SettleOnceAsync(CancellationToken cancellationToken)
    {
        var rows = await db.PickedFiles.Where(f => f.CopyId != null || f.NextMediaId != null).ToListAsync(cancellationToken).ConfigureAwait(false);
        var change = new PickedChange();
        await ReadCanvaAsync(rows, change, cancellationToken).ConfigureAwait(false);
        await ReadGoogleAsync(rows, cancellationToken).ConfigureAwait(false);
        await ReadImmichAsync(rows, cancellationToken).ConfigureAwait(false);

        var arrived = rows.Where(f => f.NextMediaId is not null).ToList();
        var media = await library.FindAsync(arrived.Select(f => f.NextMediaId!.Value), cancellationToken).ConfigureAwait(false);
        foreach (var row in arrived)
        {
            if (media.GetValueOrDefault(row.NextMediaId!.Value) is not { Failed: false } found)
            {
                (row.NextMediaId, row.Problem) = (null, LibraryCopyProblem.Refused);
            }
            else if (found.Ready)
            {
                var played = (found.Id, row.Video ? Applications.LengthOf(found.Duration) : 0);
                change.Replaced[row.Shown] = played;
                change.Replaced[row.Id] = played;
                change.Waited.Add(row.Id);
                row.CopiedVersion = row.SourceUpdatedAt;
                (row.MediaId, row.NextMediaId, row.CopiedAt, row.Problem) = (found.Id, null, clock.GetUtcNow(), LibraryCopyProblem.None);
            }
        }

        if (!db.ChangeTracker.HasChanges())
        {
            return false;
        }

        await drafts.ApplyAsync(change, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The contents saved with a file whose copy got ready while they were being saved.</summary>
    private async Task<bool> JoinReadyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        var rows = await db.PickedFiles.Where(f => ids.Contains(f.Id) && f.MediaId != null).ToListAsync(cancellationToken).ConfigureAwait(false);
        var media = await library.FindAsync(rows.Select(f => f.MediaId!.Value), cancellationToken).ConfigureAwait(false);
        var change = new PickedChange();
        foreach (var row in rows.Where(f => media.ContainsKey(f.MediaId!.Value)))
        {
            change.Waited.Add(row.Id);
            change.Replaced[row.Id] = (row.MediaId!.Value, row.Video ? Applications.LengthOf(media[row.MediaId.Value].Duration) : 0);
        }

        await drafts.ApplyAsync(change, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// An export gives its pages in order (rule 136): each to its row, a page added in Canva to a row of its own that joins the slideshows after
    /// the others, a page deleted leaves them. A design that did not change keeps the pages already there.
    /// </summary>
    private async Task ReadCanvaAsync(List<PickedFile> rows, PickedChange change, CancellationToken cancellationToken)
    {
        var waiting = rows.Where(f => f.Source == Applications.Canva && f.CopyId is not null).GroupBy(f => f.CopyId!.Value).ToList();
        var exports = await designs.FindExportsAsync(waiting.Select(g => g.Key), cancellationToken).ConfigureAwait(false);
        var there = await library.FindAsync(waiting.SelectMany(g => g).Select(f => f.MediaId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        foreach (var design in waiting)
        {
            if (exports.GetValueOrDefault(design.Key) is not { } export || export is { State: CanvaExportState.Failed } or { State: CanvaExportState.Done, Pages.Count: 0 })
            {
                var problem = exports.GetValueOrDefault(design.Key)?.Problem ?? CanvaExportProblem.Refused;
                Failed(design, Enum.Parse<LibraryCopyProblem>((problem == CanvaExportProblem.None ? CanvaExportProblem.Refused : problem).ToString()), exports.GetValueOrDefault(design.Key)?.DesignUpdatedAt);
                continue;
            }

            if (export.State != CanvaExportState.Done)
            {
                continue;
            }

            var back = new List<Guid>();
            foreach (var row in design.OrderBy(f => f.Page))
            {
                row.CopyId = null;
                var same = row.MediaId is { } media && there.ContainsKey(media) && row.CopiedVersion is not null && row.CopiedVersion == export.DesignUpdatedAt;
                row.SourceUpdatedAt = export.DesignUpdatedAt ?? row.RequestedAt;
                if (Math.Max(row.Page, 1) > export.Pages.Count)
                {
                    row.Problem = LibraryCopyProblem.Gone;
                    row.Left = true;
                    change.Removed.Add(row.Shown);
                }
                else if (row.Left)
                {
                    var page = export.Pages[row.Page - 1];
                    change.Replaced[row.Shown] = (page, 0);
                    change.Replaced[row.Id] = (page, 0);
                    (row.MediaId, row.CopiedAt, row.CopiedVersion, row.Left) = (page, clock.GetUtcNow(), row.SourceUpdatedAt, false);
                    back.Add(page);
                }
                else if (!same)
                {
                    row.NextMediaId = export.Pages[Math.Max(row.Page, 1) - 1];
                }
            }

            if (!design.First().Video)
            {
                await AddPagesAsync(design.First(), export, back, change, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task AddPagesAsync(PickedFile first, CanvaExportView export, List<Guid> back, PickedChange change, CancellationToken cancellationToken)
    {
        var known = await db.PickedFiles.Where(f => f.Source == Applications.Canva && !f.Video && f.FileId == first.FileId).ToListAsync(cancellationToken).ConfigureAwait(false);
        var last = known.Max(f => f.Page);
        var name = last > 1 && first.Name.LastIndexOf(" · ", StringComparison.Ordinal) is > 0 and var cut ? first.Name[..cut] : first.Name;
        var added = back;
        for (var page = last + 1; page <= export.Pages.Count; page++)
        {
            db.PickedFiles.Add(new PickedFile
            {
                Id = Guid.CreateVersion7(),
                Source = Applications.Canva,
                FileId = first.FileId,
                Page = page,
                Name = PickedFiles.NameOf(name, page, export.Pages.Count),
                MediaId = export.Pages[page - 1],
                CopiedAt = clock.GetUtcNow(),
                SourceUpdatedAt = first.SourceUpdatedAt,
                CopiedVersion = first.SourceUpdatedAt,
                RequestedAt = first.RequestedAt,
                RequestedBy = first.RequestedBy,
            });
            added.Add(export.Pages[page - 1]);
        }

        if (added.Count > 0)
        {
            change.Added.Add((known.SelectMany(f => new[] { f.Id, f.MediaId, f.NextMediaId }).OfType<Guid>().ToHashSet(), added));
        }
    }

    private async Task ReadGoogleAsync(List<PickedFile> rows, CancellationToken cancellationToken)
    {
        var waiting = rows.Where(f => f.Source == Applications.GoogleDrive && f.CopyId is not null).ToList();
        var copies = await files.FindCopiesAsync(waiting.Select(f => f.CopyId!.Value), cancellationToken).ConfigureAwait(false);
        foreach (var row in waiting)
        {
            var copy = copies.GetValueOrDefault(row.CopyId!.Value);
            if (copy is { State: GoogleCopyState.Done, Slides: [var media, ..] })
            {
                (row.CopyId, row.NextMediaId, row.SourceUpdatedAt) = (null, media, copy.FileUpdatedAt ?? row.RequestedAt);
            }
            else if (copy is null or { State: GoogleCopyState.Failed or GoogleCopyState.Done })
            {
                Failed([row], copy is null or { Problem: GoogleCopyProblem.None } ? LibraryCopyProblem.Refused : Enum.Parse<LibraryCopyProblem>(copy.Problem.ToString()), copy?.FileUpdatedAt);
            }
        }
    }

    private async Task ReadImmichAsync(List<PickedFile> rows, CancellationToken cancellationToken)
    {
        var waiting = rows.Where(f => f.Source == Applications.Immich && f.CopyId is not null).ToList();
        var copies = await immich.FindKeptAsync(waiting.Select(f => f.CopyId!.Value), cancellationToken).ConfigureAwait(false);
        foreach (var row in waiting)
        {
            var copy = copies.GetValueOrDefault(row.CopyId!.Value);
            if (copy is { State: ImmichCopyState.Done, MediaId: { } media })
            {
                (row.CopyId, row.NextMediaId) = (null, media);
            }
            else if (copy is null or { State: ImmichCopyState.Failed or ImmichCopyState.Done })
            {
                Failed([row], copy is null or { Problem: LibraryCopyProblem.None } ? LibraryCopyProblem.Refused : copy.Problem, null);
            }
        }
    }

    /// <summary>What was copied before keeps playing; the version refused is noted, so that only a later one is tried again, unless the source was down.</summary>
    private static void Failed(IEnumerable<PickedFile> rows, LibraryCopyProblem problem, DateTimeOffset? version)
    {
        foreach (var row in rows)
        {
            row.CopyId = null;
            row.Problem = problem;
            if (problem is not (LibraryCopyProblem.Down or LibraryCopyProblem.Lost))
            {
                row.SourceUpdatedAt = version ?? row.RequestedAt;
            }
        }
    }
}
