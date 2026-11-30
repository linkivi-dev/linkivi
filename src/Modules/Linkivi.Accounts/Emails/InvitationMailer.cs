using Linkivi.Accounts.Contracts;

namespace Linkivi.Accounts.Emails;

internal sealed class InvitationMailer(AccountEmails emails, AccountLinks links) : IInvitationMailer
{
    public Task<bool> SendAsync(InvitationMail mail, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mail);
        return emails.SendInvitationAsync(mail, links.Invitation(mail.InvitationId, mail.Code), cancellationToken);
    }
}
