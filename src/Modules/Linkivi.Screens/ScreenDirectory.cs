using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens;

/// <summary>
/// What a screen is read against: the zones of the organization and the published playlists. A
/// screen whose zone was deleted stands in the default zone (organisations.md, rule 21).
/// </summary>
internal sealed class ScreenDirectory(IOrganizationDirectory organizations, IPublishedPlaylists playlists, TimeProvider clock)
{
    public static readonly TimeSpan OnlineFor = TimeSpan.FromSeconds(90);

    public async Task<Snapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var zones = await organizations.ZonesAsync(cancellationToken).ConfigureAwait(false);
        var published = await playlists.ListAsync(cancellationToken).ConfigureAwait(false);
        return new Snapshot(zones, published, clock.GetUtcNow());
    }

    public sealed record Snapshot(IReadOnlyList<ZoneSummary> Zones, IReadOnlyList<PlaylistSummary> Playlists, DateTimeOffset Now)
    {
        public Guid ZoneOf(Screen screen) =>
            Zones.Any(z => z.Id == screen.ZoneId) ? screen.ZoneId : Zones.FirstOrDefault(z => z.IsDefault)?.Id ?? screen.ZoneId;

        public PlaylistSummary? PlaylistOf(Guid? playlistId) => Playlists.FirstOrDefault(p => p.Id == playlistId);

        /// <summary>What the device must show: the published name, playlist and format, and the playlist's published revision.</summary>
        public string RevisionOf(Screen screen) =>
            ScreenRevision.Of(screen.PublishedName, screen.PublishedPlaylistId, PlaylistOf(screen.PublishedPlaylistId)?.Revision, screen.PublishedShape);

        /// <summary>
        /// Whether « Publier » would change what the screen shows (rule 17): its name, playlist or format,
        /// or the contents of its playlist, changed since the last publication.
        /// </summary>
        public bool IsPending(Screen screen) =>
            screen.Name != screen.PublishedName || screen.PlaylistId != screen.PublishedPlaylistId
            || screen.Orientation != screen.PublishedOrientation || screen.Shape.Degrees != screen.PublishedShape.Degrees
            || PlaylistOf(screen.PlaylistId)?.ToPublish == true;

        public ScreenState StateOf(Screen screen, ScreenContact? contact) =>
            contact?.LastSeenAt is not { } seen || Now - seen >= OnlineFor ? ScreenState.Offline
            : contact.ConfirmedRevision == RevisionOf(screen) ? ScreenState.Online
            : ScreenState.Updating;
    }
}
