using Linkivi.Integration.Tests.Accounts;
using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Linkivi.Integration.Tests.Notifications;

/// <summary>An SMTP server that cannot be reached for a while does not lose the e-mails (administration.md, rule 21).</summary>
public class EmailRetryTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("Unreachable", 3)]
    [InlineData("Rejected", 1)]
    public async Task An_email_leaves_again_only_when_the_server_could_not_be_reached(string failure, int expected)
    {
        var transport = new FailingTransport(Enum.Parse<SmtpFailure>(failure));
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(),
            ("Email:Provider", "Smtp"), ("Email:Smtp:Host", "smtp.serveur.test"), ("Email:From", "Linkivi <linkivi@example.com>"))
        {
            Services = s => s.Replace(ServiceDescriptor.Singleton<IEmailTransport>(transport)).AddSingleton<TimeProvider>(new HurriedClock()),
        };

        await host.Service<IEmailSender>().SendAsync(new EmailMessage("garde@linkivi.test", "Alerte", "Texte"), TestContext.Current.CancellationToken);
        await host.Service<IEmailSender>().SendAsync(new EmailMessage("garde@linkivi.test", "Suivant", "Texte"), TestContext.Current.CancellationToken);
        for (var tries = 0; tries < 100 && transport.Tried("Alerte") < expected; tries++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(expected, transport.Tried("Alerte"));
        Assert.Equal(1, transport.Tried("Suivant"));
        var pulse = await host.Service<IEmailPulse>().ReadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            failure == "Rejected" ? new EmailPulse(1, 1, EmailTrouble.Rejected, false) : new EmailPulse(2, 0, null, false), pulse);
    }

    [Fact]
    public async Task Three_failures_in_a_row_say_that_the_emails_no_longer_leave()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var journal = host.Service<Linkivi.Notifications.EmailJournal>();
        async Task<EmailPulse> NoteAsync(EmailTrouble? trouble)
        {
            await journal.NoteAsync(Guid.CreateVersion7(), trouble, TestContext.Current.CancellationToken);
            return await journal.ReadAsync(TestContext.Current.CancellationToken);
        }

        await NoteAsync(null);
        await NoteAsync(EmailTrouble.SignInRefused);
        var two = await NoteAsync(EmailTrouble.SignInRefused);
        var three = await NoteAsync(EmailTrouble.Unreachable);
        var again = await NoteAsync(null);

        Assert.False(two.Broken);
        Assert.Equal(new EmailPulse(1, 3, EmailTrouble.Unreachable, true), three);
        Assert.Equal(new EmailPulse(2, 3, EmailTrouble.Unreachable, false), again);
    }

    /// <summary>Refuses « Alerte » twice.</summary>
    private sealed class FailingTransport(SmtpFailure failure) : IEmailTransport
    {
        private readonly List<string> tried = [];

        public int Tried(string subject)
        {
            lock (tried)
            {
                return tried.Count(s => s == subject);
            }
        }

        public Task CheckAsync(SmtpSettings settings, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAsync(SmtpSettings settings, EmailMessage message, CancellationToken cancellationToken)
        {
            lock (tried)
            {
                tried.Add(message.Subject);
            }

            return message.Subject == "Alerte" && Tried("Alerte") <= 2 ? throw new SmtpFailedException(failure) : Task.CompletedTask;
        }
    }

    /// <summary>The retry delays last a few milliseconds; the timers of the other services keep their pace.</summary>
    private sealed class HurriedClock : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            System.CreateTimer(callback, state, period == Timeout.InfiniteTimeSpan && dueTime >= TimeSpan.FromMinutes(1) ? TimeSpan.FromMilliseconds(20) : dueTime, period);
    }
}
