namespace Linkivi.Screens.Contracts;

/// <summary>
/// The screens of every organization in numbers: <paramref name="Lost"/> of them went silent since a moment, at <paramref name="LostClients"/>
/// organizations.
/// </summary>
public sealed record ScreenPulse(int Total, int Online, int Lost, int LostClients);

/// <summary>For the watch of the server (administration.md, rule 34): numbers only, so the server itself may read them.</summary>
public interface IScreenPulse
{
    /// <param name="since">A screen counts as lost when its last contact is later than this and it is offline now.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    Task<ScreenPulse> ReadAsync(DateTimeOffset since, CancellationToken cancellationToken = default);
}
