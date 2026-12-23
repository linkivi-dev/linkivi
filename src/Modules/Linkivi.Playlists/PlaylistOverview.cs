using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>A content whose period ends soon or ended lately: <paramref name="To"/> is its last day (spec accueil.md, rule 8).</summary>
public sealed record EndingContent(Guid PlaylistId, string PlaylistName, string Name, DateOnly To);

/// <summary>
/// The first playlist created, as « Pour commencer » shows it (spec accueil.md, rule 14): its <paramref name="Contents"/>,
/// their <paramref name="Seconds"/> and the media of its first image or video, if any.
/// </summary>
public sealed record FirstPlaylist(Guid Id, string Name, int Contents, int Seconds, Guid? MediaId);

/// <summary>The playlists on the home page: how many, the first one created, and the contents that stop around <c>today</c>.</summary>
public sealed record PlaylistOverview(int Count, IReadOnlyList<EndingContent> Ending, FirstPlaylist? First = null);

/// <summary>What the home page says of the playlists.</summary>
public interface IPlaylistOverview
{
    /// <summary>How far before and after today a content's last day counts (decision 6).</summary>
    public const int Days = 7;

    /// <summary>Contents of the drafts whose last day is at most <see cref="Days"/> days from <paramref name="today"/>, either way; the earliest first.</summary>
    Task<PlaylistOverview> ReadAsync(DateOnly today, CancellationToken cancellationToken = default);
}

internal sealed class PlaylistOverviewReader(PlaylistsDbContext db, PlaylistAccess access, IMediaLibrary library) : IPlaylistOverview
{
    public async Task<PlaylistOverview> ReadAsync(DateOnly today, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var all = await db.Playlists.AsNoTracking().OrderBy(p => p.CreatedAt).Select(p => new { p.Id, p.Name })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var playlists = all.ToDictionary(p => p.Id, p => p.Name);
        var items = await db.Items.AsNoTracking().Where(i => i.Application != Applications.Composition)
            .OrderBy(i => i.PlaylistId).ThenBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
        var ending = items.Select(i => (Item: i, Period: Applications.PeriodOf(i.Application, i.Settings), Media: Applications.MediaOf(i.Application, i.Settings)))
            .Where(c => c.Period?.To is { } to && Math.Abs(to.DayNumber - today.DayNumber) <= IPlaylistOverview.Days)
            .ToList();
        var media = await library.FindAsync(ending.Select(c => c.Media).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        return new PlaylistOverview(
            playlists.Count,
            ending.Select(c => new EndingContent(
                    c.Item.PlaylistId, playlists.GetValueOrDefault(c.Item.PlaylistId) ?? "",
                    c.Period!.Value.Name ?? (c.Media is { } first ? media.GetValueOrDefault(first)?.Name : null) ?? "", c.Period.Value.To!.Value))
                .OrderBy(c => c.To).ThenBy(c => c.PlaylistName, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            all.Count == 0 ? null : await FirstAsync(all[0].Id, all[0].Name, cancellationToken).ConfigureAwait(false));
    }

    private async Task<FirstPlaylist> FirstAsync(Guid id, string name, CancellationToken cancellationToken)
    {
        var items = await db.Items.AsNoTracking().Where(i => i.PlaylistId == id).OrderBy(i => i.Position)
            .Select(i => new { i.Application, i.Settings, i.DurationSeconds }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var placeholders = await Picked.PickedFile.PlaceholdersAsync(db, cancellationToken).ConfigureAwait(false);
        var media = items.Where(i => i.Application != Applications.Composition)
            .Select(i => Applications.MediaOf(i.Application, i.Settings)).FirstOrDefault(m => m is { } shown && !placeholders.Contains(shown));
        return new FirstPlaylist(id, name, items.Count, items.Sum(i => i.DurationSeconds), media);
    }
}
