using System.Threading.Channels;
using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Linkivi.Notifications;

/// <summary>An e-mail on its way; <paramref name="Tries"/> counts the failed ones.</summary>
internal sealed record QueuedEmail(Guid Id, EmailMessage Message, int Tries);

/// <summary>
/// Hands e-mails to a background sender, so that a page answers as fast whether it sent an
/// e-mail or not (nobody can tell by timing whether an address has an account).
/// </summary>
internal sealed class EmailQueue : IEmailSender
{
    private readonly Channel<QueuedEmail> channel = Channel.CreateBounded<QueuedEmail>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<QueuedEmail> Reader => channel.Reader;

    public void Again(QueuedEmail email) => channel.Writer.TryWrite(email with { Tries = email.Tries + 1 });

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        channel.Writer.TryWrite(new QueuedEmail(Guid.CreateVersion7(), message, 0));
        return Task.CompletedTask;
    }
}

internal sealed partial class EmailQueueWorker(EmailQueue queue, SmtpEmailSender smtp, EmailJournal journal, TimeProvider clock, ILogger<EmailQueueWorker> logger) : BackgroundService
{
    /// <summary>When the SMTP server cannot be reached, the e-mail leaves again after these delays (administration.md, rule 21).</summary>
    private static readonly TimeSpan[] Retries = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var email in queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            EmailTrouble? trouble = null;
            try
            {
                await smtp.SendAsync(email.Message, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                trouble = Trouble(exception);
                if (trouble == EmailTrouble.Unreachable && email.Tries < Retries.Length)
                {
                    LogRetried(exception, email.Message.Subject, Retries[email.Tries]);
                    _ = AgainAsync(email, stoppingToken);
                }
                else
                {
                    LogSendFailed(exception, email.Message.Subject);
                }
            }

            // A server away for less than a minute is no failure: the first new try tells.
            var tooSoon = trouble == EmailTrouble.Unreachable && email.Tries == 0;
            if (!email.Message.IsAlert && !tooSoon)
            {
                await NoteAsync(email.Id, trouble, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    private static EmailTrouble Trouble(Exception exception) => exception switch
    {
        EmailNotSetException => EmailTrouble.NotSet,
        SmtpFailedException { Failure: SmtpFailure.Unreachable } => EmailTrouble.Unreachable,
        SmtpFailedException { Failure: SmtpFailure.Refused } => EmailTrouble.SignInRefused,
        SmtpFailedException { Failure: SmtpFailure.Rejected } => EmailTrouble.Rejected,
        _ => EmailTrouble.Other,
    };

    private async Task NoteAsync(Guid id, EmailTrouble? trouble, CancellationToken cancellationToken)
    {
        try
        {
            await journal.NoteAsync(id, trouble, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogNotNoted(exception);
        }
    }

    private async Task AgainAsync(QueuedEmail email, CancellationToken stoppingToken)
    {
        await Task.Delay(Retries[email.Tries], clock, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!stoppingToken.IsCancellationRequested)
        {
            queue.Again(email);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SMTP server cannot be reached; the e-mail « {Subject} » is tried again in {Delay}.")]
    private partial void LogRetried(Exception exception, string subject, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Warning, Message = "What became of an e-mail could not be kept.")]
    private partial void LogNotNoted(Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "An e-mail could not be sent: {Subject}")]
    private partial void LogSendFailed(Exception exception, string subject);
}
