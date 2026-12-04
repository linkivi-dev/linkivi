using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>An application of Linkivi in Réglages > Applications: whether the organization offers it, and where it is used (applications.md, rule 15).</summary>
public sealed record ApplicationUse(string Application, bool Enabled, int Contents, int Playlists);

/// <summary>
/// The applications the organization offers in its playlists (applications.md, rules 15 to 17; ADR 0019): all of them unless
/// the owner or an administrator turned one off. Turning one off never touches the contents already placed.
/// </summary>
internal sealed class ApplicationSettings(PlaylistsDbContext db, PlaylistAccess access)
{
    /// <summary>The applications installed in Linkivi, in the order of the playlists' column.</summary>
    public static readonly IReadOnlyList<string> Installed = [Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides, Applications.Composition];

    public async Task<IReadOnlyList<ApplicationUse>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        var uses = await db.Items.GroupBy(i => i.Application)
            .Select(g => new { Application = g.Key, Contents = g.Count(), Playlists = g.Select(i => i.PlaylistId).Distinct().Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Select(app =>
        {
            var use = uses.FirstOrDefault(u => u.Application == app);
            return new ApplicationUse(app, !disabled.Contains(app), use?.Contents ?? 0, use?.Playlists ?? 0);
        }).ToList();
    }

    /// <summary>The applications turned off; the others are offered (rule 16).</summary>
    public async Task<IReadOnlySet<string>> DisabledAsync(CancellationToken cancellationToken = default) =>
        (await db.DisabledApplications.Select(d => d.Application).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();

    /// <summary>The installed applications that are on, in the order of the playlists' column.</summary>
    public async Task<IReadOnlyList<string>> EnabledAsync(CancellationToken cancellationToken = default)
    {
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Where(a => !disabled.Contains(a)).ToList();
    }

    /// <summary>Turns an installed application on or off for the whole organization (rule 16); false for an unknown one.</summary>
    public async Task<bool> SetAsync(string application, bool enabled, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!Installed.Contains(application))
        {
            return false;
        }

        var row = await db.DisabledApplications.SingleOrDefaultAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false);
        if (enabled && row is not null)
        {
            db.DisabledApplications.Remove(row);
        }
        else if (!enabled && row is null)
        {
            db.DisabledApplications.Add(new DisabledApplication { Application = application });
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
