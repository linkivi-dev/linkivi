using Linkivi.Canva.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>What « Ajouter ce design » did (applications.md, rule 88).</summary>
internal enum CanvaAddOutcome
{
    Done,
    NotFound,
    Changed,
    Unreachable,
    Gone,
    TooMany,
    TooLong,
}

/// <summary>
/// The Canva contents of a playlist's draft (applications.md, rules 88 to 90; ADR 0036): a design added starts its export in the background;
/// its pages join the content when the export is done, and the playlist then waits for « Publier ».
/// </summary>
internal sealed class CanvaEditor(
    PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, ICanvaDesigns designs, IOrganizationDirectory organizations)
    : ICanvaExportListener
{
    public async Task<(CanvaAddOutcome Outcome, CanvaReach Reach)> AddAsync(
        Guid id, uint version, string designId, int? position = null, CancellationToken cancellationToken = default)
    {
        if (!await applications.IsOnAsync(Applications.Canva, cancellationToken).ConfigureAwait(false)
            || await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return (CanvaAddOutcome.NotFound, CanvaReach.Ready);
        }

        if (playlist.Version != version)
        {
            return (CanvaAddOutcome.Changed, CanvaReach.Ready);
        }

        var seconds = Math.Clamp((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        var start = await designs.ExportAsync(designId, cancellationToken).ConfigureAwait(false);
        if (start.Reach != CanvaReach.Ready)
        {
            return (CanvaAddOutcome.Unreachable, start.Reach);
        }

        if (start.Design is not { } design)
        {
            return (CanvaAddOutcome.Gone, CanvaReach.Ready);
        }

        var settings = new CanvaSettings
        {
            ExportId = start.ExportId,
            DesignId = design.Id,
            Title = design.Title,
            IsVideo = design.Kind == CanvaDesignKind.Video,
            PageCount = design.Kind == CanvaDesignKind.Video ? 1 : design.Pages,
            Width = design.Width,
            Height = design.Height,
            SecondsPerPage = seconds,
        };
        if (Refusal(settings) is { } refused)
        {
            await designs.StartAsync(start.ExportId, keep: false, cancellationToken).ConfigureAwait(false);
            return (refused, CanvaReach.Ready);
        }

        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = id,
                Application = Applications.Canva,
                DurationSeconds = settings.TotalSeconds,
                Settings = Applications.Write(settings),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        await designs.StartAsync(start.ExportId, keep: outcome == PlaylistOutcome.Done, cancellationToken).ConfigureAwait(false);
        if (outcome != PlaylistOutcome.Done)
        {
            return (outcome == PlaylistOutcome.NotFound ? CanvaAddOutcome.NotFound : CanvaAddOutcome.Changed, CanvaReach.Ready);
        }

        return (CanvaAddOutcome.Done, CanvaReach.Ready);
    }

    /// <summary>From 1 to 100 pages, 60 minutes at most (rule 90): the design announced by Canva, before its export.</summary>
    public static CanvaAddOutcome? Refusal(CanvaSettings settings) =>
        !settings.IsVideo && settings.PageCount > CanvaSettings.MaxPages ? CanvaAddOutcome.TooMany
        : !settings.IsVideo && settings.TotalSeconds > Applications.MaxSeconds ? CanvaAddOutcome.TooLong
        : null;

    /// <summary>
    /// An export is done: its pages join every content of the company that waits for it, and their playlists wait for « Publier »; a failed
    /// export changes nothing. Saved again when a playlist changed meanwhile.
    /// </summary>
    public async Task ExportedAsync(CanvaExportView done, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(done);
        if (done.State != CanvaExportState.Done)
        {
            return;
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await JoinAsync(done, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task JoinAsync(CanvaExportView done, CancellationToken cancellationToken)
    {
        var waiting = (await db.Items.Where(i => i.Application == Applications.Canva).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadCanva(i.Application, i.Settings)!))
            .Where(x => x.Settings.ExportId == done.Id && x.Settings.ExportedAt is null)
            .ToList();
        if (waiting.Count == 0)
        {
            return;
        }

        foreach (var (item, settings) in waiting)
        {
            var changed = settings with { Pages = done.Pages, PageCount = done.PageCount, VideoSeconds = done.VideoSeconds, ExportedAt = done.ExportedAt };
            item.Settings = Applications.Write(changed);
            item.DurationSeconds = changed.TotalSeconds;
        }

        var ids = waiting.Select(x => x.Item.PlaylistId).Distinct().ToList();
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
