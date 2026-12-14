using Linkivi.Canva.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>What « Ajouter ce design », « Changer de design… » or « Mettre à jour depuis Canva » did (applications.md, rules 88, 91 and 92).</summary>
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
/// The Canva contents of a playlist's draft (applications.md, rules 88 to 94; ADR 0036 and 0037): a design added, changed or updated starts
/// its export in the background, joined to the content by <see cref="CanvaJoin"/> when it is done; until then the pages shown stay.
/// </summary>
internal sealed class CanvaEditor(
    PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, ICanvaDesigns designs, IOrganizationDirectory organizations,
    IAttachedMedia attached)
{
    /// <summary>
    /// A design joins the list, or takes the place of the design of <paramref name="contentId"/>: its settings stay, all the pages of the new
    /// design will pass, and the pages shown stay until its export is done (rule 91; ADR 0037). <paramref name="animated"/> exports it as a
    /// video (rule 99).
    /// </summary>
    public async Task<(CanvaAddOutcome Outcome, CanvaReach Reach, Guid ContentId)> AddAsync(
        Guid id, uint version, string designId, int? position = null, Guid? contentId = null, bool animated = false, CancellationToken cancellationToken = default)
    {
        var placed = contentId ?? Guid.CreateVersion7();
        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return (refused, CanvaReach.Ready, placed);
        }

        var seconds = Math.Clamp((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        var (outcome, reach) = await ExportAsync(id, version, designId, animated, (start, design, items) =>
        {
            if (contentId is null)
            {
                return Insert(id, placed, items, Fresh(start, design, animated) with { SecondsPerPage = seconds }, position);
            }

            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Canva } item || Applications.ReadCanva(item.Application, item.Settings) is not { } old)
            {
                return null;
            }

            return Keep(item, old with
            {
                DesignId = design.Id,
                Title = design.Title,
                Width = design.Width,
                Height = design.Height,
                UpdateId = start.ExportId,
                Animated = ICanvaDesigns.AsVideo(design, animated),
                AllPages = true,
                Chosen = [],
            });
        }, touchesDraft: true, cancellationToken).ConfigureAwait(false);
        return (outcome, reach, placed);
    }

    /// <summary>
    /// « Mettre à jour depuis Canva » (rule 92), or « Image fixe » / « Animé » changed (rule 99): the settings of the window are kept, then
    /// the design is exported again, as images or as a video; the pages shown stay until the export is done. The draft waits for « Publier »
    /// only when a setting changed.
    /// </summary>
    public async Task<(CanvaAddOutcome Outcome, CanvaReach Reach)> UpdateAsync(
        Guid id, Guid contentId, uint version, CanvaSettings settings, CancellationToken cancellationToken = default)
    {
        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return (refused, CanvaReach.Ready);
        }

        var item = await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.Id == contentId && i.PlaylistId == id, cancellationToken).ConfigureAwait(false);
        if (item is null || Applications.ReadCanva(item.Application, item.Settings) is not { } canva)
        {
            return (CanvaAddOutcome.NotFound, CanvaReach.Ready);
        }

        var changed = Applications.Write(settings with { UpdateId = null }) != Applications.Write(canva with { UpdateId = null });
        return await ExportAsync(id, version, canva.DesignId, settings.AnimatedShown, (start, _, items) =>
            items.Find(i => i.Id == contentId) is { Application: Applications.Canva } kept
                ? Keep(kept, settings with { UpdateId = start.ExportId })
                : null,
            changed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The settings of the window of a Canva content (rules 90 and 91).</summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid contentId, uint version, CanvaSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Canva } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = settings.TotalSeconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>The pages no content uses any more, once a content is removed or its design changed (rule 93).</summary>
    public Task TidyAsync(CancellationToken cancellationToken = default) => attached.ForgetUnusedAsync(cancellationToken);

    /// <summary>From 1 to 100 pages, 60 minutes at most (rule 90): the design announced by Canva, before its export.</summary>
    public static CanvaAddOutcome? Refusal(CanvaSettings settings) =>
        !settings.IsVideo && settings.PageCount > CanvaSettings.MaxPages ? CanvaAddOutcome.TooMany
        : !settings.IsVideo && settings.TotalSeconds > Applications.MaxSeconds ? CanvaAddOutcome.TooLong
        : null;

    private async Task<CanvaAddOutcome?> ReadyAsync(Guid id, uint version, CancellationToken cancellationToken)
    {
        if (!await applications.IsOnAsync(Applications.Canva, cancellationToken).ConfigureAwait(false)
            || await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return CanvaAddOutcome.NotFound;
        }

        return playlist.Version != version ? CanvaAddOutcome.Changed : null;
    }

    /// <summary>
    /// Prepares the export of the design, applies <paramref name="place"/> (the settings it gives, refused when too long) and starts the export
    /// only once the change is saved; otherwise the export is dropped.
    /// </summary>
    private async Task<(CanvaAddOutcome, CanvaReach)> ExportAsync(
        Guid id, uint version, string designId, bool animated, Func<CanvaExportStart, CanvaDesign, List<PlaylistItem>, CanvaSettings?> place,
        bool touchesDraft, CancellationToken cancellationToken)
    {
        var start = await designs.ExportAsync(designId, animated, cancellationToken).ConfigureAwait(false);
        if (start.Reach != CanvaReach.Ready)
        {
            return (CanvaAddOutcome.Unreachable, start.Reach);
        }

        if (start.Design is not { } design)
        {
            return (CanvaAddOutcome.Gone, CanvaReach.Ready);
        }

        CanvaAddOutcome? refused = null;
        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            if (place(start, design, items) is not { } settings)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            var video = ICanvaDesigns.AsVideo(design, animated);
            refused = Refusal(settings with { Pages = [], IsVideo = video, PageCount = video ? 1 : design.Pages });
            return Task.FromResult(refused is null ? PlaylistOutcome.Done : PlaylistOutcome.TooLong);
        }, touchesDraft, cancellationToken).ConfigureAwait(false);
        await designs.StartAsync(start.ExportId, keep: outcome == PlaylistOutcome.Done, cancellationToken).ConfigureAwait(false);
        return outcome switch
        {
            PlaylistOutcome.Done => (CanvaAddOutcome.Done, CanvaReach.Ready),
            PlaylistOutcome.TooLong when refused is { } why => (why, CanvaReach.Ready),
            PlaylistOutcome.NotFound => (CanvaAddOutcome.NotFound, CanvaReach.Ready),
            _ => (CanvaAddOutcome.Changed, CanvaReach.Ready),
        };
    }

    /// <summary>A design as Canva gives it now, waiting for its pages.</summary>
    private static CanvaSettings Fresh(CanvaExportStart start, CanvaDesign design, bool animated) => new()
    {
        ExportId = start.ExportId,
        DesignId = design.Id,
        Title = design.Title,
        IsVideo = ICanvaDesigns.AsVideo(design, animated),
        Animated = ICanvaDesigns.AsVideo(design, animated),
        PageCount = ICanvaDesigns.AsVideo(design, animated) ? 1 : design.Pages,
        Width = design.Width,
        Height = design.Height,
    };

    private CanvaSettings Insert(Guid id, Guid itemId, List<PlaylistItem> items, CanvaSettings settings, int? position)
    {
        var item = new PlaylistItem
        {
            Id = itemId,
            PlaylistId = id,
            Application = Applications.Canva,
            Settings = Applications.Write(settings),
            DurationSeconds = settings.TotalSeconds,
        };
        db.Items.Add(item);
        items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
        return settings;
    }

    private static CanvaSettings Keep(PlaylistItem item, CanvaSettings settings)
    {
        item.Settings = Applications.Write(settings);
        item.DurationSeconds = settings.TotalSeconds;

        return settings;
    }
}
