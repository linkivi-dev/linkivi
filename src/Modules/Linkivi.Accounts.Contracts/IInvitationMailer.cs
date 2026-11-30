using Linkivi.Organizations.Contracts;

namespace Linkivi.Accounts.Contracts;

/// <summary>An invitation e-mail to send (spec organisations.md, rule 5).</summary>
public sealed record InvitationMail(
    string To, string OrganizationName, string InviterName, MemberRole Role, Guid InvitationId, string Code, DateTimeOffset ExpiresAt);

/// <summary>Sends invitation e-mails with a link to the account pages, where the invitation is accepted.</summary>
public interface IInvitationMailer
{
    Task SendAsync(InvitationMail mail, CancellationToken cancellationToken = default);
}
