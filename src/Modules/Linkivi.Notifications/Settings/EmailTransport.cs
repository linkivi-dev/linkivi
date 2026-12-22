using System.Net.Sockets;
using Linkivi.Notifications.Contracts;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Linkivi.Notifications.Settings;

/// <summary>Why an SMTP server refused (administration.md, rule 21): said to the team in plain words, never the server's raw answer.</summary>
internal enum SmtpFailure
{
    Unreachable,
    Refused,
    Rejected,
    Other,
}

internal sealed class SmtpFailedException(SmtpFailure failure, Exception? inner = null)
    : Exception($"The SMTP server failed: {failure}.", inner)
{
    public SmtpFailure Failure { get; } = failure;
}

/// <summary>Talks to an SMTP server: the real one with <see cref="MailKitTransport"/>, the fake outbox in tests and demo.</summary>
internal interface IEmailTransport
{
    /// <summary>Connects and signs in, sends nothing.</summary>
    Task CheckAsync(SmtpSettings settings, CancellationToken cancellationToken);

    Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken cancellationToken);
}

internal sealed class MailKitTransport : IEmailTransport
{
    private const int TimeoutMilliseconds = 15_000;

    public Task CheckAsync(SmtpSettings settings, CancellationToken cancellationToken) =>
        RunAsync(settings, (_, _) => Task.CompletedTask, cancellationToken);

    public Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        return RunAsync(settings, async (client, token) =>
        {
            using var mime = new MimeMessage();
            mime.From.Add(MailboxAddress.Parse(settings.From));
            mime.To.Add(MailboxAddress.Parse(message.To));
            mime.Subject = message.Subject;
            mime.Body = new TextPart("plain") { Text = message.TextBody };
            await client.SendAsync(mime, token).ConfigureAwait(false);
        }, cancellationToken);
    }

    private static async Task RunAsync(SmtpSettings settings, Func<SmtpClient, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", cancellationToken).ConfigureAwait(false);
            }

            await work(client, cancellationToken).ConfigureAwait(false);
            await GoodbyeAsync(client, cancellationToken).ConfigureAwait(false);
        }
        catch (AuthenticationException refused)
        {
            throw new SmtpFailedException(SmtpFailure.Refused, refused);
        }
        catch (SmtpCommandException rejected)
        {
            throw new SmtpFailedException(SmtpFailure.Rejected, rejected);
        }
        catch (Exception unreachable) when (unreachable is SocketException or SslHandshakeException or TimeoutException or IOException)
        {
            throw new SmtpFailedException(SmtpFailure.Unreachable, unreachable);
        }
        catch (Exception other) when (other is ProtocolException or NotSupportedException or ParseException)
        {
            throw new SmtpFailedException(SmtpFailure.Other, other);
        }
    }

    /// <summary>The work is done: a server that hangs up first is no failure, or the e-mail would leave twice.</summary>
    private static async Task GoodbyeAsync(SmtpClient client, CancellationToken cancellationToken)
    {
        try
        {
            await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or SocketException or TimeoutException or ProtocolException)
        {
            // Hung up already.
        }
    }
}

/// <summary>
/// Tests and demo: nothing leaves the server; e-mails go to the fake outbox. A password « refused » plays a server that refuses the
/// sign-in, a host ending in « .invalid » one that cannot be reached.
/// </summary>
internal sealed class FakeTransport(FakeEmailOutbox outbox) : IEmailTransport
{
    public const string RefusedPassword = "refused";

    public Task CheckAsync(SmtpSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
        {
            throw new SmtpFailedException(SmtpFailure.Unreachable);
        }

        return settings.Password == RefusedPassword ? throw new SmtpFailedException(SmtpFailure.Refused) : Task.CompletedTask;
    }

    public async Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken cancellationToken)
    {
        await CheckAsync(settings, cancellationToken).ConfigureAwait(false);
        await outbox.SendAsync(message, cancellationToken).ConfigureAwait(false);
    }
}
