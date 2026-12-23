using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;

namespace Linkivi.Notifications;

internal sealed class EmailNotSetException() : Exception("No SMTP server is set: set it in Console › E-mails.");

/// <summary>Sends through the SMTP server of the configuration or of Console › E-mails (administration.md, rule 21).</summary>
internal sealed class SmtpEmailSender(EmailSettingsSource source, IEmailTransport transport) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = await source.GetAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new EmailNotSetException();
        await transport.SendAsync(settings, message, cancellationToken).ConfigureAwait(false);
    }
}
