namespace Linkivi.Screens.Contracts;

/// <summary>A screen of a client, as the platform's console lists it (administration.md, rule 1). Device is « browser », « android », « androidtv », « windows » or « raspberry », null before the first contact.</summary>
public sealed record CensusScreen(Guid Id, Guid OrganizationId, string Name, Guid ZoneId, string? Device, DateTimeOffset PairedAt, bool Offline);

/// <summary>The screens of every organization, for the Linkivi team only (it reads across organizations): anyone else is refused.</summary>
public interface IScreenCensus
{
    /// <summary>How long a screen may stay silent before it counts as offline: longer than a sleeping screen's sign of life.</summary>
    static readonly TimeSpan OfflineAfter = TimeSpan.FromMinutes(6);

    /// <summary>The screens of the organizations given, or of all of them when null.</summary>
    Task<IReadOnlyList<CensusScreen>> ListAsync(Guid? organizationId = null, CancellationToken cancellationToken = default);
}
