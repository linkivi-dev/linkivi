using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>The welcome, the end of the trial and the coming payments are e-mailed to the owner, each once (comptes.md, rule 27; facturation.md, rules 17 and 18).</summary>
public class OfferMailTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task The_owner_is_welcomed_once_their_address_is_verified_and_only_once()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<Linkivi.Accounts.AccountService>()
                .SignUpAsync(SignUpTests.Claire(Owner), TestContext.Current.CancellationToken);
        }

        await RunAsync(host, DateTimeOffset.UtcNow);
        var beforeVerified = Welcomes(host);
        var (account, code) = host.LastLinkTo(Owner);
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<Linkivi.Accounts.AccountService>().ConfirmEmailAndSignInAsync(account, code);
        }

        await RunAsync(host, DateTimeOffset.UtcNow);
        await RunAsync(host, DateTimeOffset.UtcNow.AddMinutes(5));
        var welcome = host.Outbox.Sent.Single(m => m.To == Owner && m.Subject.StartsWith("Bienvenue", StringComparison.Ordinal));

        Assert.Equal(0, beforeVerified);
        Assert.Equal(1, Welcomes(host));
        Assert.Equal("Bienvenue sur Linkivi : l'espace Horizon SA est prêt", welcome.Subject);
        Assert.Contains("Votre essai gratuit dure jusqu'au", welcome.TextBody, StringComparison.Ordinal);
        Assert.Contains("Ouvrir Linkivi : https://app.linkivi.test/", welcome.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://app.linkivi.test/media", welcome.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://app.linkivi.test/player", welcome.TextBody, StringComparison.Ordinal);
        Assert.Contains("Écrivez-nous : aide@linkivi.test", welcome.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_member_joining_an_existing_company_is_not_welcomed_again()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await RunAsync(host, DateTimeOffset.UtcNow);
        var paul = await LoneAccountAsync(host, "paul@horizon-sa.test");
        await AddMemberAsync(host, horizon, paul, MemberRole.Editor);

        await RunAsync(host, DateTimeOffset.UtcNow);

        Assert.Equal(1, Welcomes(host));
        Assert.DoesNotContain(host.Outbox.Sent, m => m.To == "paul@horizon-sa.test" && m.Subject.StartsWith("Bienvenue", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_end_of_the_trial_is_reminded_2_days_then_1_day_before_and_again_for_a_new_end()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var end = DateTimeOffset.UtcNow.AddDays(10);
        await SetTrialEndAsync(host, horizon, end);

        await RunAsync(host, end.AddDays(-3));
        var early = TrialReminders(host);
        await RunAsync(host, end.AddDays(-2));
        await RunAsync(host, end.AddDays(-1.5));
        var first = TrialReminders(host);
        await RunAsync(host, end.AddHours(-20));
        var second = TrialReminders(host);
        await SetTrialEndAsync(host, horizon, end.AddDays(5));
        await RunAsync(host, end.AddDays(4));
        var last = host.Outbox.Sent.Last(m => m.To == Owner);

        Assert.Equal((0, 1, 2), (early, first, second));
        Assert.Equal(3, TrialReminders(host));
        Assert.StartsWith("Votre essai Linkivi se termine le", last.Subject, StringComparison.Ordinal);
        Assert.Contains("le compte sera suspendu", last.TextBody, StringComparison.Ordinal);
        Assert.Contains("https://app.linkivi.test/organization/offer", last.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_paid_offer_gets_no_trial_reminder()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var end = DateTimeOffset.UtcNow.AddDays(10);
        await SetTrialEndAsync(host, horizon, end);
        await InAsync(host, horizon, async db =>
        {
            (await db.Organizations.SingleAsync(TestContext.Current.CancellationToken)).Plan = Plan.Essential;
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await RunAsync(host, end.AddDays(-1));

        Assert.Equal(0, TrialReminders(host));
    }

    [Fact]
    public async Task A_monthly_payment_is_reminded_7_days_before_with_its_amount_and_card_once_per_period()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var due = DateTimeOffset.UtcNow.AddDays(40);
        await SubscribeAsync(host, horizon, BillingPeriod.Monthly, due);

        await RunAsync(host, due.AddDays(-8));
        var early = RenewalReminders(host);
        await RunAsync(host, due.AddDays(-7));
        await RunAsync(host, due.AddDays(-3));
        var once = RenewalReminders(host);
        var mail = host.Outbox.Sent.Last(m => m.To == Owner);
        await InAsync(host, horizon, async db =>
        {
            (await db.Subscriptions.SingleAsync(TestContext.Current.CancellationToken)).PeriodEnd = due.AddDays(30);
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        await RunAsync(host, due.AddDays(23));

        Assert.Equal((0, 1), (early, once));
        Assert.Equal(2, RenewalReminders(host));
        Assert.StartsWith("Prochain paiement Linkivi le", mail.Subject, StringComparison.Ordinal);
        Assert.Contains("Offre Essentiel, payée par mois, pour 1 écran", mail.TextBody, StringComparison.Ordinal);
        Assert.Contains("12,00 CHF HT, soit 12,97 CHF TVA comprise", mail.TextBody, StringComparison.Ordinal);
        Assert.Contains("Carte : Visa •••• 4242", mail.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_yearly_payment_is_reminded_30_then_7_days_before_and_a_cancelled_one_never()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var atlas = await OrganizationOfAsync(host, await host.VerifiedAccountAsync("lea@atlas.test", "Atlas"));
        var due = DateTimeOffset.UtcNow.AddDays(60);
        await SubscribeAsync(host, horizon, BillingPeriod.Yearly, due);
        await SubscribeAsync(host, atlas, BillingPeriod.Yearly, due, cancelsAt: due);

        await RunAsync(host, due.AddDays(-30));
        var first = RenewalReminders(host);
        await RunAsync(host, due.AddDays(-7));

        Assert.Equal(1, first);
        Assert.Equal(2, RenewalReminders(host));
        Assert.Contains("120,00 CHF HT", host.Outbox.Sent.Last(m => m.To == Owner).TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain(host.Outbox.Sent, m => m.To == "lea@atlas.test" && m.Subject.Contains("paiement", StringComparison.Ordinal));
    }

    private static AccountsHost Host(string database) =>
        new(database, ("Platform:PublicUrl", "https://app.linkivi.test/"), ("Platform:ContactEmail", "aide@linkivi.test"), ("Plans:NewAccounts", "Free"));

    private static async Task RunAsync(AccountsHost host, DateTimeOffset now)
    {
        await using var scope = host.Request();
        await OfferLifecycle.RunAsync(scope.ServiceProvider, now, TestContext.Current.CancellationToken);
    }

    private static Task<int> SetTrialEndAsync(AccountsHost host, Guid organization, DateTimeOffset end) =>
        InAsync(host, organization, async db =>
        {
            var found = await db.Organizations.SingleAsync(TestContext.Current.CancellationToken);
            (found.Plan, found.FreeEndsAt) = (Plan.Free, end);
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

    private static Task<int> SubscribeAsync(AccountsHost host, Guid organization, BillingPeriod period, DateTimeOffset periodEnd, DateTimeOffset? cancelsAt = null) =>
        InAsync(host, organization, async db =>
        {
            (await db.Organizations.SingleAsync(TestContext.Current.CancellationToken)).Plan = Plan.Essential;
            db.Subscriptions.Add(new Subscription
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organization,
                CustomerId = "cus_" + organization.ToString("N"),
                ProviderId = "sub_" + organization.ToString("N"),
                Plan = Plan.Essential,
                Period = period,
                MonthlyPrice = 12,
                Screens = 1,
                PeriodStart = periodEnd.AddMonths(period == BillingPeriod.Yearly ? -12 : -1),
                PeriodEnd = periodEnd,
                Card = "Visa •••• 4242",
                CancelsAt = cancelsAt,
            });
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

    private static int Welcomes(AccountsHost host) =>
        host.Outbox.Sent.Count(m => m.To == Owner && m.Subject.StartsWith("Bienvenue", StringComparison.Ordinal));

    private static int TrialReminders(AccountsHost host) =>
        host.Outbox.Sent.Count(m => m.To == Owner && m.Subject.StartsWith("Votre essai Linkivi", StringComparison.Ordinal));

    private static int RenewalReminders(AccountsHost host) =>
        host.Outbox.Sent.Count(m => m.To == Owner && m.Subject.Contains("paiement Linkivi", StringComparison.Ordinal));
}
