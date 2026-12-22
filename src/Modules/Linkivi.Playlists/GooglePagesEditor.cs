using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>What « Ajouter à la liste », « Changer… » or « Mettre à jour depuis Google » did (applications.md, rules 122 to 125).</summary>
internal enum GoogleAddOutcome
{
    Done,
    NotFound,
    Changed,
    Unreachable,
    Lost,
    Gone,
    NoSlide,
    TooMany,
    TooLong,
    NoTab,

    /// <summary>Nothing changed in Google since the files were taken (Google Drive).</summary>
    UpToDate,
}

/// <summary>
/// The Google Slides and Google Docs contents of a playlist's draft (applications.md, rules 122 to 127 and 129; ADR 0043): a file added, changed or updated
/// starts its copy in the background, joined to the content by <see cref="GoogleJoin"/> when it is done; until then the slides shown stay.
/// </summary>
internal sealed class GooglePagesEditor(
    PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, IGoogleFiles files, IOrganizationDirectory organizations,
    IAttachedMedia attached)
{
    /// <summary>
    /// A file of <paramref name="application"/> joins the list, or takes the place of the one of <paramref name="contentId"/>: its settings stay, all the slides of the
    /// new one will pass, and the slides shown stay until its copy is done. For screens all in portrait, a document starts with « Une page ».
    /// </summary>
    public async Task<GoogleAddOutcome> AddAsync(
        Guid id, uint version, string application, string fileId, int? position = null, Guid? contentId = null, bool portrait = false, CancellationToken cancellationToken = default)
    {
        if (await ReadyAsync(id, version, application, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var seconds = Math.Clamp((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        return await CopyAsync(id, version, fileId, (start, file, items) =>
        {
            if (contentId is null)
            {
                return Insert(id, application, items, application == Applications.GoogleDocs
                    ? new GoogleDocsSettings
                    {
                        FileId = file.Id,
                        CopyId = start.CopyId,
                        Title = file.Name,
                        SecondsPerPage = GoogleDocsSettings.DefaultSeconds,
                        Layout = portrait ? GoogleDocsSettings.One : GoogleDocsSettings.Scroll,
                    }
                    : new GoogleSlidesSettings
                    {
                        FileId = file.Id,
                        CopyId = start.CopyId,
                        Title = file.Name,
                        PageCount = Math.Max(1, file.Shown),
                        Width = file.Width,
                        Height = file.Height,
                        SecondsPerPage = seconds,
                    }, position);
            }

            return Find(items, contentId.Value) is var (item, old) && item.Application == application
                ? Keep(item, old with
                {
                    FileId = file.Id,
                    Title = file.Name,
                    Width = file.Width,
                    Height = file.Height,
                    UpdateId = start.CopyId,
                    AllPages = true,
                    Chosen = [],
                })
                : null;
        }, touchesDraft: true, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// « Mettre à jour depuis Google » (rule 124): the settings of the window are kept, then the presentation is copied again. The draft waits
    /// for « Publier » only when a setting changed; the copy, once done, makes it wait too.
    /// </summary>
    public async Task<GoogleAddOutcome> UpdateAsync(Guid id, Guid contentId, uint version, GooglePagesSettings settings, CancellationToken cancellationToken = default)
    {
        var item = await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.Id == contentId && i.PlaylistId == id, cancellationToken).ConfigureAwait(false);
        if (item is null || Applications.ReadGooglePages(item.Application, item.Settings) is not { } saved)
        {
            return GoogleAddOutcome.NotFound;
        }

        if (await ReadyAsync(id, version, item.Application, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var changed = Applications.Write(settings with { UpdateId = null }) != Applications.Write(saved with { UpdateId = null });
        return await CopyAsync(id, version, saved.FileId, (start, _, items) =>
            Find(items, contentId) is var (kept, _) ? Keep(kept, settings with { UpdateId = start.CopyId }) : null,
            changed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The settings of the window of a content (rules 126, 127 and 129 ter).</summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid contentId, uint version, GooglePagesSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (Find(items, contentId) is not var (item, _))
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            Keep(item, settings);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>The slides no content uses any more, once a content is removed or its presentation changed.</summary>
    public Task TidyAsync(CancellationToken cancellationToken = default) => attached.ForgetUnusedAsync(cancellationToken);

    /// <summary>In how many lists each file of this application is, for the window that chooses one.</summary>
    public async Task<IReadOnlyDictionary<string, int>> UsesAsync(string application, CancellationToken cancellationToken = default) =>
        (await db.Items.AsNoTracking().Where(i => i.Application == application).Select(i => new { i.PlaylistId, i.Application, i.Settings })
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .GroupBy(i => Applications.ReadGooglePages(i.Application, i.Settings)!.FileId)
            .ToDictionary(g => g.Key, g => g.Select(i => i.PlaylistId).Distinct().Count());

    /// <summary>
    /// From 1 to 100 slides, 60 minutes at most: the presentation as Google announces it, before its copy; <paramref name="chosen"/> is how many
    /// slides pass when they are chosen one by one. The pages of a document are only counted by its copy.
    /// </summary>
    public static GoogleAddOutcome? Refusal(GoogleFile file, int seconds, int? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Kind == GoogleFileKind.Docs)
        {
            return null;
        }

        var played = Math.Min(chosen ?? file.Shown, file.Slides);
        return played == 0 ? GoogleAddOutcome.NoSlide
            : file.Slides > IGoogleFiles.MaxSlides ? GoogleAddOutcome.TooMany
            : played * seconds > Applications.MaxSeconds ? GoogleAddOutcome.TooLong
            : null;
    }

    private async Task<GoogleAddOutcome?> ReadyAsync(Guid id, uint version, string application, CancellationToken cancellationToken)
    {
        if (!await applications.IsOnAsync(application, cancellationToken).ConfigureAwait(false)
            || await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return GoogleAddOutcome.NotFound;
        }

        return playlist.Version != version ? GoogleAddOutcome.Changed : null;
    }

    /// <summary>
    /// Prepares the copy of the presentation, applies <paramref name="place"/> (the settings it gives, refused when too long) and starts the
    /// copy only once the change is saved; otherwise the copy is dropped.
    /// </summary>
    private async Task<GoogleAddOutcome> CopyAsync(
        Guid id, uint version, string fileId, Func<GoogleCopyStart, GoogleFile, List<PlaylistItem>, GooglePagesSettings?> place, bool touchesDraft,
        CancellationToken cancellationToken)
    {
        var start = await files.CopyAsync(fileId, cancellationToken).ConfigureAwait(false);
        if (start.Reach != GoogleReach.Ready)
        {
            return start.Reach == GoogleReach.Down ? GoogleAddOutcome.Unreachable : GoogleAddOutcome.Lost;
        }

        if (start.File is not { } file)
        {
            return GoogleAddOutcome.Gone;
        }

        GoogleAddOutcome? refused = null;
        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            if (place(start, file, items) is not { } settings)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            refused = Refusal(file, settings.SecondsPerPage, settings.AllPages ? null : settings.Chosen.Count);
            return Task.FromResult(refused is null ? PlaylistOutcome.Done : PlaylistOutcome.TooLong);
        }, touchesDraft, cancellationToken).ConfigureAwait(false);
        await files.StartAsync(start.CopyId, keep: outcome == PlaylistOutcome.Done, cancellationToken).ConfigureAwait(false);
        return outcome switch
        {
            PlaylistOutcome.Done => GoogleAddOutcome.Done,
            PlaylistOutcome.TooLong when refused is { } why => why,
            PlaylistOutcome.NotFound => GoogleAddOutcome.NotFound,
            _ => GoogleAddOutcome.Changed,
        };
    }

    private GooglePagesSettings Insert(Guid id, string application, List<PlaylistItem> items, GooglePagesSettings settings, int? position)
    {
        var item = new PlaylistItem { Id = Guid.CreateVersion7(), PlaylistId = id, Application = application, Settings = "" };
        db.Items.Add(item);
        items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
        return Keep(item, settings);
    }

    private static (PlaylistItem Item, GooglePagesSettings Settings)? Find(List<PlaylistItem> items, Guid contentId) =>
        items.Find(i => i.Id == contentId) is { } item && Applications.ReadGooglePages(item.Application, item.Settings) is { } settings ? (item, settings) : null;

    private static GooglePagesSettings Keep(PlaylistItem item, GooglePagesSettings settings)
    {
        item.Settings = Applications.Write(settings);
        item.DurationSeconds = settings.TotalSeconds;
        return settings;
    }
}
