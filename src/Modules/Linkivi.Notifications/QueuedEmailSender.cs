using System.Threading.Channels;
using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Notifications;

/// <summary>
/// Hands e-mails to a background sender, so that a page answers as fast whether it sent an
/// e-mail or not (nobody can tell by timing whether an address has an account). <c>Tries</c> counts the failed ones.
/// </summary>
internal sealed class EmailQueue : IEmailSender
{
    private readonly Channel<(EmailMessage Message, int Tries)> channel = Channel.CreateBounded<(EmailMessage, int)>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<(EmailMessage Message, int Tries)> Reader => channel.Reader;

    public void Again(EmailMessage message, int tries) => channel.Writer.TryWrite((message, tries));

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        channel.Writer.TryWrite((message, 0));
        return Task.CompletedTask;
    }
}

internal sealed partial class EmailQueueWorker(EmailQueue queue, SmtpEmailSender smtp, TimeProvider clock, ILogger<EmailQueueWorker> logger) : BackgroundService
{
    /// <summary>When the SMTP server cannot be reached, the e-mail leaves again after these delays (administration.md, rule 21).</summary>
    private static readonly TimeSpan[] Retries = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (message, tries) in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await smtp.SendAsync(message, stoppingToken).ConfigureAwait(false);
            }
            catch (SmtpFailedException unreachable) when (unreachable.Failure == SmtpFailure.Unreachable && tries < Retries.Length)
            {
                LogRetried(unreachable, message.Subject, Retries[tries]);
                _ = AgainAsync(message, tries, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogSendFailed(exception, message.Subject);
            }
        }
    }

    private async Task AgainAsync(EmailMessage message, int tries, CancellationToken stoppingToken)
    {
        await Task.Delay(Retries[tries], clock, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!stoppingToken.IsCancellationRequested)
        {
            queue.Again(message, tries + 1);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SMTP server cannot be reached; the e-mail « {Subject} » is tried again in {Delay}.")]
    private partial void LogRetried(Exception exception, string subject, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "An e-mail could not be sent: {Subject}")]
    private partial void LogSendFailed(Exception exception, string subject);
}
