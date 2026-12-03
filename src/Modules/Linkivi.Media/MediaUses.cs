using Linkivi.Media.Contracts;

namespace Linkivi.Media;

/// <summary>The playlists that use each media, by name, with the number of screens they are shown on (spec medias.md, rule 16).</summary>
internal sealed class MediaUses(MediaAccess access, IEnumerable<IMediaUsage> usages)
{
    public async Task<ILookup<Guid, MediaUser>> ReadAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var users = new List<MediaUser>();
        foreach (var usage in usages)
        {
            users.AddRange(await usage.UsersAsync(cancellationToken).ConfigureAwait(false));
        }

        return users.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase).ToLookup(u => u.MediaId);
    }
}
