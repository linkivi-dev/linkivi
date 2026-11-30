using System.Collections.Concurrent;
using Linkivi.Notifications.Contracts;
using Microsoft.Extensions.Logging;

namespace Linkivi.Notifications;

/// <summary>
/// Keeps e-mails in memory instead of sending them. Tests read them back to follow the links;
/// in local work, the log shows them.
/// </summary>
public sealed partial class FakeEmailOutbox(ILogger<FakeEmailOutbox> logger) : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> sent = new();

    public IReadOnlyCollection<EmailMessage> Sent => sent;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        sent.Enqueue(message);
        LogKept(message.To, message.Subject, message.TextBody);
        return Task.CompletedTask;
    }

    /// <summary>The last e-mail sent to this address, if any.</summary>
    public EmailMessage? LastTo(string address) =>
        sent.LastOrDefault(m => string.Equals(m.To, address, StringComparison.OrdinalIgnoreCase));

    [LoggerMessage(Level = LogLevel.Information, Message = "E-mail kept, not sent, to {To}: {Subject}\n{Body}")]
    private partial void LogKept(string to, string subject, string body);
}
