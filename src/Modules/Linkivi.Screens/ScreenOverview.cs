using Linkivi.Organizations.Contracts;

namespace Linkivi.Screens;

/// <summary>A screen with the zone it stands in, as the home page lists it.</summary>
public sealed record ZonedScreen(ScreenRow Screen, ZoneSummary Zone);

/// <summary>
/// The screens of the person's zones on the home page (spec accueil.md, rules 4 to 10): counted, the offline and
/// pending ones named, and the ones to watch first. <paramref name="CanPublish"/> is whether « Publier » shows.
/// </summary>
public sealed record ScreenOverview(IReadOnlyList<ZonedScreen> Screens, bool CanPublish)
{
    /// <summary>The most screens « En ce moment » shows (decision 4).</summary>
    public const int Watched = 6;

    public int Total => Screens.Count;

    /// <summary>Online, or loading the last version: the screen answers.</summary>
    public int Online => Screens.Count(s => s.Screen.State != ScreenState.Offline);

    /// <summary>The offline screens, the longest silent first, the never connected ones last.</summary>
    public IReadOnlyList<ZonedScreen> Offline => Screens.Where(s => s.Screen.State == ScreenState.Offline)
        .OrderBy(s => s.Screen.Device.LastSeenAt ?? DateTimeOffset.MaxValue).ThenBy(s => s.Screen.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    public IReadOnlyList<ScreenRow> Pending => Screens.Select(s => s.Screen).Where(s => s.IsPending).OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>« En ce moment »: the offline screens, then the pending ones, then the others by name.</summary>
    public IReadOnlyList<ScreenRow> ToWatch => Screens.Select(s => s.Screen)
        .OrderBy(s => s.State == ScreenState.Offline ? 0 : s.IsPending ? 1 : 2).ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
        .Take(Watched).ToList();
}

/// <summary>What the home page says of the screens.</summary>
public interface IScreenOverview
{
    Task<ScreenOverview> ReadAsync(CancellationToken cancellationToken = default);
}

internal sealed class ScreenOverviewReader(ScreenService screens, ScreenAccess access) : IScreenOverview
{
    public async Task<ScreenOverview> ReadAsync(CancellationToken cancellationToken = default)
    {
        var listing = await screens.ListAsync(cancellationToken).ConfigureAwait(false);
        return new ScreenOverview(
            listing.Groups.SelectMany(g => g.Screens.Select(s => new ZonedScreen(s, g.Zone))).ToList(),
            access.CanEdit && listing.HasPending);
    }
}
