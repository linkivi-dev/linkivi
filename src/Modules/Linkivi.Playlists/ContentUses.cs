using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// A list whose draft shows a Canva design or a Google file, <paramref name="Key"/>, with the number of screens that show the list (medias.md,
/// rules 18, 19 and 25).
/// </summary>
public sealed record ContentUser(string Key, Guid PlaylistId, string Name, int Screens);

/// <summary>Where what the connected accounts hold is used, for the tabs « Canva » and « Google » of the page Médias: one line per list and design or file.</summary>
internal sealed class ContentUses(PlaylistsDbContext db, IEnumerable<IPlaylistUsage> usages)
{
    public Task<ILookup<string, ContentUser>> OfCanvaAsync(CancellationToken cancellationToken = default) =>
        ReadAsync([Applications.Canva], Applications.Canva, (application, settings) => [Applications.ReadCanva(application, settings)?.DesignId], cancellationToken);

    public Task<ILookup<string, ContentUser>> OfGoogleAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(
            [.. IInstalledApplications.GoogleApplications],
            Applications.GoogleDrive,
            (application, settings) => Applications.ReadGoogleDrive(application, settings) is { } drive ? drive.Files.Select(f => (string?)f.FileId)
                : [Applications.ReadGooglePages(application, settings)?.FileId ?? Applications.ReadGoogleSheets(application, settings)?.FileId],
            cancellationToken);

    private async Task<ILookup<string, ContentUser>> ReadAsync(
        string[] applications, string source, Func<string, string, IEnumerable<string?>> keysOf, CancellationToken cancellationToken)
    {
        // The base applications show files of the sources too (applications.md, rule 131).
        var picked = await db.PickedFiles.AsNoTracking().Where(f => f.Source == source).Select(f => new { f.Id, f.MediaId, f.FileId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var files = picked.SelectMany(f => new[] { (Media: f.Id, f.FileId), (Media: f.MediaId ?? f.Id, f.FileId) }).DistinctBy(f => f.Media).ToDictionary(f => f.Media, f => f.FileId);
        string[] read = files.Count == 0 ? applications : [.. applications, Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides];
        var contents = await db.Items.AsNoTracking().Where(i => read.Contains(i.Application))
            .Join(db.Playlists, i => i.PlaylistId, p => p.Id, (i, p) => new { i.Application, i.Settings, p.Id, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        if (contents.Count == 0)
        {
            return Array.Empty<ContentUser>().ToLookup(u => u.Key);
        }

        var showings = new List<PlaylistShowing>();
        foreach (var usage in usages)
        {
            showings.AddRange(await usage.ShowingsAsync(cancellationToken).ConfigureAwait(false));
        }

        var screens = showings.GroupBy(s => s.PlaylistId).ToDictionary(g => g.Key, g => g.Select(s => s.Screen.Id).Distinct().Count());
        return contents
            .SelectMany(c => (applications.Contains(c.Application) ? keysOf(c.Application, c.Settings) : Applications.MediaUsedBy(c.Application, c.Settings).Select(m => files.GetValueOrDefault(m))).Select(key => (Key: key, c.Id, c.Name)))
            .Where(c => !string.IsNullOrEmpty(c.Key))
            .DistinctBy(c => (c.Key, c.Id))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => new ContentUser(c.Key!, c.Id, c.Name, screens.GetValueOrDefault(c.Id)))
            .ToLookup(u => u.Key);
    }
}
