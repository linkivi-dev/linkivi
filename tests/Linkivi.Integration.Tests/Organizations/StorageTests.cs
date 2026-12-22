using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stripe;
using static Linkivi.Integration.Tests.Organizations.OfferLimitSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using Plan = Linkivi.Organizations.Contracts.Plan;
using Subscription = Linkivi.Organizations.Billing.Subscription;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>Storage in addition to the offer (facturation.md, rules 20 to 24; ADR 0042), bought by the owner or given by the team, with the fake provider.</summary>
public class StorageTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";
    private const string Team = "equipe@linkivi.test";
    private const string Window = "/organization/offer?storage=1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_owner_adds_storage_at_once_as_often_as_needed_and_less_storage_waits_for_the_end_of_the_period()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await PayingAsync(host, "Essential", "Monthly");
        var fake = (FakePaymentProvider)host.Service<IPaymentProvider>();

        var window = await PageAsync(owner, Window);
        var first = await SetAsync(owner, 50);
        var afterFirst = (fake.Changes.Last(), await StorageOfAsync(host, Owner));
        await SetAsync(owner, 150);
        var afterSecond = (fake.Changes.Last(), await StorageOfAsync(host, Owner));
        var page = await PageAsync(owner, "/organization/offer");
        var less = await SetAsync(owner, 50);
        var waiting = await SubscriptionAsync(host, horizon);
        var kept = await StorageOfAsync(host, Owner);
        var reduced = fake.Changes.Last();
        await RunAsync(host, waiting.PeriodEnd!.Value.AddMinutes(1));
        var after = await SubscriptionAsync(host, horizon);

        Assert.Contains("50 Go", window, StringComparison.Ordinal);
        Assert.Equal("/organization/offer?done=StorageAdded", first.Headers.Location?.PathAndQuery);
        Assert.Equal((50, 10m, Proration.ChargeNow, 70 * Gigabyte),
            (afterFirst.Item1.Price.Storage!.Gigabytes, afterFirst.Item1.Price.Storage.MonthlyPrice, afterFirst.Item1.Proration, afterFirst.Item2));
        Assert.Equal((150, 30m, 170 * Gigabyte), (afterSecond.Item1.Price.Storage!.Gigabytes, afterSecond.Item1.Price.Storage.MonthlyPrice, afterSecond.Item2));
        Assert.Contains("170 Go", page, StringComparison.Ordinal);
        Assert.Equal("/organization/offer?done=StorageReduced", less.Headers.Location?.PathAndQuery);
        Assert.Equal((150, 50), (waiting.StorageGigabytes, waiting.NextStorageGigabytes));
        Assert.Equal(170 * Gigabyte, kept);
        Assert.Equal((50, 10m, Proration.None), (reduced.Price.Storage!.Gigabytes, reduced.Price.Storage.MonthlyPrice, reduced.Proration));
        Assert.Equal((50, 10m, (int?)null), (after.StorageGigabytes, after.StoragePrice, after.NextStorageGigabytes));
    }

    [Fact]
    public async Task Extra_storage_follows_a_change_of_offer_and_a_reduction_can_be_called_off()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var (horizon, owner) = await PayingAsync(host, "Essential", "Yearly");
        var fake = (FakePaymentProvider)host.Service<IPaymentProvider>();
        await SetAsync(owner, 100);

        await SetAsync(owner, 0);
        var kept = await SetAsync(owner, 100);
        var resumed = await SubscriptionAsync(host, horizon);
        await PostAsync(owner, "/organization/offer?upgrade=1", "billing-upgrade");
        var pro = await StorageOfAsync(host, Owner);
        var line = fake.Changes.Last().Price;

        Assert.Equal("/organization/offer?done=StorageKept", kept.Headers.Location?.PathAndQuery);
        Assert.Equal((100, 20m, (int?)null), (resumed.StorageGigabytes, resumed.StoragePrice, resumed.NextStorageGigabytes));
        Assert.Equal(200 * Gigabyte, pro);
        Assert.Equal((Plan.Pro, 100, 20m, 2), (line.Plan, line.Storage!.Gigabytes, line.Storage.MonthlyPrice, line.AnnualFreeMonths));
    }

    [Fact]
    public async Task Only_a_paying_owner_buys_storage_and_the_team_gives_some_to_the_other_clients()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await AddMemberAsync(host, horizon, await host.VerifiedAccountAsync(Paul, "Paul"), MemberRole.Admin);
        await OnPlanAsync(host, horizon, Plan.Free);
        var owner = await host.SignedInClientAsync(Owner);
        var admin = await host.SignedInClientAsync(Paul);
        var team = await host.SignedInClientAsync(Team);

        var trial = await PageAsync(owner, Window);
        await BuyAsync(owner, "Essential", "Monthly");
        var byAdmin = await PageAsync(admin, Window);
        await PostAsync(admin, Window, "billing-storage", ("Input.Gigabytes", "50"));
        var bought = (await SubscriptionAsync(host, horizon)).StorageGigabytes;
        var odd = await SetAsync(owner, 30);
        var wrong = await TextAsync(await PostAsync(team, $"/console/clients/{horizon}?storage=1", "give-storage", ("Given", "beaucoup")));
        var given = await PostAsync(team, $"/console/clients/{horizon}?storage=1", "give-storage", ("Given", "30"));

        Assert.DoesNotContain("billing-storage", trial, StringComparison.Ordinal);
        Assert.DoesNotContain("billing-storage", byAdmin, StringComparison.Ordinal);
        Assert.Equal(0, bought);
        Assert.NotEqual(HttpStatusCode.Redirect, odd.StatusCode);
        Assert.Contains("class=\"error\"", wrong, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, given.StatusCode);
        Assert.Equal(50 * Gigabyte, await StorageOfAsync(host, Owner));
    }

    [Fact]
    public async Task The_team_sets_the_limits_of_the_offers_in_the_console()
    {
        await using var host = Host(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await OnPlanAsync(host, horizon, Plan.Essential);
        var team = await host.SignedInClientAsync(Team);
        (string, string)[] prices = [("Input.Essential", "12"), ("Input.Pro", "20"), ("Input.FreeMonths", "2")];

        var tooMuch = await TextAsync(await PostAsync(team, "/console/offers", "offer-prices", [.. prices, ("Input.EssentialLimits.Minutes", "121")]));
        await PostAsync(team, "/console/offers", "offer-prices", [.. prices, ("Input.EssentialLimits.Video", "1"), ("Input.EssentialLimits.Unit", "gb"),
            ("Input.EssentialLimits.Minutes", "30"), ("Input.EssentialLimits.Storage", "40"), ("Input.StorageStep", "25"), ("Input.StoragePrice", "6")]);
        var settings = await InAsync(host, horizon, db => db.BillingSettings.AsNoTracking().SingleAsync(Ct));

        Assert.Contains("role=\"alert\"", tooMuch, StringComparison.Ordinal);
        Assert.Equal(new PlanLimits(1024, 30, 40), settings.Essential);
        Assert.Equal(new PlanLimits(500, 5, 2), settings.Trial);
        Assert.Equal((25, 6m), (settings.StorageStepGigabytes, settings.StorageStepPrice));
        Assert.Equal(40 * Gigabyte, await StorageOfAsync(host, Owner));
    }

    [Fact]
    public void Stripe_gets_the_storage_as_a_second_line_and_only_the_lines_that_change()
    {
        var plan = Item("si_plan", "prod_plan", 3, 1200);
        var line = new PriceLine(Plan.Essential, 12m, BillingPeriod.Monthly, 2, "prod_plan", "txr_1", 3, new StorageLine(100, 20m, "prod_storage"));

        var added = Assert.Single(StripePaymentProvider.Items(Of(plan), line));
        var storage = Item("si_storage", "prod_storage", 1, 2000, "100");
        var unchanged = StripePaymentProvider.Items(Of(storage, plan), line);
        var screens = Assert.Single(StripePaymentProvider.Items(Of(storage, plan), line with { Screens = 4 }));
        var removed = Assert.Single(StripePaymentProvider.Items(Of(plan, storage), line with { Storage = null }));

        Assert.Equal((null, 1L, 2000L, "100"), (added.Id, added.Quantity, added.PriceData.UnitAmount, added.Metadata.Values.Single()));
        Assert.Empty(unchanged);
        Assert.Equal(("si_plan", 4L), (screens.Id, screens.Quantity));
        Assert.Equal(("si_storage", true), (removed.Id, removed.Deleted));
    }

    private static Stripe.Subscription Of(params SubscriptionItem[] items) => new() { Items = new StripeList<SubscriptionItem> { Data = [.. items] } };

    private static SubscriptionItem Item(string id, string product, long quantity, long amount, string? gigabytes = null) => new()
    {
        Id = id,
        Quantity = quantity,
        Metadata = gigabytes is null ? [] : new Dictionary<string, string>(StringComparer.Ordinal) { ["storage_gb"] = gigabytes },
        Price = new Price { ProductId = product, UnitAmount = amount, Recurring = new PriceRecurring { Interval = "month" } },
    };

    private static AccountsHost Host(string database) => new(database,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));

    /// <summary>Claire owns Horizon SA and pays by card; the trial is over.</summary>
    private static async Task<(Guid Horizon, HttpClient Client)> PayingAsync(AccountsHost host, string plan, string period)
    {
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        await InAsync(host, horizon, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Plan, Plan.Free).SetProperty(x => x.FreeEndsAt, DateTimeOffset.UtcNow.AddHours(1)), Ct));
        var client = await host.SignedInClientAsync(Owner);
        await BuyAsync(client, plan, period);
        return (horizon, client);
    }

    private static async Task BuyAsync(HttpClient client, string plan, string period)
    {
        var start = await PostAsync(client, "/organization/offer?choose=1", "buy-offer", ("Input.Plan", plan), ("Input.Period", period));
        await client.PostAsync(new Uri(start.Headers.Location!.PathAndQuery, UriKind.Relative), null, Ct);
    }

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, int gigabytes) =>
        PostAsync(client, Window, "billing-storage", ("Input.Gigabytes", gigabytes.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    /// <summary>The storage of the company of this person, as the import reads it.</summary>
    private static async Task<long?> StorageOfAsync(AccountsHost host, string email)
    {
        using var client = await host.SignedInClientAsync(email);
        var rules = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync(new Uri("/media/import-rules", UriKind.Relative), Ct));
        return rules.RootElement.GetProperty("room").GetInt64();
    }

    private static async Task RunAsync(AccountsHost host, DateTimeOffset now)
    {
        await using var scope = host.Request();
        await OfferLifecycle.RunAsync(scope.ServiceProvider, now, Ct);
    }

    private static Task<Subscription> SubscriptionAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Subscriptions.AsNoTracking().SingleAsync(Ct));
}
