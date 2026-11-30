namespace Linkivi.Organizations.Contracts;

public enum InvitationState
{
    Valid,
    Expired,
    Cancelled,
    Accepted,
}

/// <summary>What the person opening an invitation link is told (spec organisations.md, rules 6 and 7).</summary>
public sealed record InvitationDetails(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    string Email,
    MemberRole Role,
    IReadOnlyList<string> ZoneNames,
    Guid InvitedBy,
    InvitationState State);

/// <summary>Invitations as the account pages see them: read one from its link, then accept it.</summary>
public interface IInvitations
{
    /// <summary>Null when the link is not one Linkivi sent (unknown id or wrong code).</summary>
    Task<InvitationDetails?> FindAsync(Guid id, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes the account a member with the invited role and zones. False when the invitation is no
    /// longer valid. An account that is already a member keeps its membership.
    /// </summary>
    Task<bool> AcceptAsync(Guid id, string code, Guid accountId, CancellationToken cancellationToken = default);
}
