using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The Canva, Google Slides, Google Docs and Google Drive contents, and the files of the base applications, not on the screens yet (applications.md, rules 102, 123, 129, 130 and 135): their first export or copy waits or runs.
/// A first copy asked again counts too. An update keeps the pages shown, and a failure is told in the list, so neither counts.
/// </summary>
internal sealed class PreparingContents(PlaylistsDbContext db, ICanvaDesigns designs, IGoogleFiles files) : IPreparingContents
{
    public async Task<IReadOnlyList<PreparingContent>> FindAsync(IReadOnlyCollection<Guid> playlistIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playlistIds);
        if (playlistIds.Count == 0)
        {
            return [];
        }

        string[] bases = [Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides];
        var items = await db.Items.AsNoTracking()
            .Where(i => playlistIds.Contains(i.PlaylistId) && (bases.Contains(i.Application) || i.Application == Applications.Canva || i.Application == Applications.GoogleSlides || i.Application == Applications.GoogleDocs
                || i.Application == Applications.GoogleDrive))
            .Select(i => new { i.PlaylistId, i.Application, i.Settings }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var canva = items.Select(i => (i.PlaylistId, Settings: Applications.ReadCanva(i.Application, i.Settings)!)).Where(x => x.Settings is { ExportedAt: null }).ToList();
        var google = items.Select(i => (i.PlaylistId, Settings: Applications.ReadGooglePages(i.Application, i.Settings)!)).Where(x => x.Settings is { CopiedAt: null }).ToList();
        var running = new List<(Guid PlaylistId, string Name)>();
        if (canva.Count > 0)
        {
            var exports = await designs.FindExportsAsync(canva.Select(x => x.Settings.UpdateId ?? x.Settings.ExportId), cancellationToken).ConfigureAwait(false);
            running.AddRange(canva.Where(x => exports.GetValueOrDefault(x.Settings.UpdateId ?? x.Settings.ExportId) is { State: CanvaExportState.Waiting or CanvaExportState.Running })
                .Select(x => (x.PlaylistId, x.Settings.NameShown)));
        }

        if (google.Count > 0)
        {
            var copies = await files.FindCopiesAsync(google.Select(x => x.Settings.UpdateId ?? x.Settings.CopyId), cancellationToken).ConfigureAwait(false);
            running.AddRange(google.Where(x => copies.GetValueOrDefault(x.Settings.UpdateId ?? x.Settings.CopyId) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running })
                .Select(x => (x.PlaylistId, x.Settings.NameShown)));
        }

        // A file added to a content already on the screens keeps what it shows: only a content that shows nothing yet counts.
        var drive = items.Select(i => (i.PlaylistId, Settings: Applications.ReadGoogleDrive(i.Application, i.Settings)!)).Where(x => x.Settings is { CopiedAt: null }).ToList();
        if (drive.Count > 0)
        {
            var copies = await files.FindCopiesAsync(drive.SelectMany(x => x.Settings.Files).Select(f => f.Awaited).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
            running.AddRange(drive.Where(x => x.Settings.Files.Any(f => f.Awaited is { } copy
                    && copies.GetValueOrDefault(copy) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running }))
                .Select(x => (x.PlaylistId, x.Settings.NameShown)));
        }

        // The files of the base applications not ready yet (rule 135): the rest of a slideshow plays, so its missing files are named one by one.
        var shown = items.Where(i => bases.Contains(i.Application)).SelectMany(i => Applications.MediaUsedBy(i.Application, i.Settings).Select(m => (i.PlaylistId, Media: m))).ToList();
        if (shown.Count > 0)
        {
            var waiting = await db.PickedFiles.AsNoTracking().Where(f => f.MediaId == null && (f.CopyId != null || f.NextMediaId != null))
                .ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken).ConfigureAwait(false);
            running.AddRange(shown.Where(x => waiting.ContainsKey(x.Media)).Select(x => (x.PlaylistId, waiting[x.Media])));
        }

        if (running.Count == 0)
        {
            return [];
        }

        var ids = running.Select(x => x.PlaylistId).Distinct().ToList();
        var names = await db.Playlists.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken).ConfigureAwait(false);
        return running.Select(x => new PreparingContent(x.PlaylistId, names.GetValueOrDefault(x.PlaylistId, ""), x.Name)).ToList();
    }
}
