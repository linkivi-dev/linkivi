using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The copies of the files of a Google Drive content (applications.md, rules 130 and 130 bis): once the last one is done or has failed, those done join
/// the content together, so that its list changes once and waits for « Publier »; a file whose copy failed keeps what it showed. The media
/// replaced are then deleted once nothing uses them.
/// </summary>
internal sealed class GoogleDriveJoin(PlaylistsDbContext db, PlaylistChanges changes, IGoogleFiles files, IAttachedMedia attached, TimeProvider clock) : IGoogleCopyListener
{
    public async Task CopiedAsync(GoogleCopyView done, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(done);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (await JoinAsync(done, cancellationToken).ConfigureAwait(false))
                {
                    await TidyAsync(cancellationToken).ConfigureAwait(false);
                }

                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < 5)
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>The settings once the copies done give their pictures; null while one still runs, or when none is done.</summary>
    public static GoogleDriveSettings? Joined(GoogleDriveSettings settings, IReadOnlyDictionary<Guid, GoogleCopyView> copies)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(copies);
        var awaited = settings.Files.Select(f => f.Awaited is { } copy ? copies.GetValueOrDefault(copy) : null).OfType<GoogleCopyView>().ToList();
        if (awaited.Any(c => c.State is GoogleCopyState.Waiting or GoogleCopyState.Running) || !awaited.Any(c => c.State == GoogleCopyState.Done))
        {
            return null;
        }

        return settings with
        {
            Files = settings.Files.Select(f => f.Awaited is { } id && copies.GetValueOrDefault(id) is { State: GoogleCopyState.Done } copy
                ? f with
                {
                    CopyId = copy.Id,
                    UpdateId = null,
                    Pages = copy.Slides,
                    Seconds = copy.Seconds,
                    CopiedAt = copy.CopiedAt,
                    FileUpdatedAt = copy.FileUpdatedAt,
                }
                : f).ToList(),
        };
    }

    /// <summary>
    /// Whether updates can take the place of what the content shows: over 100 pictures or 60 minutes, the version before keeps playing (rule
    /// 130 bis). A file added joins in any case, and the row says that the content stays out of the screens.
    /// </summary>
    public static bool Unfit(GoogleDriveSettings settings, GoogleDriveSettings joined)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(joined);
        return joined.TooMuch && !settings.TooMuch && settings.Files.Zip(joined.Files).All(f => f.First.CopiedAt is not null || f.Second.CopiedAt is null);
    }

    /// <summary>The copies whose media are still there: those done long ago that no content took have lost theirs.</summary>
    public static Dictionary<Guid, GoogleCopyView> Kept(IReadOnlyDictionary<Guid, GoogleCopyView> copies, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(copies);
        return copies.Where(c => c.Value is not { State: GoogleCopyState.Done, CopiedAt: { } at } || at + IGoogleFiles.KeptFor > now).ToDictionary();
    }

    private async Task<bool> JoinAsync(GoogleCopyView done, CancellationToken cancellationToken)
    {
        // The lists first: a window saved while the copies are read is then a conflict, never written over.
        await db.Playlists.Where(p => db.Items.Any(i => i.PlaylistId == p.Id && i.Application == Applications.GoogleDrive)).LoadAsync(cancellationToken).ConfigureAwait(false);
        var waiting = (await db.Items.Where(i => i.Application == Applications.GoogleDrive).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadGoogleDrive(i.Application, i.Settings)!))
            .Where(x => x.Settings.Files.Any(f => f.Awaited == done.Id)).ToList();
        if (waiting.Count == 0)
        {
            return false;
        }

        // The copy is told before its state is saved.
        var copies = Kept(await files.FindCopiesAsync(waiting.SelectMany(x => x.Settings.Files).Select(f => f.Awaited).OfType<Guid>(), cancellationToken)
            .ConfigureAwait(false), clock.GetUtcNow());
        copies[done.Id] = done;
        var ready = waiting.Select(x => (x.Item, x.Settings, Joined: Joined(x.Settings, copies))).Where(x => x.Joined is not null && !Unfit(x.Settings, x.Joined)).ToList();
        if (ready.Count == 0)
        {
            return false;
        }

        foreach (var (item, _, joined) in ready)
        {
            item.Settings = Applications.Write(joined!);
            item.DurationSeconds = joined!.TotalSeconds;
        }

        var ids = ready.Select(x => x.Item.PlaylistId).Distinct().ToList();
        foreach (var playlist in await db.Playlists.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
            var items = await db.Items.Where(i => i.PlaylistId == playlist.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            await changes.KeepMediaLinksAsync(playlist, items, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Secondary, it never fails the copy (the member who asked may have lost the right).</summary>
    private async Task TidyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await attached.ForgetUnusedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
