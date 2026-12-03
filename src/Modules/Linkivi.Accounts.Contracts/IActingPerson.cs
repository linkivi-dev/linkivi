namespace Linkivi.Accounts.Contracts;

/// <summary>
/// Lets a background service act as a member, with the rights that member has now (ADR 0017): the scope's
/// <see cref="ISignedInPerson"/> and organization are filled as a session would. Never used during a request.
/// </summary>
public interface IActingPerson
{
    /// <summary>False, and nothing filled, when the account no longer exists or is no longer an active member of the organization.</summary>
    Task<bool> EnterAsync(Guid accountId, Guid organizationId, CancellationToken cancellationToken = default);
}
