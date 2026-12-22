using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Media;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists;
using Linkivi.Screens;

namespace Linkivi.Host.Components.Home;

/// <summary>Marker for the texts of the home page (<c>Resources/Components/Home/HomeText.resx</c>).</summary>
public sealed class HomeText;

/// <summary>
/// Everything the home page shows (spec accueil.md), read at once: <paramref name="Now"/> in the company's
/// <paramref name="Zone"/>, the media of the activity lines that still exist, and the <paramref name="Recent"/> media that
/// « Pour commencer » shows.
/// </summary>
public sealed record HomeView(
    string Company, TimeZoneInfo Zone, DateTimeOffset Now, MemberRole Role, ScreenOverview Screens, PlaylistOverview Playlists, MediaOverview Media,
    IReadOnlyList<ActivityLine> Activity, IReadOnlyDictionary<Guid, MediaSummary> Thumbnails, IReadOnlyList<MediaSummary> Recent)
{
    /// <summary>The media thumbnails of the imported step (rule 14).</summary>
    public const int RecentMedia = 3;

    /// <summary>The lines of activity the home page shows (rule 13).</summary>
    public const int ActivityLines = 6;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Now, Zone).DateTime);

    /// <summary>« Pour commencer » until a screen is connected (rule 14).</summary>
    public bool Starting => Screens.Total == 0;

    /// <summary>A suspended organization is seen, not changed (facturation.md, rule 4).</summary>
    public bool ReadOnly { get; init; }

    /// <summary>The Canva account of the company is to reconnect: told to its owner and administrators (applications.md, rule 92; maquette applications-canva).</summary>
    public bool CanvaLost { get; init; }

    /// <summary>The Google account of the company is to reconnect: told to its owner and administrators (applications.md, rule 121).</summary>
    public bool GoogleLost { get; init; }

    public bool CanEdit => !ReadOnly && Role is MemberRole.Owner or MemberRole.Admin or MemberRole.Editor;

    /// <summary>Whether « À faire » has something: otherwise « Tout tourne » (rule 9).</summary>
    public bool HasTodo => Screens.Offline.Count > 0 || Screens.Pending.Count > 0 || Screens.Publications.Count > 0 || Media.Failed.Count > 0
        || Playlists.Ending.Count > 0 || CanvaLost || GoogleLost;
}

/// <summary>Reads the home page of the signed-in person, limited to their zones.</summary>
public sealed class HomeReader(
    ISignedInPerson person, IOrganizationDirectory organizations, IScreenOverview screens, IPlaylistOverview playlists, IMediaOverview media,
    IActivityJournal journal, IMediaLibrary library, ICanvaAccount canva, IGoogleAccount google, TimeProvider clock)
{
    public async Task<HomeView?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (person.Organization is not { } membership || await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false) is not { } company)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(company.TimeZone, out var found) ? found : TimeZoneInfo.Utc;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var screenOverview = await screens.ReadAsync(cancellationToken).ConfigureAwait(false);
        var playlistOverview = await playlists.ReadAsync(today, cancellationToken).ConfigureAwait(false);
        var mediaOverview = await media.ReadAsync(cancellationToken).ConfigureAwait(false);
        var activity = await journal.RecentAsync(HomeView.ActivityLines, cancellationToken).ConfigureAwait(false);
        var thumbnails = await library.FindAsync(activity.SelectMany(a => a.Media).Distinct(), cancellationToken).ConfigureAwait(false);
        var recent = screenOverview.Total == 0 && mediaOverview.Count > 0
            ? await library.ListAsync(null, HomeView.RecentMedia, cancellationToken: cancellationToken).ConfigureAwait(false)
            : [];
        return new HomeView(company.Name, zone, now, membership.Role, screenOverview, playlistOverview, mediaOverview, activity, thumbnails, recent)
        {
            ReadOnly = membership.ReadOnly,
            CanvaLost = !membership.ReadOnly && membership.Role is MemberRole.Owner or MemberRole.Admin
                && await canva.GetAsync(cancellationToken).ConfigureAwait(false) is { Lost: true },
            GoogleLost = !membership.ReadOnly && membership.Role is MemberRole.Owner or MemberRole.Admin
                && await google.GetAsync(cancellationToken).ConfigureAwait(false) is { Lost: true },
        };
    }
}
