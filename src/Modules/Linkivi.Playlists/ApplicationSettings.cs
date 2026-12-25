using Linkivi.Integrations.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>An application of Linkivi in Réglages > Applications: whether the organization offers it, and where it is used (applications.md, rule 15).</summary>
public sealed record ApplicationUse(string Application, bool Enabled, int Contents, int Playlists);

/// <summary>What « Installer » and « Désinstaller » did (applications.md, rules 17 ter, 61 to 63).</summary>
public enum InstallOutcome
{
    Done,

    /// <summary>Not an application to install.</summary>
    Unknown,

    /// <summary>Locked: its provider is not plugged in the console (rule 98), or the offer does not have it (rule 140).</summary>
    Locked,
}

/// <summary>
/// The applications the organization offers in its playlists (applications.md, rules 15 to 17 ter; ADR 0019 and 0031): the standard ones
/// unless the owner or an administrator turned one off, and those installed from the Store. Turning one off never touches the contents already placed.
/// </summary>
internal sealed class ApplicationSettings(PlaylistsDbContext db, PlaylistAccess access, IIntegrations integrations, IOffers offers, TimeProvider clock)
    : Linkivi.Playlists.Contracts.IInstalledApplications
{
    /// <summary>A locked application is never on: nothing connects nor adds it (rule 98).</summary>
    public async Task<bool> IsOnAsync(string application, CancellationToken cancellationToken = default) =>
        (Installed.Contains(application) || (ToInstall.Contains(application) && await IsInstalledAsync(application, cancellationToken).ConfigureAwait(false)))
        && !await db.DisabledApplications.AnyAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false)
        && !await IsLockedAsync(application, cancellationToken).ConfigureAwait(false);

    /// <summary>The applications tied to an account, with the provider of the console that unlocks them (applications.md, rule 98).</summary>
    public static readonly IReadOnlyDictionary<string, string> Providers = new Dictionary<string, string>
    {
        [Applications.Canva] = IIntegrations.Canva,
        [Applications.GoogleSlides] = IIntegrations.Google,
        [Applications.GoogleSheets] = IIntegrations.Google,
        [Applications.GoogleDocs] = IIntegrations.Google,
        [Applications.GoogleDrive] = IIntegrations.Google,
    };

    /// <summary>
    /// The applications locked: for every company when their provider is not plugged in the console with « Applications » on (rule 98), for this
    /// one when its offer does not have them (rule 140). Their line in Réglages and in the column of the playlists shows a padlock; their contents
    /// keep playing.
    /// </summary>
    public async Task<IReadOnlySet<string>> LockedAsync(CancellationToken cancellationToken = default)
    {
        var locked = new HashSet<string>();
        foreach (var (application, provider) in Providers)
        {
            if (!await integrations.IsOnAsync(provider, ProviderUse.Apps, cancellationToken).ConfigureAwait(false))
            {
                locked.Add(application);
            }
        }

        locked.UnionWith(await NeedProAsync(cancellationToken).ConfigureAwait(false));
        return locked;
    }

    public async Task<bool> IsLockedAsync(string application, CancellationToken cancellationToken = default) =>
        (Providers.TryGetValue(application, out var provider) && !await integrations.IsOnAsync(provider, ProviderUse.Apps, cancellationToken).ConfigureAwait(false))
        || (ProOnly.Contains(application) && (await NeedProAsync(cancellationToken).ConfigureAwait(false)).Contains(application));

    /// <summary>The applications that Essentiel does not have (rule 140; facturation.md, rule 27).</summary>
    public static readonly IReadOnlyList<string> ProOnly = [Applications.HtmlPage];

    /// <summary>The applications the offer of the company does not have: the Store shows them with « Pro » (rule 140).</summary>
    public async Task<IReadOnlySet<string>> NeedProAsync(CancellationToken cancellationToken = default) =>
        await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is { } offer && !offer.Plan.HasHtmlPages() ? ProOnly.ToHashSet() : new HashSet<string>();

    /// <summary>The standard applications, installed for every company (rule 17 ter), in the order of the playlists' column.</summary>
    public static readonly IReadOnlyList<string> Installed = [Applications.Image, Applications.Video, Applications.ImageSlides, Applications.VideoSlides, Applications.Composition, Applications.Rss];

    /// <summary>The applications installed and uninstalled in the Store only (rule 17 ter; ADR 0031).</summary>
    public static readonly IReadOnlyList<string> ToInstall = [Applications.Weather, Applications.Canva, Applications.GoogleSlides, Applications.GoogleSheets, Applications.GoogleDocs, Applications.GoogleDrive, Applications.Immich, Applications.HtmlPage];

    /// <summary>The standard applications, then those the organization installed.</summary>
    public async Task<IReadOnlyList<string>> AllAsync(CancellationToken cancellationToken = default)
    {
        var added = await db.InstalledApplications.Select(i => i.Application).ToListAsync(cancellationToken).ConfigureAwait(false);
        return Installed.Concat(ToInstall.Where(added.Contains)).ToList();
    }

    public async Task<IReadOnlyList<ApplicationUse>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        var uses = await db.Items.GroupBy(i => i.Application)
            .Select(g => new { Application = g.Key, Contents = g.Count(), Playlists = g.Select(i => i.PlaylistId).Distinct().Count() })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return (await AllAsync(cancellationToken).ConfigureAwait(false)).Select(app =>
        {
            var use = uses.FirstOrDefault(u => u.Application == app);
            return new ApplicationUse(app, !disabled.Contains(app), use?.Contents ?? 0, use?.Playlists ?? 0);
        }).ToList();
    }

    /// <summary>The applications turned off; the others are offered (rule 16).</summary>
    public async Task<IReadOnlySet<string>> DisabledAsync(CancellationToken cancellationToken = default) =>
        (await db.DisabledApplications.Select(d => d.Application).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet();

    /// <summary>The installed applications that are on, the standard ones then those of the Store, in the order of the playlists' column.</summary>
    public async Task<IReadOnlyList<string>> EnabledAsync(CancellationToken cancellationToken = default)
    {
        var disabled = await DisabledAsync(cancellationToken).ConfigureAwait(false);
        return (await AllAsync(cancellationToken).ConfigureAwait(false)).Where(a => !disabled.Contains(a)).ToList();
    }

    /// <summary>
    /// The applications whose contents leave the screens at « Publier » while they are off or uninstalled (applications.md, rules 57 and 63):
    /// Flux RSS turned off, Météo, Canva, Google Slides, Google Sheets, Google Docs, Google Drive, Immich and Page HTML not installed or turned off.
    /// </summary>
    public static async Task<IReadOnlySet<string>> LeavingAsync(PlaylistsDbContext db, CancellationToken cancellationToken = default)
    {
        var disabled = await db.DisabledApplications.Select(d => d.Application).ToListAsync(cancellationToken).ConfigureAwait(false);
        var added = await db.InstalledApplications.Select(i => i.Application).ToListAsync(cancellationToken).ConfigureAwait(false);
        return Leaving.Where(a => disabled.Contains(a) || (ToInstall.Contains(a) && !added.Contains(a))).ToHashSet();
    }

    /// <summary>The applications whose contents and elements leave the screens with them (rule 57, an exception to rule 17).</summary>
    public static readonly IReadOnlyList<string> Leaving = [Applications.Rss, Applications.Weather, Applications.Canva, Applications.GoogleSlides, Applications.GoogleSheets, Applications.GoogleDocs, Applications.GoogleDrive, Applications.Immich, Applications.HtmlPage];

    /// <summary>
    /// « Installer » in the Store (rules 17 ter and 61): the application is installed for the company, on at once; what it had brought to the
    /// screens before an uninstall comes back at the next « Publier ».
    /// </summary>
    public async Task<InstallOutcome> InstallAsync(string application, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!ToInstall.Contains(application))
        {
            return InstallOutcome.Unknown;
        }

        if (await IsLockedAsync(application, cancellationToken).ConfigureAwait(false))
        {
            return InstallOutcome.Locked;
        }

        if (!await IsInstalledAsync(application, cancellationToken).ConfigureAwait(false))
        {
            db.InstalledApplications.Add(new InstalledApplication { Application = application, InstalledAt = clock.GetUtcNow() });
            await WaitForPublishingAsync(application, cancellationToken).ConfigureAwait(false);
        }

        await ForgetOffAsync(application, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return InstallOutcome.Done;
    }

    /// <summary>
    /// « Désinstaller » in the Store (rule 63): the application leaves the company. What it brought to the screens leaves them at the next
    /// « Publier »; its settings there are kept for a new install.
    /// </summary>
    public async Task<InstallOutcome> UninstallAsync(string application, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if (!ToInstall.Contains(application))
        {
            return InstallOutcome.Unknown;
        }

        if (await db.InstalledApplications.SingleOrDefaultAsync(i => i.Application == application, cancellationToken).ConfigureAwait(false) is { } row)
        {
            db.InstalledApplications.Remove(row);
            await WaitForPublishingAsync(application, cancellationToken).ConfigureAwait(false);
        }

        await ForgetOffAsync(application, cancellationToken).ConfigureAwait(false);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return InstallOutcome.Done;
    }

    public Task<bool> IsInstalledAsync(string application, CancellationToken cancellationToken = default) =>
        db.InstalledApplications.AnyAsync(i => i.Application == application, cancellationToken);

    private async Task ForgetOffAsync(string application, CancellationToken cancellationToken)
    {
        if (await db.DisabledApplications.SingleOrDefaultAsync(d => d.Application == application, cancellationToken).ConfigureAwait(false) is { } off)
        {
            db.DisabledApplications.Remove(off);
        }
    }

    /// <summary>Turns an installed application on or off for the whole organization (rule 16); false for an unknown or uninstalled one.</summary>
    public async Task<bool> SetAsync(string application, bool enabled, CancellationToken cancellationToken = default)
    {
        access.DemandManage();
        if ((!Installed.Contains(application) && !(ToInstall.Contains(application) && await IsInstalledAsync(application, cancellationToken).ConfigureAwait(false)))
            || await IsLockedAsync(application, cancellationToken).ConfigureAwait(false))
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

        if (Leaving.Contains(application))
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
            .Where(c => Applications.ReadDocument(c.Document).Els.Any(e => e.Type == application)).Select(c => c.Id).ToList();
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
