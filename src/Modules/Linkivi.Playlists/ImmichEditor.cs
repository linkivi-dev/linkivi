using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>What « Ajouter l'album », « Changer d'album… » or « Mettre à jour depuis Immich » did (applications.md, rules 108, 111 and 113).</summary>
internal enum ImmichAddOutcome
{
    Done,
    NotFound,
    Changed,
    Unreachable,
    Lost,
    Gone,
    TooLong,
}

/// <summary>
/// The « Album Immich » contents of a playlist's draft (applications.md, rules 108 to 113; ADR 0039): an album added, changed or updated
/// starts its copy in the background, joined to the content by <see cref="ImmichJoin"/> when it is done; until then the items shown stay.
/// </summary>
internal sealed class ImmichEditor(
    PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, IImmichCopies copies, IOrganizationDirectory organizations,
    IAttachedMedia attached)
{
    /// <summary>
    /// An album joins the list, or takes the place of the album of <paramref name="contentId"/> (its settings stay, the unticked items go);
    /// <paramref name="count"/> null for « Tout l'album ».
    /// </summary>
    public async Task<(ImmichAddOutcome Outcome, Guid ContentId)> AddAsync(
        Guid id, uint version, string albumId, int? count, int? position = null, Guid? contentId = null, CancellationToken cancellationToken = default)
    {
        var placed = contentId ?? Guid.CreateVersion7();
        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return (refused, placed);
        }

        var asked = count is { } some ? Math.Clamp(some, 1, IImmichCopies.MaxItems) : IImmichCopies.MaxItems;
        var start = await copies.StartAsync(albumId, asked, [], cancellationToken).ConfigureAwait(false);
        if (Refused(start) is { } why)
        {
            return (why, placed);
        }

        var seconds = Math.Clamp((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            if (contentId is null)
            {
                Insert(id, placed, items, new ImmichSettings
                {
                    CopyId = start.Id!.Value,
                    AlbumId = start.Album!.Id,
                    AlbumName = start.Album.Name,
                    All = count is null,
                    Count = count ?? ImmichSettings.DefaultCount,
                    SecondsPerPhoto = seconds,
                }, position);
                return Task.FromResult(PlaylistOutcome.Done);
            }

            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Immich } item || Applications.ReadImmich(item.Application, item.Settings) is not { } old)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            Keep(item, old with
            {
                AlbumId = start.Album!.Id,
                AlbumName = start.Album.Name,
                All = count is null,
                Count = count ?? old.Count,
                UpdateId = start.Id,
                Unchecked = [],
                AlbumGone = false,
            });
            return Task.FromResult(PlaylistOutcome.Done);
        }, touchesDraft: true, cancellationToken).ConfigureAwait(false);
        return (Outcome(outcome), placed);
    }

    /// <summary>
    /// « Mettre à jour depuis Immich » (rule 113): the settings of the window are kept, then the album is copied again, the items already
    /// copied kept; the items shown stay until the copy is done.
    /// </summary>
    public async Task<ImmichAddOutcome> UpdateAsync(Guid id, Guid contentId, uint version, ImmichSettings settings, CancellationToken cancellationToken = default)
    {
        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        if (settings.TotalSeconds > Applications.MaxSeconds)
        {
            return ImmichAddOutcome.TooLong;
        }

        var start = await copies.StartAsync(settings.AlbumId, settings.Asked, Kept(settings), cancellationToken).ConfigureAwait(false);
        if (Refused(start) is { } why)
        {
            return why;
        }

        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Immich } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            Keep(item, settings with { UpdateId = start.Id, AlbumGone = false });
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        return Outcome(outcome);
    }

    /// <summary>The settings of the window of an « Album Immich » content (rules 109 and 110); refused over 60 minutes.</summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid contentId, uint version, ImmichSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Immich } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            if (settings.TotalSeconds > Applications.MaxSeconds)
            {
                return Task.FromResult(PlaylistOutcome.TooLong);
            }

            Keep(item, settings);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>The copies no content uses any more, once a content is removed or its album changed.</summary>
    public Task TidyAsync(CancellationToken cancellationToken = default) => attached.ForgetUnusedAsync(cancellationToken);

    /// <summary>The items a content has, for a copy that keeps them.</summary>
    public static IReadOnlyList<ImmichCopiedItem> Kept(ImmichSettings settings) =>
        settings.Items.Select(i => new ImmichCopiedItem(i.ItemId, i.MediaId, i.Video ? ImmichItemKind.Video : ImmichItemKind.Photo, i.Seconds, i.TakenAt)).ToList();

    private static ImmichAddOutcome? Refused(ImmichCopyStart start) =>
        start.Reach == ImmichReach.Lost ? ImmichAddOutcome.Lost
        : start.Reach != ImmichReach.Ready ? ImmichAddOutcome.Unreachable
        : start.Id is null ? ImmichAddOutcome.Gone
        : null;

    private static ImmichAddOutcome Outcome(PlaylistOutcome outcome) => outcome switch
    {
        PlaylistOutcome.Done => ImmichAddOutcome.Done,
        PlaylistOutcome.NotFound => ImmichAddOutcome.NotFound,
        _ => ImmichAddOutcome.Changed,
    };

    private async Task<ImmichAddOutcome?> ReadyAsync(Guid id, uint version, CancellationToken cancellationToken)
    {
        if (!await applications.IsOnAsync(Applications.Immich, cancellationToken).ConfigureAwait(false)
            || await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return ImmichAddOutcome.NotFound;
        }

        return playlist.Version != version ? ImmichAddOutcome.Changed : null;
    }

    private void Insert(Guid id, Guid itemId, List<PlaylistItem> items, ImmichSettings settings, int? position)
    {
        var item = new PlaylistItem
        {
            Id = itemId,
            PlaylistId = id,
            Application = Applications.Immich,
            Settings = Applications.Write(settings),
            DurationSeconds = settings.TotalSeconds,
        };
        db.Items.Add(item);
        items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
    }

    private static void Keep(PlaylistItem item, ImmichSettings settings)
    {
        item.Settings = Applications.Write(settings);
        item.DurationSeconds = settings.TotalSeconds;
    }
}
