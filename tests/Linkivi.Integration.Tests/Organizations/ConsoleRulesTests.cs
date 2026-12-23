using System.Globalization;
using System.Net;
using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Console;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Linkivi.Screens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;
using static Linkivi.Integration.Tests.Screens.ScreenSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>The rules behind the console's actions (administration.md, rules 1, 3 to 6 and 8).</summary>
public class ConsoleRulesTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task A_screen_silent_for_six_minutes_or_never_heard_counts_offline_and_only_the_team_lists_every_screen()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var now = DateTimeOffset.UtcNow;
        await InScreensAsync(host, horizon, async db =>
        {
            foreach (var (name, seen) in new[] { ("Accueil", (DateTimeOffset?)now.AddMinutes(-5)), ("Hall", now.AddMinutes(-7)), ("Siège", null) })
            {
                var screen = db.Screens.Add(new Screen { Id = Guid.CreateVersion7(), Name = name, PublishedName = name, TokenHash = name, ZoneId = Guid.NewGuid() }).Entity;
                if (seen is not null)
                {
                    db.Contacts.Add(new ScreenContact { ScreenId = screen.Id, LastSeenAt = seen, PlayerType = "web" });
                }
            }

            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        await using var scope = host.Request();
        var db = scope.ServiceProvider.GetRequiredService<ScreensDbContext>();
        var team = new ScreenCensus(db, new Person(true), TimeProvider.System);
        var screens = await team.ListAsync(null, TestContext.Current.CancellationToken);
        var stranger = new ScreenCensus(db, new Person(false), TimeProvider.System);

        Assert.Equal(["Accueil", "Hall", "Siège"], screens.Select(s => s.Name));
        Assert.Equal([false, true, true], screens.Select(s => s.Offline));
        Assert.Equal(["web", "web", null], screens.Select(s => s.Device));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => stranger.ListAsync(horizon, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_member_who_posts_a_console_form_with_a_valid_token_is_refused_and_the_actions_refuse_anyone_but_the_team()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);
        var token = await AccountsHost.FormTokenAsync(owner, "/organization/settings");

        var posted = await owner.PostAsync(new Uri($"/console/clients/{horizon}", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "suspend",
            ["__RequestVerificationToken"] = token,
            ["Reason"] = "x",
        }), TestContext.Current.CancellationToken);
        await using var scope = host.Request();
        var actions = ActivatorUtilities.CreateInstance<ClientActions>(scope.ServiceProvider, new PlatformAccess(new Person(false)));

        Assert.False(string.IsNullOrEmpty(token));
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.DoesNotContain("/console", posted.Headers.Location?.PathAndQuery ?? "", StringComparison.Ordinal);
        Assert.Equal(Suspension.None, (await OrganizationAsync(host, horizon)).Suspension);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => actions.SuspendAsync(horizon, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Sending_the_invitation_again_stops_the_old_link_and_stops_once_the_address_has_its_own_account()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);
        var created = await PostAsync(team, "/console/clients?new=1", "new-client", ("Input.Name", "Atelier Sirius"), ("Input.Email", "julie@sirius.test"), ("Input.Plan", "Essential"));
        var page = "/console/clients/" + created.Headers.Location!.PathAndQuery.Split('=')[1];
        var first = host.LastInvitationTo("julie@sirius.test");

        var resent = await PostAsync(team, page, "resend");
        var second = host.LastInvitationTo("julie@sirius.test");
        var oldLink = await TextAsync(await host.CreateClient().GetAsync(new Uri(first, UriKind.Relative), TestContext.Current.CancellationToken));
        await LoneAccountAsync(host, "julie@sirius.test");
        var refused = await TextAsync(await PostAsync(team, page, "resend"));

        Assert.Equal($"{page}?done=Resent", resent.Headers.Location?.PathAndQuery);
        Assert.NotEqual(first, second);
        Assert.DoesNotContain("Join Atelier Sirius", oldLink, StringComparison.Ordinal);
        Assert.Contains("This address has since made its own Linkivi account", refused, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_paying_client_back_in_Free_gets_seven_days_and_neither_Free_nor_the_offer_changes_while_the_team_suspends_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var team = await host.SignedInClientAsync(Team);
        var page = $"/console/clients/{horizon}";
        var day = DateTime.UtcNow.AddDays(20).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await PostAsync(team, page + "?plan=1", "change-plan", ("Chosen", "Pro"));
        var extendPaid = await PostAsync(team, page + "?extend=1", "extend-free", ("LastDay", day));
        await PostAsync(team, page + "?plan=1", "change-plan", ("Chosen", "Free"));
        var free = await OrganizationAsync(host, horizon);
        var unknown = await PostAsync(team, page + "?plan=1", "change-plan", ("Chosen", "99"));
        await PostAsync(team, page + "?suspend=1", "suspend");
        var planWhileSuspended = await PostAsync(team, page + "?plan=1", "change-plan", ("Chosen", "Pro"));
        var extendWhileSuspended = await PostAsync(team, page + "?extend=1", "extend-free", ("LastDay", day));
        var final = await OrganizationAsync(host, horizon);

        Assert.NotEqual(HttpStatusCode.Redirect, extendPaid.StatusCode);
        Assert.Equal(Plan.Free, free.Plan);
        Assert.InRange(free.FreeEndsAt!.Value - DateTimeOffset.UtcNow, TimeSpan.FromDays(6.9), TimeSpan.FromDays(7));
        Assert.NotEqual(HttpStatusCode.Redirect, unknown.StatusCode);
        Assert.NotEqual(HttpStatusCode.Redirect, planWhileSuspended.StatusCode);
        Assert.NotEqual(HttpStatusCode.Redirect, extendWhileSuspended.StatusCode);
        Assert.Equal((Plan.Free, free.FreeEndsAt, Suspension.Team), (final.Plan, final.FreeEndsAt, final.Suspension));
    }

    [Fact]
    public async Task A_client_the_team_suspends_after_its_Free_ended_is_never_switched_to_the_end_of_Free_nor_erased()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var team = await host.SignedInClientAsync(Team);
        await PostAsync(team, $"/console/clients/{horizon}?suspend=1", "suspend");
        await InAsync(host, horizon, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Plan, Plan.Free).SetProperty(x => x.FreeEndsAt, DateTimeOffset.UtcNow.AddDays(-40)), TestContext.Current.CancellationToken));

        foreach (var days in new[] { 0, 31, 60 })
        {
            await using var scope = host.Request();
            await OfferLifecycle.RunAsync(scope.ServiceProvider, DateTimeOffset.UtcNow.AddDays(days), TestContext.Current.CancellationToken);
        }

        Assert.Equal(Suspension.Team, (await OrganizationAsync(host, horizon)).Suspension);
        Assert.NotNull(await MembershipOfAsync(host, claire));
    }

    [Theory]
    [InlineData("2026-03-28", "Europe/Zurich", "2026-03-28T23:00:00Z")]
    [InlineData("2026-03-29", "Europe/Zurich", "2026-03-29T22:00:00Z")]
    [InlineData("2026-12-19", "America/New_York", "2026-12-20T05:00:00Z")]
    [InlineData("2026-12-19", "Nowhere/Unknown", "2026-12-20T00:00:00Z")]
    public void The_end_of_a_day_is_midnight_after_it_in_the_client_s_time_zone(string day, string zone, string expected) =>
        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), ClientActions.EndOf(DateOnly.Parse(day, CultureInfo.InvariantCulture), zone));

    [Fact]
    public void A_day_beyond_the_year_9000_is_refused() => Assert.Null(ClientActions.EndOf(new DateOnly(9500, 1, 1), "Europe/Zurich"));

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));

    private static Task<Organization> OrganizationAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Organizations.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

    private sealed class Person(bool team) : ISignedInPerson
    {
        public AccountSummary? Account { get; } = new(Guid.NewGuid(), "Marc Dubois", "marc@atlas.test", "fr", IsSuperAdmin: team);

        public MembershipSummary? Suspended => null;

        public MembershipSummary? Organization => null;
    }
}
