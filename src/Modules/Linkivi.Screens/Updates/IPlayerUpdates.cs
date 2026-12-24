namespace Linkivi.Screens.Updates;

/// <summary>What the menu and the tabs of Réglages mark (ecrans.md, rule 63), and the panel of the updates on every page (rule 66).</summary>
public interface IPlayerUpdates
{
    /// <summary>The players of the person's zones that a later version waits for; 0 for a viewer, who cannot update them.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>The updates the person asked for together and has not closed.</summary>
    Task<IReadOnlyList<FollowedUpdate>> FollowedAsync(CancellationToken cancellationToken = default);
}

/// <summary>An update in the panel of who asked it.</summary>
public sealed record FollowedUpdate(Guid ScreenId, string Name, UpdateState State, int Percent, UpdateFailure? Failure, string Version);
