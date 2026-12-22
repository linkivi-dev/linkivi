using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The Canva, Google Slides and Google Docs contents not on the screens yet (applications.md, rules 102, 123 and 129): their first export or copy waits or runs.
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

        var items = await db.Items.AsNoTracking()
            .Where(i => playlistIds.Contains(i.PlaylistId) && (i.Application == Applications.Canva || i.Application == Applications.GoogleSlides || i.Application == Applications.GoogleDocs))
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

        if (running.Count == 0)
        {
            return [];
        }

        var ids = running.Select(x => x.PlaylistId).Distinct().ToList();
        var names = await db.Playlists.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken).ConfigureAwait(false);
        return running.Select(x => new PreparingContent(x.PlaylistId, names.GetValueOrDefault(x.PlaylistId, ""), x.Name)).ToList();
    }
}
