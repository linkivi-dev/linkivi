using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Linkivi.Screens;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>The owner buys Essentiel or Pro by card and the subscription follows Stripe (facturation.md, rules 6 to 15; ADR 0038), with the fake provider.</summary>
public class BillingTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task During_the_trial_the_owner_buys_Essential_which_starts_at_once_and_is_first_charged_at_the_end_of_the_trial()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddDays(5));
        var choose = await PageAsync(client, "/organization/offer?choose=1");

        var paid = await BuyAsync(client, "Essential", "Monthly");
        var page = await PageAsync(client, paid);
        var organization = await OrganizationAsync(host, horizon);
        var subscription = await SubscriptionAsync(host, horizon);

        Assert.Contains("data-buy-offer", choose, StringComparison.Ordinal);
        Assert.Contains("12,00 CHF", choose, StringComparison.Ordinal);
        Assert.Contains("Soit 12,97 CHF TVA comprise", choose, StringComparison.Ordinal);
        Assert.Contains("rien n'est prélevé avant le", choose, StringComparison.Ordinal);
        Assert.Equal("/organization/offer?paid=1", paid);
        Assert.Equal((Plan.Essential, (DateTimeOffset?)null), (organization.Plan, organization.FreeEndsAt));
        Assert.Equal((Plan.Essential, 12m, 1, true, SubscriptionState.Active), (subscription.Plan, subscription.MonthlyPrice, subscription.Screens, subscription.Trialing, subscription.State));
        Assert.Contains("Votre offre Essentiel est active.", page, StringComparison.Ordinal);
        Assert.Contains("data-screens-billed>1<", page, StringComparison.Ordinal);
        Assert.Contains(FakePaymentProvider.Card, page, StringComparison.Ordinal);
        Assert.DoesNotContain("data-offer-banner", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_owner_buys_and_a_company_already_paying_cannot_buy_twice()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await TrialAsync(host, DateTimeOffset.UtcNow.AddDays(5));
        var paul = await host.VerifiedAccountAsync(Paul, "Atlas");
        await AddMemberAsync(host, horizon, paul, MemberRole.Admin);
        var admin = await host.SignedInClientAsync(Paul);

        var refused = await PostAsync(admin, "/organization/offer?choose=1", "buy-offer", ("Input.Plan", "Pro"), ("Input.Period", "Monthly"));
        await BuyAsync(owner, "Essential", "Monthly");
        var again = await PostAsync(owner, "/organization/offer?choose=1", "buy-offer", ("Input.Plan", "Pro"), ("Input.Period", "Monthly"));
        var adminPage = await PageAsync(admin, "/organization/offer");

        Assert.NotEqual(HttpStatusCode.Redirect, refused.StatusCode);
        Assert.NotEqual(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal(Plan.Essential, (await OrganizationAsync(host, horizon)).Plan);
        Assert.DoesNotContain("data-amount", adminPage, StringComparison.Ordinal);
        Assert.DoesNotContain("Gérer l'abonnement", adminPage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Moving_to_Pro_is_at_once_and_charged_now_while_Essential_waits_for_the_end_of_the_period()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddHours(1));
        await BuyAsync(client, "Essential", "Yearly");
        var fake = host.Service<Linkivi.Organizations.Billing.IPaymentProvider>() as FakePaymentProvider;

        var upgrade = await PostAsync(client, "/organization/offer?upgrade=1", "billing-upgrade");
        var upgraded = (await OrganizationAsync(host, horizon)).Plan;
        var (_, proLine, proProration) = fake!.Changes.Last();
        var downgrade = await PostAsync(client, "/organization/offer?downgrade=1", "billing-downgrade");
        var waiting = await SubscriptionAsync(host, horizon);
        var page = await PageAsync(client, "/organization/offer");
        await RunAsync(host, waiting.PeriodEnd!.Value.AddMinutes(1));
        var moved = await SubscriptionAsync(host, horizon);

        Assert.Equal("/organization/offer?done=Upgraded", upgrade.Headers.Location?.PathAndQuery);
        Assert.Equal(Plan.Pro, upgraded);
        Assert.Equal((Plan.Pro, 20m, BillingPeriod.Yearly, 2, Proration.ChargeNow), (proLine.Plan, proLine.MonthlyPrice, proLine.Period, proLine.AnnualFreeMonths, proProration));
        Assert.Equal("/organization/offer?done=Downgraded", downgrade.Headers.Location?.PathAndQuery);
        Assert.Equal((Plan.Pro, Plan.Essential), (waiting.Plan, waiting.NextPlan));
        Assert.Equal(Proration.None, fake.Changes.Last().Proration);
        Assert.Contains("data-next-plan", page, StringComparison.Ordinal);
        Assert.Equal((Plan.Essential, (Plan?)null, 12m), (moved.Plan, moved.NextPlan, moved.MonthlyPrice));
        Assert.Equal(Plan.Essential, (await OrganizationAsync(host, horizon)).Plan);
    }

    [Fact]
    public async Task A_refused_payment_shows_a_banner_then_suspends_after_14_days_and_paying_reactivates()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddHours(1));
        await BuyAsync(client, "Pro", "Monthly");
        var id = (await SubscriptionAsync(host, horizon)).ProviderId;

        var bad = await NoticeAsync(host, id, "wrong");
        await NoticeAsync(host, id, FakePaymentProvider.Signature, s => s with { Status = ProviderStatus.PastDue });
        var banner = await PageAsync(client, "/playlists");
        await RunAsync(host, DateTimeOffset.UtcNow.AddDays(OfferStatus.PaymentGraceDays - 1));
        var before = (await OrganizationAsync(host, horizon)).Suspension;
        await RunAsync(host, DateTimeOffset.UtcNow.AddDays(OfferStatus.PaymentGraceDays).AddMinutes(1));
        var suspended = await OrganizationAsync(host, horizon);
        var stillUnpaid = await NoticeAsync(host, id, FakePaymentProvider.Signature);
        var stillSuspended = (await OrganizationAsync(host, horizon)).Suspension;
        await NoticeAsync(host, id, FakePaymentProvider.Signature, s => s with { Status = ProviderStatus.Active });

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("data-offer-banner=\"payment\"", banner, StringComparison.Ordinal);
        Assert.Contains("Mettre à jour la carte", banner, StringComparison.Ordinal);
        Assert.Equal(Suspension.None, before);
        Assert.Equal(Suspension.PaymentEnded, suspended.Suspension);
        Assert.NotNull(suspended.Offer.ErasedAt);
        Assert.Equal(HttpStatusCode.OK, stillUnpaid.StatusCode);
        Assert.Equal(Suspension.PaymentEnded, stillSuspended);
        Assert.Equal(Suspension.None, (await OrganizationAsync(host, horizon)).Suspension);
        Assert.Null((await SubscriptionAsync(host, horizon)).PaymentFailedAt);
    }

    [Fact]
    public async Task A_cancelled_subscription_runs_until_its_end_can_be_resumed_then_ends_suspended_and_is_erased_30_days_later()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddHours(1));
        await BuyAsync(client, "Essential", "Monthly");
        var subscription = await SubscriptionAsync(host, horizon);
        var end = subscription.PeriodEnd!.Value;

        await NoticeAsync(host, subscription.ProviderId, FakePaymentProvider.Signature, s => s with { CancelsAt = end });
        var cancelled = await PageAsync(client, "/organization/offer");
        var resumed = await PostAsync(client, "/organization/offer", "billing-resume");
        var running = await SubscriptionAsync(host, horizon);
        await NoticeAsync(host, subscription.ProviderId, FakePaymentProvider.Signature, s => s with { Status = ProviderStatus.Ended });
        var ended = await OrganizationAsync(host, horizon);
        var page = await PageAsync(client, "/organization/offer");
        await RunAsync(host, DateTimeOffset.UtcNow.AddDays(OfferStatus.KeptDays).AddMinutes(1));

        Assert.Contains("data-offer-state=\"cancelled\"", cancelled, StringComparison.Ordinal);
        Assert.Contains("Reprendre l'abonnement", cancelled, StringComparison.Ordinal);
        Assert.Equal("/organization/offer?done=Resumed", resumed.Headers.Location?.PathAndQuery);
        Assert.Null(running.CancelsAt);
        Assert.Equal(Suspension.PaymentEnded, ended.Suspension);
        Assert.Contains("Votre abonnement est terminé.", page, StringComparison.Ordinal);
        Assert.Contains("Choisir une offre", page, StringComparison.Ordinal);
        Assert.Equal(0, await InAsync(host, horizon, db => db.Organizations.IgnoreQueryFilters().CountAsync(o => o.Id == horizon, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task The_screens_billed_follow_the_screens_connected_with_at_least_one()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddHours(1));
        await BuyAsync(client, "Essential", "Monthly");
        var fake = (FakePaymentProvider)host.Service<Linkivi.Organizations.Billing.IPaymentProvider>();

        var ids = await AddScreensAsync(host, horizon, "Accueil", "Hall", "Siège");
        await RunAsync(host, DateTimeOffset.UtcNow);
        var three = (await SubscriptionAsync(host, horizon)).Screens;
        var added = fake.Changes.Last();
        var connect = await PageAsync(client, "/screens?connect=true");
        await InScreensAsync(host, horizon, db => db.Screens.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        await RunAsync(host, DateTimeOffset.UtcNow);

        Assert.Equal(3, three);
        Assert.Equal((3, Proration.NextPayment), (added.Price.Screens, added.Proration));
        Assert.Contains("Ce 4e écran ajoute 12,00 CHF HT par mois", connect, StringComparison.Ordinal);
        Assert.Equal(1, (await SubscriptionAsync(host, horizon)).Screens);
        Assert.Equal(Proration.None, fake.Changes.Last().Proration);
    }

    [Fact]
    public async Task The_team_sets_the_prices_new_subscriptions_take_them_and_running_ones_keep_theirs()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(),
            ("Platform:SuperAdmin:Email", "equipe@linkivi.test"), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));
        var (horizon, client) = await TrialAsync(host, DateTimeOffset.UtcNow.AddHours(1));
        await BuyAsync(client, "Essential", "Monthly");
        var team = await host.SignedInClientAsync("equipe@linkivi.test");

        var invalid = await TextAsync(await PostAsync(team, "/console/offers", "offer-prices", ("Input.Essential", "0"), ("Input.Pro", "25"), ("Input.FreeMonths", "1")));
        var saved = await TextAsync(await PostAsync(team, "/console/offers", "offer-prices", ("Input.Essential", "15,50"), ("Input.Pro", "25"), ("Input.FreeMonths", "0")));
        var refused = await client.GetAsync(new Uri("/console/offers", UriKind.Relative), TestContext.Current.CancellationToken);
        var choose = await PageAsync(await host.SignedInClientAsync(Owner), "/organization/offer");
        var atlasOwner = await host.VerifiedAccountAsync("lea@atlas.test", "Atlas");
        var atlas = await OrganizationOfAsync(host, atlasOwner);
        var lea = await host.SignedInClientAsync("lea@atlas.test");
        var leaChoose = await PageAsync(lea, "/organization/offer?choose=1");
        await BuyAsync(lea, "Essential", "Monthly");
        var client2 = await PageAsync(team, $"/console/clients/{horizon}");

        Assert.Contains("role=\"alert\"", invalid, StringComparison.Ordinal);
        Assert.Contains("Prices and limits saved.", saved, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("data-amount", choose, StringComparison.Ordinal);
        Assert.Contains("15,50 CHF", leaChoose, StringComparison.Ordinal);
        Assert.DoesNotContain("Par an", leaChoose, StringComparison.Ordinal);
        Assert.Equal(12m, (await SubscriptionAsync(host, horizon)).MonthlyPrice);
        Assert.Equal(15.5m, (await SubscriptionAsync(host, atlas)).MonthlyPrice);
        Assert.Contains("data-paid-by-card", client2, StringComparison.Ordinal);
        Assert.DoesNotContain("plan=1", client2, StringComparison.Ordinal);
    }

    /// <summary>Claire owns Horizon SA, in its trial until <paramref name="trialEnd"/>, and is signed in.</summary>
    private static async Task<(Guid Horizon, HttpClient Client)> TrialAsync(AccountsHost host, DateTimeOffset trialEnd)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await InAsync(host, horizon, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Plan, Plan.Free).SetProperty(x => x.FreeEndsAt, trialEnd), TestContext.Current.CancellationToken));
        return (horizon, await host.SignedInClientAsync(Owner));
    }

    /// <summary>« Continuer vers le paiement », then « S'abonner » on the fake payment page; returns where it sends back.</summary>
    private static async Task<string> BuyAsync(HttpClient client, string plan, string period)
    {
        var start = await PostAsync(client, "/organization/offer?choose=1", "buy-offer", ("Input.Plan", plan), ("Input.Period", period));
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var checkout = start.Headers.Location!.PathAndQuery;
        Assert.StartsWith(FakePaymentProvider.CheckoutPath, checkout, StringComparison.Ordinal);
        var paid = await client.PostAsync(new Uri(checkout, UriKind.Relative), null, TestContext.Current.CancellationToken);
        return paid.Headers.Location!.PathAndQuery;
    }

    /// <summary>What Stripe does on its side, then its signed notice.</summary>
    private static async Task<HttpResponseMessage> NoticeAsync(
        AccountsHost host, string id, string signature, Func<SubscriptionSnapshot, SubscriptionSnapshot>? change = null)
    {
        if (change is not null)
        {
            ((FakePaymentProvider)host.Service<Linkivi.Organizations.Billing.IPaymentProvider>()).Update(id, change);
        }

        using var content = new StringContent(id);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(BillingEndpoints.NoticePath, UriKind.Relative)) { Content = content };
        request.Headers.Add("Stripe-Signature", signature);
        return await host.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<Guid[]> AddScreensAsync(AccountsHost host, Guid organization, params string[] names)
    {
        var ids = names.Select(_ => Guid.CreateVersion7()).ToArray();
        await InScreensAsync(host, organization, db =>
        {
            for (var i = 0; i < names.Length; i++)
            {
                db.Screens.Add(new Screen { Id = ids[i], Name = names[i], PublishedName = names[i], TokenHash = names[i], ZoneId = Guid.NewGuid() });
            }

            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        return ids;
    }

    private static async Task RunAsync(AccountsHost host, DateTimeOffset now)
    {
        await using var scope = host.Request();
        await OfferLifecycle.RunAsync(scope.ServiceProvider, now, TestContext.Current.CancellationToken);
    }

    private static Task<Organization> OrganizationAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Organizations.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

    private static Task<Subscription> SubscriptionAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Subscriptions.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));
}
