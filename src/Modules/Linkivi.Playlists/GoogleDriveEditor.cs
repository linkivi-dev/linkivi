using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The Google Drive contents of a playlist's draft (applications.md, rules 130 to 130 quater): the files added or updated are each copied in the
/// background, and join the content together through <see cref="GoogleDriveJoin"/>; until then what the content shows stays.
/// </summary>
internal sealed class GoogleDriveEditor(
    PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, IGoogleFiles files, IOrganizationDirectory organizations,
    IAttachedMedia attached, TimeProvider clock)
{
    /// <summary>The files, in order, make one content of the list, or go after those of <paramref name="contentId"/>, where they are only once.</summary>
    public async Task<GoogleAddOutcome> AddAsync(
        Guid id, uint version, IReadOnlyCollection<string> fileIds, int? position = null, Guid? contentId = null, CancellationToken cancellationToken = default)
    {
        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var wanted = fileIds.Distinct().ToList();
        if (contentId is { } changing)
        {
            if (await SavedAsync(id, changing, cancellationToken).ConfigureAwait(false) is not { } saved)
            {
                return GoogleAddOutcome.NotFound;
            }

            wanted.RemoveAll(f => saved.Files.Any(k => k.FileId == f));
            if (saved.Files.Count + wanted.Count > GoogleDriveSettings.MaxFiles)
            {
                return GoogleAddOutcome.TooMany;
            }
        }

        if (wanted.Count > GoogleDriveSettings.MaxFiles)
        {
            return GoogleAddOutcome.TooMany;
        }

        var starts = await files.CopyManyAsync(wanted, cancellationToken).ConfigureAwait(false);
        if (starts.Count == 0)
        {
            return GoogleAddOutcome.Gone;
        }

        var added = starts.Select(s => new GoogleDriveFile { FileId = s.File!.Id, Name = s.File.Name, Form = s.File.Form ?? DriveForm.Image, CopyId = s.CopyId }).ToList();
        var seconds = Math.Clamp((await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        var outcome = await changes.ApplyAsync(id, version, (_, items) =>
        {
            if (contentId is null)
            {
                var item = new PlaylistItem { Id = Guid.CreateVersion7(), PlaylistId = id, Application = Applications.GoogleDrive, Settings = "" };
                db.Items.Add(item);
                items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
                return Task.FromResult(Keep(item, new GoogleDriveSettings { Files = added, SecondsPerImage = seconds }));
            }

            return Task.FromResult(Find(items, contentId.Value) is var (kept, settings)
                ? Keep(kept, settings with { Files = [.. settings.Files, .. added] }) : PlaylistOutcome.NotFound);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        await files.StartAsync(starts.Select(s => s.CopyId).ToList(), keep: outcome == PlaylistOutcome.Done, cancellationToken).ConfigureAwait(false);
        return Outcome(outcome);
    }

    /// <summary>
    /// « Mettre à jour depuis Google » (rule 130 bis): Google is asked now which files changed; those, and the ones whose copy failed, are copied
    /// again. The settings of the window are kept in any case, and the draft waits for « Publier » only when one of them changed.
    /// </summary>
    public async Task<GoogleAddOutcome> UpdateAsync(Guid id, Guid contentId, uint version, GoogleDriveSettings settings, CancellationToken cancellationToken = default)
    {
        if (await SavedAsync(id, contentId, cancellationToken).ConfigureAwait(false) is not { } saved)
        {
            return GoogleAddOutcome.NotFound;
        }

        if (await ReadyAsync(id, version, cancellationToken).ConfigureAwait(false) is { } refused)
        {
            return refused;
        }

        var checks = await files.CheckAsync(settings.Files.Select(f => f.FileId), now: true, cancellationToken).ConfigureAwait(false);
        if (checks.Reach != GoogleReach.Ready)
        {
            return checks.Reach == GoogleReach.Down ? GoogleAddOutcome.Unreachable : GoogleAddOutcome.Lost;
        }

        var copies = await files.FindCopiesAsync(settings.Files.Select(f => f.Awaited).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var starts = await files.CopyManyAsync(settings.Files.Where(f => ToCopy(f, checks, copies)).Select(f => f.FileId).ToList(), cancellationToken).ConfigureAwait(false);
        var changed = Applications.Write(settings) != Applications.Write(saved);
        if (starts.Count == 0 && !changed)
        {
            return Current(settings, checks);
        }

        var asked = starts.ToDictionary(s => s.File!.Id);
        var outcome = await changes.ApplyAsync(id, version, (_, items) => Task.FromResult(
            Find(items, contentId) is var (item, _) ? Keep(item, settings with { Files = Asked(settings.Files, asked) }) : PlaylistOutcome.NotFound),
            touchesDraft: changed, cancellationToken).ConfigureAwait(false);
        await files.StartAsync(starts.Select(s => s.CopyId).ToList(), keep: outcome == PlaylistOutcome.Done, cancellationToken).ConfigureAwait(false);
        return outcome == PlaylistOutcome.Done && starts.Count == 0 ? Current(settings, checks) : Outcome(outcome);
    }

    /// <summary>
    /// The settings of the window of a content (rule 130 ter); refused over 100 pictures or 60 minutes. The copies done join it now when the
    /// file they were waiting for has just been removed.
    /// </summary>
    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid contentId, uint version, GoogleDriveSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, async (_, items) =>
        {
            if (Find(items, contentId) is not var (item, _))
            {
                return PlaylistOutcome.NotFound;
            }

            var copies = await files.FindCopiesAsync(settings.Files.Select(f => f.Awaited).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
            var joined = GoogleDriveJoin.Joined(settings, GoogleDriveJoin.Kept(copies, clock.GetUtcNow()));
            return Keep(item, joined is null || GoogleDriveJoin.Unfit(settings, joined) ? settings : joined);
        }, cancellationToken: cancellationToken);

    /// <summary>The media no content uses any more, once a content or one of its files is removed.</summary>
    public Task TidyAsync(CancellationToken cancellationToken = default) => attached.ForgetUnusedAsync(cancellationToken);

    /// <summary>In how many lists each file is, for the window that chooses them.</summary>
    public async Task<IReadOnlyDictionary<string, int>> UsesAsync(CancellationToken cancellationToken = default) =>
        (await db.Items.AsNoTracking().Where(i => i.Application == Applications.GoogleDrive).Select(i => new { i.PlaylistId, i.Application, i.Settings })
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(i => Applications.ReadGoogleDrive(i.Application, i.Settings)!.Files.Select(f => (f.FileId, i.PlaylistId)))
            .Distinct().GroupBy(x => x.FileId).ToDictionary(g => g.Key, g => g.Count());

    /// <summary>The files that wait for the copies just asked, with the name Google gives them now.</summary>
    public static List<GoogleDriveFile> Asked(IReadOnlyList<GoogleDriveFile> files, IReadOnlyDictionary<string, GoogleCopyStart> starts, bool auto = false) =>
        files.Select(f => starts.GetValueOrDefault(f.FileId) is { File: { } file } start
            ? f with { Name = file.Name, UpdateId = start.CopyId, AutoCopyId = auto ? start.CopyId : f.AutoCopyId } : f).ToList();

    private static bool ToCopy(GoogleDriveFile file, GoogleFileChecks checks, IReadOnlyDictionary<Guid, GoogleCopyView> copies)
    {
        if (!checks.Files.TryGetValue(file.FileId, out var check) || check.Gone)
        {
            return false;
        }

        var running = file.Awaited is { } awaited && copies.GetValueOrDefault(awaited) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running };
        return !running && (file.Awaited is not null || check.UpdatedAt > file.FileUpdatedAt);
    }

    private static GoogleAddOutcome Current(GoogleDriveSettings settings, GoogleFileChecks checks) =>
        settings.Files.All(f => checks.Files.GetValueOrDefault(f.FileId) is not { Gone: false }) ? GoogleAddOutcome.Gone : GoogleAddOutcome.UpToDate;

    private static GoogleAddOutcome Outcome(PlaylistOutcome outcome) => outcome switch
    {
        PlaylistOutcome.Done => GoogleAddOutcome.Done,
        PlaylistOutcome.NotFound => GoogleAddOutcome.NotFound,
        PlaylistOutcome.TooLong => GoogleAddOutcome.TooLong,
        _ => GoogleAddOutcome.Changed,
    };

    private async Task<GoogleAddOutcome?> ReadyAsync(Guid id, uint version, CancellationToken cancellationToken)
    {
        if (!await applications.IsOnAsync(Applications.GoogleDrive, cancellationToken).ConfigureAwait(false)
            || await db.Playlists.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken).ConfigureAwait(false) is not { } playlist)
        {
            return GoogleAddOutcome.NotFound;
        }

        return playlist.Version != version ? GoogleAddOutcome.Changed : null;
    }

    private async Task<GoogleDriveSettings?> SavedAsync(Guid id, Guid contentId, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.Id == contentId && i.PlaylistId == id, cancellationToken).ConfigureAwait(false) is { } item
            ? Applications.ReadGoogleDrive(item.Application, item.Settings) : null;

    private static (PlaylistItem Item, GoogleDriveSettings Settings)? Find(List<PlaylistItem> items, Guid contentId) =>
        items.Find(i => i.Id == contentId) is { } item && Applications.ReadGoogleDrive(item.Application, item.Settings) is { } settings ? (item, settings) : null;

    private static PlaylistOutcome Keep(PlaylistItem item, GoogleDriveSettings settings)
    {
        if (settings.TooMuch)
        {
            return PlaylistOutcome.TooLong;
        }

        item.Settings = Applications.Write(settings);
        item.DurationSeconds = settings.TotalSeconds;
        return PlaylistOutcome.Done;
    }
}
