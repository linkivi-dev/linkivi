namespace Linkivi.Notifications.Contracts;

/// <summary>An e-mail to one person, already written in their language.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody)
{
    /// <summary>An alert of the watch itself: left out of <see cref="IEmailPulse"/>, or an alert that fails would raise another.</summary>
    public bool IsAlert { get; init; }
}

/// <summary>Sends e-mails through the provider set in the server configuration.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
