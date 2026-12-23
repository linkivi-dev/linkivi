using Linkivi.Integration.Tests.Accounts;
using Linkivi.Integrations.Payments;
using Linkivi.Monitoring.Errors;
using Linkivi.Monitoring.Health;
using Linkivi.Screens;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Monitoring;

/// <summary>« Application » and « Dernières erreurs » of Console › État du serveur (administration.md, rules 34 and 35).</summary>
public partial class ApplicationPageTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Page = "/console/health";

    [Fact]
    public async Task Many_screens_lost_at_once_stay_a_problem_until_they_come_back()
    {
        var clock = new MovedClock();
        await using var host = TeamHost(await postgres.CreateDatabaseAsync(), clock);
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("claire@horizon-sa.test", "Horizon SA"));
        var other = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("paul@autre-sa.test", "Autre SA"));
        var team = await host.SignedInClientAsync(Team);
        await AddScreensAsync(host, horizon, 4);
        await AddScreensAsync(host, other, 3);

        var online = await CheckAsync(host);
        clock.Offset = TimeSpan.FromMinutes(8);
        var starting = await CheckAsync(host);
        clock.Offset = TimeSpan.FromMinutes(13);
        var lost = await CheckAsync(host);
        var page = await PageAsync(team, Page);
        clock.Offset = TimeSpan.FromMinutes(50);
        var still = await CheckAsync(host);
        host.Service<Linkivi.Monitoring.Application.ApplicationMemory>().LostSince = null;
        host.Service<Linkivi.Monitoring.Application.ApplicationMemory>().Resumed = false;
        var restarted = await CheckAsync(host);
        await InScreensAsync(host, horizon, async db =>
        {
            foreach (var contact in db.Contacts)
            {
                contact.LastSeenAt = clock.GetUtcNow();
            }

            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        var back = await CheckAsync(host);

        Assert.Equal((7, HealthLevel.Unknown), (online.Application.Screens.Online, HealthRules.Level(HealthKey.Screens, online)));
        Assert.Equal(HealthLevel.Unknown, HealthRules.Level(HealthKey.Screens, starting));
        Assert.Equal(HealthLevel.Problem, HealthRules.Level(HealthKey.Screens, restarted));
        Assert.Equal((7, 2), (lost.Application.Screens.Lost, lost.Application.Screens.LostClients));
        Assert.Equal((HealthLevel.Problem, HealthLevel.Problem), (HealthRules.Level(HealthKey.Screens, lost), HealthRules.Level(HealthKey.Screens, still)));
        Assert.Contains("7 écrans sur 7 ont perdu le contact presque en même temps, chez 2 clients", page, StringComparison.Ordinal);
        Assert.Equal(HealthLevel.Good, HealthRules.Level(HealthKey.Screens, back));
        Assert.Contains(host.Outbox.Sent, m => m.Subject == "[Linkivi] Problème : écrans");
    }

    [Fact]
    public async Task An_undelivered_payment_notice_is_shown_once_stripe_is_plugged()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync(), new MovedClock(), ("Stripe:SecretKey", "sk_test_1"), ("Stripe:WebhookSecret", "fake"));
        var team = await host.SignedInClientAsync(Team);
        ((FakeStripeAccount)host.Service<IStripeAccount>()).Undelivered = 2;

        await PostAsync(team, Page, "health", ("Do", "check"));
        var page = await PageAsync(team, Page);

        Assert.Contains("data-card=\"Outside\" data-level=\"Watch\"", page, StringComparison.Ordinal);
        Assert.Contains("À regarder : paiements Stripe", page, StringComparison.Ordinal);
        Assert.Contains("data-point=\"Payments\"", page, StringComparison.Ordinal);
        Assert.Contains("pas pu livrer 2 notifications", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_errors_are_grouped_without_their_values_and_forgotten_after_30_days()
    {
        var clock = new MovedClock();
        await using var host = TeamHost(await postgres.CreateDatabaseAsync(), clock);
        var team = await host.SignedInClientAsync(Team);
        var logger = host.Service<ILoggerFactory>().CreateLogger("Linkivi.Essai");
        var empty = await PageAsync(team, $"{Page}?open=errors");

        LogBroken(logger, "Rachat confidentiel", new InvalidOperationException("No screen named 'Rachat confidentiel'"));
        LogBroken(logger, "Autre", new InvalidOperationException("No screen named 'Autre'"));
        await CheckAsync(host);
        clock.Offset = TimeSpan.FromDays(1);
        LogBroken(logger, "Encore", new InvalidOperationException("No screen named 'Encore'"));
        await CheckAsync(host);
        var page = await PageAsync(team, $"{Page}?open=errors");
        await using var scope = host.Request();
        var line = Assert.Single(await scope.ServiceProvider.GetRequiredService<ErrorBook>().ReadAsync(TestContext.Current.CancellationToken), e => e.Source == "Linkivi.Essai");
        var detail = await PageAsync(team, $"{Page}?error={line.Key}");
        clock.Offset = TimeSpan.FromDays(40);
        await CheckAsync(host);
        var left = scope.ServiceProvider.GetRequiredService<Linkivi.Monitoring.Data.MonitoringDbContext>().Errors.Count(e => e.Source == "Linkivi.Essai");

        Assert.Contains("Aucune erreur ces 7 derniers jours.", empty, StringComparison.Ordinal);
        Assert.Contains("The screen {Name} is broken.", page, StringComparison.Ordinal);
        Assert.Equal(3, line.Count);
        Assert.Contains("Copier pour Claude", detail, StringComparison.Ordinal);
        Assert.Contains("System.InvalidOperationException: No screen named", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("Rachat", page + detail, StringComparison.Ordinal);
        Assert.Equal(0, left);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The screen {Name} is broken.")]
    private static partial void LogBroken(ILogger logger, string name, Exception error);

    private static Task<HealthSnapshot> CheckAsync(AccountsHost host) =>
        host.Service<HealthChecker>().CheckAsync(fresh: false, TestContext.Current.CancellationToken);

    private static Task<int> AddScreensAsync(AccountsHost host, Guid organization, int count) => InScreensAsync(host, organization, db =>
    {
        for (var i = 0; i < count; i++)
        {
            var id = Guid.CreateVersion7();
            db.Screens.Add(new Screen { Id = id, Name = $"Écran {i}", PublishedName = $"Écran {i}", ZoneId = Guid.NewGuid(), TokenHash = id.ToString("N") });
            db.Contacts.Add(new ScreenContact { ScreenId = id, LastSeenAt = DateTimeOffset.UtcNow });
        }

        return db.SaveChangesAsync(TestContext.Current.CancellationToken);
    });

    private static AccountsHost TeamHost(string connectionString, MovedClock clock, params (string, string)[] settings) => new(connectionString,
        [("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"),
        ("Platform:SuperAdmin:Language", "fr"), .. settings])
    {
        Services = s => s.AddSingleton<TimeProvider>(clock),
    };
}
