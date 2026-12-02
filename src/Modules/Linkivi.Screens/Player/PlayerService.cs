using Linkivi.Media.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Player;

/// <summary>What a paired device reads and tells, within its screen's organization (ADR 0010).</summary>
internal sealed class PlayerService(ScreensDbContext db, IPublishedPlaylists playlists, IMediaLibrary library, TimeProvider clock)
{
    public async Task<PlayerState> StateAsync(Screen screen, CancellationToken cancellationToken = default)
    {
        var playlist = await PlaylistAsync(screen, cancellationToken).ConfigureAwait(false);
        var images = playlist?.Contents
            .Where(c => c.Application is PublishedContent.Image or PublishedContent.Video && c.MediaId is not null)
            .Select(c => new PlayerImage(
                $"{PlayerEndpoints.Prefix}/media/{c.MediaId:D}", c.DurationSeconds, c.Application == PublishedContent.Video, c.Look.Fit, c.Look.Background,
                c.Look.FocusX, c.Look.FocusY, c.Look.Motion, c.Look.Start, c.Look.End, c.Look.Volume, c.Look.From, c.Look.To))
            .ToList() ?? [];
        var shape = screen.PublishedShape;
        return new PlayerState(
            screen.PublishedName, ScreenRevision.Of(screen.PublishedName, screen.PublishedPlaylistId, playlist?.Revision, shape), images,
            shape.IsPortrait ? PlayerState.Portrait : PlayerState.Landscape, shape.Degrees);
    }

    public async Task<string> RevisionAsync(Screen screen, CancellationToken cancellationToken = default) =>
        (await StateAsync(screen, cancellationToken).ConfigureAwait(false)).Revision;

    public Task HeartbeatAsync(Screen screen, PlayerHeartbeat heartbeat, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var type = Cut(heartbeat.Type);
        var version = Cut(heartbeat.Version);
        var revision = Cut(heartbeat.Revision);
        return db.Contacts.Where(c => c.ScreenId == screen.Id).ExecuteUpdateAsync(
            set => set.SetProperty(c => c.LastSeenAt, now)
                .SetProperty(c => c.PlayerType, type)
                .SetProperty(c => c.PlayerVersion, version)
                .SetProperty(c => c.ConfirmedRevision, revision),
            cancellationToken);
    }

    /// <summary>An image or a video of the playlist the screen shows, and nothing else.</summary>
    public async Task<MediaFile?> MediaAsync(Screen screen, Guid mediaId, CancellationToken cancellationToken = default)
    {
        var playlist = await PlaylistAsync(screen, cancellationToken).ConfigureAwait(false);
        return playlist?.Contents.Any(c => c.MediaId == mediaId) == true
            ? await library.OpenAsync(mediaId, cancellationToken).ConfigureAwait(false)
            : null;
    }

    private async Task<PublishedPlaylist?> PlaylistAsync(Screen screen, CancellationToken cancellationToken) =>
        screen.PublishedPlaylistId is { } id ? await playlists.FindAsync(id, cancellationToken).ConfigureAwait(false) : null;

    private static string? Cut(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(text.Trim().Length, ScreenContact.TextMaxLength)];
}
