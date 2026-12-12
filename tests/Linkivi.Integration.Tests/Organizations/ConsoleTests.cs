using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Offers;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>The platform's console, for the Linkivi team only (administration.md, rules 1 to 6).</summary>
public class ConsoleTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";
    private const string Julie = "julie@sirius.test";

    [Fact]
    public async Task Only_the_Linkivi_team_opens_the_console_and_lands_there_after_signing_in()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        var owner = await host.SignedInClientAsync(Owner);

        var home = await team.GetAsync(new Uri("/organizations", UriKind.Relative), TestContext.Current.CancellationToken);
        var clients = await PageAsync(team, "/console");
        var refused = await owner.GetAsync(new Uri("/console", UriKind.Relative), TestContext.Current.CancellationToken);
        var anonymous = await host.CreateClient().GetAsync(new Uri("/console", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.EndsWith("/console", home.Headers.Location?.OriginalString, StringComparison.Ordinal);
        Assert.Contains("Horizon SA", clients, StringComparison.Ordinal);
        Assert.Contains(Owner, clients, StringComparison.Ordinal);
        Assert.NotEqual(HttpStatusCode.OK, refused.StatusCode);
        Assert.StartsWith("/organizations", refused.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
    }

    [Fact]
    public async Task A_client_created_in_Free_invites_its_owner_who_chooses_a_password_and_owns_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var team = await host.SignedInClientAsync(Team);
        var end = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));

        var taken = await TextAsync(await NewClientAsync(team, "Horizon Logistique", Owner, "Essential", null));
        var created = await NewClientAsync(team, "Atelier Sirius", Julie, "Free", end);
        var listed = await PageAsync(team, created.Headers.Location!.PathAndQuery);
        var link = host.LastInvitationTo(Julie);
        var joined = await PostAsync(host.CreateClient(), link, "create-join", ("Input.Name", "Julie Blanc"), ("Input.Password", "horizon-2026"));
        var after = await PageAsync(team, "/console");
        var sirius = await OrganizationOfAsync(host, (await AccountAsync(host, Julie))!.Value);
        var organization = await InAsync(host, sirius, db => db.Organizations.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

        Assert.Contains("This address already has a Linkivi account.", taken, StringComparison.Ordinal);
        Assert.StartsWith("/console?created=", created.Headers.Location?.PathAndQuery, StringComparison.Ordinal);
        Assert.Contains($"Invitation sent to {Julie}.", listed, StringComparison.Ordinal);
        Assert.Contains("tag tag-sync\">Invitation sent", listed, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        Assert.Equal(MemberRole.Owner, (await MembershipOfAsync(host, (await AccountAsync(host, Julie))!.Value))!.Role);
        Assert.Equal((Plan.Free, end.AddDays(1)), (organization.Plan, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(organization.FreeEndsAt!.Value, Zurich).DateTime)));
        Assert.DoesNotContain("tag tag-sync\">Invitation sent", after, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Extending_an_ended_Free_or_paying_reactivates_the_client_and_the_team_suspends_then_reactivates_it()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        await InAsync(host, horizon, db => db.Organizations.ExecuteUpdateAsync(
            o => o.SetProperty(x => x.Plan, Plan.Free).SetProperty(x => x.FreeEndsAt, DateTimeOffset.UtcNow.AddMinutes(-1)), TestContext.Current.CancellationToken));
        await using (var scope = host.Request())
        {
            await OfferLifecycle.RunAsync(scope.ServiceProvider, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        }

        var team = await host.SignedInClientAsync(Team);
        var page = $"/console/clients/{horizon}";
        var ended = await PageAsync(team, page);
        var past = await TextAsync(await PostAsync(team, page + "?extend=1", "extend-free", ("LastDay", "2020-01-01")));
        var extended = await PostAsync(team, page + "?extend=1", "extend-free", ("LastDay", DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
        var afterExtend = await OrganizationAsync(host, horizon);
        var paid = await PostAsync(team, page + "?plan=1", "change-plan", ("Chosen", "Pro"));
        var suspended = await PostAsync(team, page + "?suspend=1", "suspend", ("Reason", "Facture impayée"));
        var shown = await PageAsync(team, page);
        var owner = await MembershipOfAsync(host, claire);
        var reactivated = await PostAsync(team, page, "reactivate");

        Assert.True(ended.Contains("Suspended · end of Free", StringComparison.Ordinal), ended[Math.Max(0, ended.IndexOf("<main", StringComparison.Ordinal))..]);
        Assert.Contains("Choose a date in the future.", past, StringComparison.Ordinal);
        Assert.Equal($"{page}?done=Extended", extended.Headers.Location?.PathAndQuery);
        Assert.Equal(Suspension.None, afterExtend.Suspension);
        Assert.Equal($"{page}?done=Plan", paid.Headers.Location?.PathAndQuery);
        Assert.Equal($"{page}?done=Suspended", suspended.Headers.Location?.PathAndQuery);
        Assert.Contains("Reason: Facture impayée.", shown, StringComparison.Ordinal);
        Assert.True(owner!.ReadOnly);
        Assert.Equal($"{page}?done=Reactivated", reactivated.Headers.Location?.PathAndQuery);
        var final = await OrganizationAsync(host, horizon);
        Assert.Equal((Plan.Pro, null, Suspension.None, null), (final.Plan, final.FreeEndsAt, final.Suspension, final.SuspensionReason));
    }

    [Fact]
    public async Task The_console_refuses_a_member_who_posts_its_forms()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var horizon = await OrganizationOfAsync(host, await host.VerifiedAccountAsync(Owner, "Horizon SA"));
        var owner = await host.SignedInClientAsync(Owner);

        var suspend = await owner.PostAsync(new Uri($"/console/clients/{horizon}", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["_handler"] = "suspend", ["Reason"] = "x" }), TestContext.Current.CancellationToken);

        Assert.NotEqual(HttpStatusCode.OK, suspend.StatusCode);
        Assert.Equal(Suspension.None, (await OrganizationAsync(host, horizon)).Suspension);
    }

    private static readonly TimeZoneInfo Zurich = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));

    private static Task<HttpResponseMessage> NewClientAsync(HttpClient team, string name, string email, string plan, DateOnly? end) =>
        PostAsync(team, "/console?new=1", "new-client", ("Input.Name", name), ("Input.Email", email), ("Input.Plan", plan),
            ("Input.FreeEndsOn", end?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? ""));

    private static async Task<Guid?> AccountAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        var accounts = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Linkivi.Accounts.Contracts.IAccountDirectory>(scope.ServiceProvider);
        return (await accounts.FindByEmailAsync(email, TestContext.Current.CancellationToken))?.Id;
    }

    private static Task<Organization> OrganizationAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Organizations.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));
}
