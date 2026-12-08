using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// An application of Linkivi in Réglages > Applications: whether the organization installed it (always, for the standard ones), offers it,
/// and where it is used (applications.md, rules 15 and 17 ter).
/// </summary>
public sealed record ApplicationUse(string Application, bool Installed, bool Enabled, int Contents, int Playlists);

/// <summary>
/// The applications the organization offers in its playlists (applications.md, rules 15 to 17; ADR 0019): all of them unless
/// the owner or an administrator turned one off. Turning one off never touches the contents already placed.
/// </summary>
internal sealed class ApplicationSettings(PlaylistsDbContext db, PlaylistAccess access, IEnumerable<IApplicationGuard> guards) : IInstalledApplications
{
    public async Task<bool> IsOnAsync(string application, CancellationToken cancellationToken = default) =>
        Installed.Contains(application) && await IsInstalledAsync(application, cancellationToken).ConfigureAwait(false)
            && !await db.DisabledApplications.AnyAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false);

    /// <summary>The applications installed in Linkivi, in the order of the playlists' column, then those of the screens.</summary>
    public static readonly IReadOnlyList<string> Installed =
        [Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides, Applications.Composition, Applications.Rss, IInstalledApplications.Split];

    /// <summary>The applications of the screens, not contents: never in the playlists' column (scenes.md, rule 2).</summary>
    public static readonly IReadOnlyList<string> OfScreens = [IInstalledApplications.Split];

    /// <summary>
    /// The applications to install (applications.md, rule 17 ter; ADR 0027): absent until installed, then on or off like the others.
    /// The others are installed as standard for every company.
    /// </summary>
    public static readonly IReadOnlyList<string> OffUntilInstalled = [IInstalledApplications.Split];

    public async Task<IReadOnlyList<ApplicationUse>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        var installed = await InstalledAsync(cancellationToken).ConfigureAwait(false);
        var uses = await db.Items.GroupBy(i => i.Application)
            .Select(g => new { Application = g.Key, Contents = g.Count(), Playlists = g.Select(i => i.PlaylistId).Distinct().Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Select(app =>
        {
            var use = uses.FirstOrDefault(u => u.Application == app);
            return new ApplicationUse(app, installed.Contains(app), !disabled.Contains(app), use?.Contents ?? 0, use?.Playlists ?? 0);
        }).ToList();
    }

    /// <summary>The applications turned off, and those not installed yet; the others are offered (rule 16).</summary>
    public async Task<IReadOnlySet<string>> DisabledAsync(CancellationToken cancellationToken = default)
    {
        var off = await db.DisabledApplications.Select(d => d.Application).ToListAsync(cancellationToken).ConfigureAwait(false);
        var installed = await InstalledAsync(cancellationToken).ConfigureAwait(false);
        return off.Concat(Installed.Where(a => !installed.Contains(a))).ToHashSet();
    }

    /// <summary>The standard applications and those the organization installed.</summary>
    private async Task<IReadOnlySet<string>> InstalledAsync(CancellationToken cancellationToken)
    {
        var added = await db.InstalledApplications.Select(e => e.Application).ToListAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Where(a => !OffUntilInstalled.Contains(a) || added.Contains(a)).ToHashSet();
    }

    private async Task<bool> IsInstalledAsync(string application, CancellationToken cancellationToken) =>
        !OffUntilInstalled.Contains(application)
        || await db.InstalledApplications.AnyAsync(e => e.Application == application, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Installs an application to install, on at once, or uninstalls it (applications.md, rule 17 ter); false for a standard one, or when
    /// another module still needs it (scenes.md, rule 17). Uninstalled, it forgets whether it was off.
    /// </summary>
    public async Task<bool> InstallAsync(string application, bool install, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!OffUntilInstalled.Contains(application) || (!install && (await NeedsAsync(application, cancellationToken).ConfigureAwait(false)).Count > 0))
        {
            return false;
        }

        var row = await db.InstalledApplications.SingleOrDefaultAsync(e => e.Application == application, cancellationToken).ConfigureAwait(false);
        var off = await db.DisabledApplications.SingleOrDefaultAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false);
        if (install && row is null)
        {
            db.InstalledApplications.Add(new InstalledApplication { Application = application });
        }
        else if (!install && row is not null)
        {
            db.InstalledApplications.Remove(row);
        }

        if (off is not null)
        {
            db.DisabledApplications.Remove(off);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>The content applications that are on, in the order of the playlists' column.</summary>
    public async Task<IReadOnlyList<string>> EnabledAsync(CancellationToken cancellationToken = default)
    {
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Where(a => !disabled.Contains(a) && !OfScreens.Contains(a)).ToList();
    }

    /// <summary>What still needs the application, as other modules say (scenes.md, rule 17): turning it off is then refused.</summary>
    public async Task<IReadOnlyList<string>> NeedsAsync(string application, CancellationToken cancellationToken = default)
    {
        var needs = new List<string>();
        foreach (var guard in guards)
        {
            needs.AddRange(await guard.NeedsAsync(application, cancellationToken).ConfigureAwait(false));
        }

        return needs;
    }

    /// <summary>
    /// Turns an installed application on or off for the whole organization (rule 16); false for an unknown one, one not installed, or one
    /// another module still needs (scenes.md, rule 17).
    /// </summary>
    public async Task<bool> SetAsync(string application, bool enabled, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!Installed.Contains(application) || !await IsInstalledAsync(application, cancellationToken).ConfigureAwait(false)
            || (!enabled && (await NeedsAsync(application, cancellationToken).ConfigureAwait(false)).Count > 0))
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
        else
        {
            return true;
        }

        if (application == Applications.Rss)
        {
            await WaitForPublishingAsync(application, cancellationToken).ConfigureAwait(false);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// The playlists that hold the application, or a composition with its element, wait for « Publier », which takes its contents out or brings them back (applications.md, rule 57):
    /// an exception to rule 17, for the applications whose widget and elements disappear with them.
    /// </summary>
    private async Task WaitForPublishingAsync(string application, CancellationToken cancellationToken)
    {
        var holding = await db.Items.Where(i => i.Application == application).Select(i => i.PlaylistId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);
        var withFeeds = (await db.Library.Select(c => new { c.Id, c.Document }).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Where(c => Applications.ReadDocument(c.Document).Els.Any(e => e.Type == Compositions.CompositionTypes.Rss)).Select(c => c.Id).ToList();
        if (withFeeds.Count > 0)
        {
            var compositions = await db.Items.Where(i => i.Application == Applications.Composition).Select(i => new { i.PlaylistId, i.Application, i.Settings })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            holding.AddRange(compositions.Where(i => Applications.CompositionOf(i.Application, i.Settings) is { } id && withFeeds.Contains(id)).Select(i => i.PlaylistId));
        }

        foreach (var playlist in await db.Playlists.Where(p => holding.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            playlist.DraftRevision++;
        }
    }
}
