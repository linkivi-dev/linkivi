using System.Threading.Channels;
using Linkivi.Notifications.Contracts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Notifications;

/// <summary>
/// Hands e-mails to a background sender, so that a page answers as fast whether it sent an
/// e-mail or not (nobody can tell by timing whether an address has an account).
/// </summary>
internal sealed class EmailQueue : IEmailSender
{
    private readonly Channel<EmailMessage> channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<EmailMessage> Reader => channel.Reader;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        channel.Writer.TryWrite(message);
        return Task.CompletedTask;
    }
}

internal sealed partial class EmailQueueWorker(EmailQueue queue, SmtpEmailSender smtp, ILogger<EmailQueueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await smtp.SendAsync(message, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogSendFailed(exception, message.Subject);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An e-mail could not be sent: {Subject}")]
    private partial void LogSendFailed(Exception exception, string subject);
}
