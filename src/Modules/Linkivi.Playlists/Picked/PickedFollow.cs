using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Picked;

/// <summary>
/// « Mise à jour automatique » for the files shown by the Image, Vidéo and Diaporama contents (applications.md, rule 136): a file changed in
/// Canva or Google Drive is copied again once for every list. An Immich item never changes once copied.
/// </summary>
internal sealed class PickedFollow(
    PlaylistsDbContext db, PickedCopies copies, ApplicationSettings applications, ICanvaDesigns designs, IGoogleFiles files, TimeProvider clock) : ICanvaFollower, IGoogleFollower
{
    async Task ICanvaFollower.FollowAsync(CancellationToken cancellationToken)
    {
        var shown = await ShownAsync(Applications.Canva, cancellationToken).ConfigureAwait(false);
        if (shown.Count > 0 && await designs.CheckAsync(shown.Select(f => f.FileId).Distinct(), cancellationToken).ConfigureAwait(false) is { Reach: CanvaReach.Ready } checks)
        {
            await CopyAsync(shown, f => checks.Designs.GetValueOrDefault(f.FileId) is { Gone: false } check ? check.UpdatedAt : null, cancellationToken).ConfigureAwait(false);
        }
    }

    async Task IGoogleFollower.FollowAsync(CancellationToken cancellationToken)
    {
        if (!await applications.IsOnAsync(Applications.GoogleDrive, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var shown = await ShownAsync(Applications.GoogleDrive, cancellationToken).ConfigureAwait(false);
        if (shown.Count > 0 && await files.CheckAsync(shown.Select(f => f.FileId).Distinct(), cancellationToken: cancellationToken).ConfigureAwait(false) is { Reach: GoogleReach.Ready } checks)
        {
            await CopyAsync(shown, f => checks.Files.GetValueOrDefault(f.FileId) is { Gone: false } check ? check.UpdatedAt : null, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The files of a source the drafts show, whose copy is not already being made.</summary>
    private async Task<List<PickedFile>> ShownAsync(string source, CancellationToken cancellationToken)
    {
        var rows = await db.PickedFiles.Where(f => f.Source == source && f.CopyId == null && f.NextMediaId == null).ToListAsync(cancellationToken).ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return rows;
        }

        string[] apps = [Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides];
        var used = (await db.Items.AsNoTracking().Where(i => apps.Contains(i.Application)).Select(i => new { i.Application, i.Settings }).ToListAsync(cancellationToken).ConfigureAwait(false))
            .SelectMany(i => Applications.MediaUsedBy(i.Application, i.Settings)).ToHashSet();
        return rows.Where(f => used.Contains(f.Shown)).ToList();
    }

    /// <summary>A source that was down is asked again a while later.</summary>
    private async Task CopyAsync(List<PickedFile> shown, Func<PickedFile, DateTimeOffset?> updatedAt, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var changed = shown.Where(f => updatedAt(f) is { } updated && (f.SourceUpdatedAt is not { } copied || updated > copied)
            && (f.Problem is not (LibraryCopyProblem.Down or LibraryCopyProblem.Lost) || f.RequestedAt + GoogleFollow.RetryAfter <= now)).ToList();
        if (changed.Count > 0)
        {
            await copies.StartAsync(changed, cancellationToken).ConfigureAwait(false);
        }
    }
}
