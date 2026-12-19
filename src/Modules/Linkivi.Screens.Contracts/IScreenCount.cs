namespace Linkivi.Screens.Contracts;

/// <summary>How many screens organizations have, for the subscription of each (facturation.md, rule 12). Run by the server, not for a person.</summary>
public interface IScreenCount
{
    /// <summary>The screens of each organization given; an organization without a screen is absent.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountAsync(IReadOnlyCollection<Guid> organizationIds, CancellationToken cancellationToken = default);
}
