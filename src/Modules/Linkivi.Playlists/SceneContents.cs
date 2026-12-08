using System.Text.Json;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>The settings of a Scene content: the scene it plays (scenes.md, rule 18).</summary>
public sealed record SceneSettings(Guid SceneId);

/// <summary>
/// The scenes a playlist plays as contents, for their duration, to alternate a full screen and a split one (scenes.md, rules 18 and 19). A
/// playlist played in a part of a scene may not hold one: it would loop (rule 7 ter).
/// </summary>
internal sealed class SceneContents(
    PlaylistsDbContext db, PlaylistAccess access, PlaylistChanges changes, IOrganizationDirectory organizations, IEnumerable<ISceneCatalog> catalogs)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Write(SceneSettings settings) => JsonSerializer.Serialize(settings, Json);

    /// <summary>The scene a Scene content plays; null for another application.</summary>
    public static Guid? SceneOf(string application, string settings) =>
        application == Applications.Scene ? JsonSerializer.Deserialize<SceneSettings>(settings, Json)?.SceneId : null;

    /// <summary>Every scene of the company, by name.</summary>
    public async Task<IReadOnlyList<SceneSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var scenes = new List<SceneSummary>();
        foreach (var catalog in catalogs)
        {
            scenes.AddRange(await catalog.ListAsync(cancellationToken).ConfigureAwait(false));
        }

        return scenes;
    }

    /// <summary>
    /// The scene joins the playlist at <paramref name="at"/> (from 0; the end when null), with the company's default duration. Refused
    /// (<see cref="PlaylistOutcome.InUse"/>) while a part of a scene plays this playlist (rule 7 ter), whose name it gives.
    /// </summary>
    public async Task<(PlaylistOutcome Outcome, string? Scene)> AddAsync(Guid sceneId, Guid playlistId, int? at, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var scenes = await ListAsync(cancellationToken).ConfigureAwait(false);
        if (scenes.All(s => s.Id != sceneId))
        {
            return (PlaylistOutcome.NotFound, null);
        }

        if (scenes.FirstOrDefault(s => s.Playlists.Contains(playlistId)) is { } playing)
        {
            return (PlaylistOutcome.InUse, playing.Name);
        }

        var version = await db.Playlists.AsNoTracking().Where(p => p.Id == playlistId).Select(p => (uint?)p.Version).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (version is null)
        {
            return (PlaylistOutcome.NotFound, null);
        }

        var seconds = Math.Clamp(
            (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        var outcome = await changes.ApplyAsync(playlistId, version.Value, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.Scene,
                DurationSeconds = seconds,
                Settings = Write(new SceneSettings(sceneId)),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(at ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        return (outcome, null);
    }
}
