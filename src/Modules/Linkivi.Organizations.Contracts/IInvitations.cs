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

/// <summary>What became of accepting an invitation.</summary>
public enum InvitationAcceptance
{
    Accepted,

    /// <summary>Expired, cancelled, already accepted, or not a link Linkivi sent.</summary>
    Invalid,

    /// <summary>The account already belongs to another organization: an account has one at most (ADR 0015).</summary>
    OtherOrganization,
}

/// <summary>Invitations as the account pages see them: read one from its link, then accept it.</summary>
public interface IInvitations
{
    /// <summary>Null when the link is not one Linkivi sent (unknown id or wrong code).</summary>
    Task<InvitationDetails?> FindAsync(Guid id, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Makes the account a member with the invited role and zones. An account that is already a
    /// member of this organization keeps its membership.
    /// </summary>
    Task<InvitationAcceptance> AcceptAsync(Guid id, string code, Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The most recent valid invitation sent to this address, if any (comptes.md, rule 22): a person who signs in with a provider that
    /// vouches for the address accepts it without the link.
    /// </summary>
    Task<InvitationDetails?> PendingForAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Accepts <see cref="PendingForAsync"/> for the account, which the caller knows has this address.</summary>
    Task<InvitationAcceptance> AcceptPendingAsync(string email, Guid accountId, CancellationToken cancellationToken = default);
}
