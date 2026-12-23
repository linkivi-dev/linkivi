using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Monitoring.Probes;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>Console › Accueil (administration.md, rules 39 to 42).</summary>
public class ConsoleHomeTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";
    private const string Julie = "julie@sirius.test";

    [Fact]
    public async Task The_page_lists_what_needs_the_team_and_an_invitation_is_sent_again_from_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var team = await host.SignedInClientAsync(Team);
        await PostAsync(team, "/console/clients?new=1", "new-client", ("Input.Name", "Atelier Sirius"), ("Input.Email", Julie), ("Input.Plan", "Essential"), ("Input.FreeEndsOn", ""));
        await PostAsync(team, "/console/health", "health", ("Do", "check"));
        await SetTrialAsync(host, horizon, DateTimeOffset.UtcNow.AddDays(6));
        var calm = await PageAsync(team, "/console");

        await SetTrialAsync(host, horizon, DateTimeOffset.UtcNow.AddDays(1));
        var invited = await InAsync(host, horizon, async db =>
        {
            await db.Invitations.IgnoreQueryFilters().ExecuteUpdateAsync(
                i => i.SetProperty(x => x.CreatedAt, DateTimeOffset.UtcNow.AddDays(-4)), TestContext.Current.CancellationToken);
            return await db.Invitations.IgnoreQueryFilters().Select(i => i.OrganizationId).SingleAsync(TestContext.Current.CancellationToken);
        });
        var fake = host.Service<FakeServerProbe>();
        fake.Reading = fake.Reading with { Caddy = UnitState.Stopped };
        await PostAsync(team, "/console/health", "health", ("Do", "check"));
        var busy = await PageAsync(team, "/console");
        var sent = await PostAsync(team, "/console", "resend-invitation", ("Resend", invited.ToString()));
        var after = await PageAsync(team, sent.Headers.Location!.PathAndQuery);

        Assert.Contains("data-todos=\"0\"", calm, StringComparison.Ordinal);
        Assert.Contains("The server has no problem. No trial ends within 2 days.", calm, StringComparison.Ordinal);
        Assert.Contains("data-latest=\"Atelier Sirius\"", calm, StringComparison.Ordinal);
        Assert.Contains("Stripe is not plugged in", calm, StringComparison.Ordinal);
        Assert.Contains("data-todos=\"3\"", busy, StringComparison.Ordinal);
        Assert.Contains("data-todo=\"Server\"", busy, StringComparison.Ordinal);
        Assert.Contains($"/console/clients/{horizon}?extend=1", busy, StringComparison.Ordinal);
        Assert.Contains("invitation unanswered", busy, StringComparison.Ordinal);
        Assert.Equal("/console?done=Resent", sent.Headers.Location.PathAndQuery);
        Assert.Contains("data-todos=\"2\"", after, StringComparison.Ordinal);
        Assert.DoesNotContain("invitation unanswered", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_figures_leave_out_suspended_clients_and_count_the_cards()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var sirius = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Julie, "Atelier Sirius"));
        await InAsync(host, horizon, async db =>
        {
            db.Subscriptions.Add(new Subscription
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = horizon,
                CustomerId = "cus_test",
                ProviderId = "sub_test",
                Plan = Plan.Pro,
                MonthlyPrice = 20,
                Screens = 3,
                State = SubscriptionState.PastDue,
                PaymentFailedAt = DateTimeOffset.UtcNow,
            });
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        var team = await host.SignedInClientAsync(Team);
        await PostAsync(team, $"/console/clients/{sirius}?suspend=1", "suspend", ("Reason", ""));

        var page = await PageAsync(team, "/console");

        Assert.Contains("<b>1</b> active", page, StringComparison.Ordinal);
        Assert.Contains("<b>60</b> CHF per month", page, StringComparison.Ordinal);
        Assert.Contains("Excl. VAT, 1 client by card", page, StringComparison.Ordinal);
        Assert.Contains("data-todo=\"Payment\"", page, StringComparison.Ordinal);
        Assert.Contains("Suspended by", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_the_team_sees_the_page_or_sends_an_invitation_from_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);

        var refused = await owner.GetAsync(new Uri("/console", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.StartsWith("/organizations", refused.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
    }

    private static Task<int> SetTrialAsync(AccountsHost host, Guid organization, DateTimeOffset end) => InAsync(host, organization, db => db.Organizations.ExecuteUpdateAsync(
        o => o.SetProperty(x => x.Plan, Plan.Free).SetProperty(x => x.FreeEndsAt, end), TestContext.Current.CancellationToken));

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));
}
