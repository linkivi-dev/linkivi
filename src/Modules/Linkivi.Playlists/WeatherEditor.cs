namespace Linkivi.Playlists;

/// <summary>The Météo contents of a playlist's draft: add one, set it (applications.md, rules 71 to 74).</summary>
internal sealed class WeatherEditor(ApplicationSettings applications, PlaylistChanges changes, PlaylistsDbContext db)
{
    /// <summary>A new Météo content at <paramref name="position"/> (from 0), or at the end; nothing when the company has not installed it or turned it off.</summary>
    public async Task<PlaylistOutcome> AddAsync(Guid id, uint version, WeatherSettings settings, int seconds, int? position = null, CancellationToken cancellationToken = default)
    {
        if (!await applications.IsOnAsync(Applications.Weather, cancellationToken).ConfigureAwait(false))
        {
            return PlaylistOutcome.NotFound;
        }

        return await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.Weather,
                DurationSeconds = seconds,
                Settings = Applications.Write(settings),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid itemId, uint version, WeatherSettings settings, int seconds, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (items.Find(i => i.Id == itemId) is not { Application: Applications.Weather } item)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            item.Settings = Applications.Write(settings);
            item.DurationSeconds = seconds;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);
}
