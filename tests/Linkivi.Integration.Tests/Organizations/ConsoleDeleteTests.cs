using System.Net;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Billing;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

/// <summary>« Supprimer le client » in the console (administration.md, rule 23).</summary>
public class ConsoleDeleteTests(PostgresFixture postgres)
{
    private const string Team = "equipe@linkivi.test";
    private const string Owner = "claire@horizon-sa.test";
    private const string Julie = "julie@sirius.test";

    [Fact]
    public async Task The_team_deletes_a_client_once_its_name_is_typed_and_its_accounts_and_data_are_gone()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        await AddZoneAsync(host, horizon, "Siège");
        var julie = await host.VerifiedAccountAsync(Julie, "Atelier Sirius");
        var team = await host.SignedInClientAsync(Team);
        var page = $"/console/clients/{horizon}";

        var window = await PageAsync(team, page + "?delete=1");
        var mismatch = await TextAsync(await PostAsync(team, page + "?delete=1", "delete-client", ("ConfirmName", "Horizon")));
        var kept = await MembershipOfAsync(host, claire);
        var deleted = await PostAsync(team, page + "?delete=1", "delete-client", ("ConfirmName", "Horizon SA"));
        var list = await PageAsync(team, deleted.Headers.Location!.PathAndQuery);

        Assert.Contains("Type « Horizon SA » to confirm", window, StringComparison.Ordinal);
        Assert.Contains("The name does not match.", mismatch, StringComparison.Ordinal);
        Assert.NotNull(kept);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Contains("Client « Horizon SA » deleted.", list, StringComparison.Ordinal);
        Assert.Null(await MembershipOfAsync(host, claire));
        Assert.Null(await AccountAsync(host, Owner));
        await using var scope = host.Request();
        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<OrganizationsDbContext>(scope.ServiceProvider);
        Assert.False(await db.Organizations.IgnoreQueryFilters().AnyAsync(o => o.Id == horizon, TestContext.Current.CancellationToken));
        Assert.False(await db.Zones.IgnoreQueryFilters().AnyAsync(z => z.OrganizationId == horizon, TestContext.Current.CancellationToken));
        Assert.NotNull(await MembershipOfAsync(host, julie));
    }

    [Fact]
    public async Task A_client_paying_by_card_cannot_be_deleted_nor_can_anyone_but_the_team()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        var page = $"/console/clients/{horizon}";
        var byOwner = await owner.GetAsync(new Uri(page + "?delete=1", UriKind.Relative), TestContext.Current.CancellationToken);
        await InAsync(host, horizon, db =>
        {
            db.Subscriptions.Add(new Subscription
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = horizon,
                CustomerId = "cus_test",
                ProviderId = "sub_test",
                Plan = Plan.Pro,
                MonthlyPrice = 20,
                Screens = 1,
            });
            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        var team = await host.SignedInClientAsync(Team);

        var shown = await PageAsync(team, page);
        var refused = await TextAsync(await PostAsync(team, page + "?delete=1", "delete-client", ("ConfirmName", "Horizon SA")));

        Assert.NotEqual(HttpStatusCode.OK, byOwner.StatusCode);
        Assert.DoesNotContain("data-delete-client", shown, StringComparison.Ordinal);
        Assert.Contains("its subscription must end first", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Client « Horizon SA » deleted.", refused, StringComparison.Ordinal);
        Assert.NotNull(await MembershipOfAsync(host, claire));
    }

    [Fact]
    public async Task The_team_changes_the_language_of_the_console_and_it_is_kept_on_its_account()
    {
        await using var host = TeamHost(await postgres.CreateDatabaseAsync());
        var team = await host.SignedInClientAsync(Team);

        var english = await PageAsync(team, "/console/emails");
        var token = await AccountsHost.FormTokenAsync(team, "/console/emails");
        var chosen = await team.PostAsync(new Uri("/culture", UriKind.Relative), new FormUrlEncodedContent(
            [new("__RequestVerificationToken", token), new("culture", "fr"), new("returnUrl", "/console/emails")]), TestContext.Current.CancellationToken);
        var french = await PageAsync(team, "/console/emails");
        var other = await host.SignedInClientAsync(Team);
        var again = await PageAsync(other, "/console");

        Assert.Contains("Platform console", english, StringComparison.Ordinal);
        Assert.Contains("name=\"culture\"", english, StringComparison.Ordinal);
        Assert.Equal("/console/emails", chosen.Headers.Location?.OriginalString);
        Assert.Contains("Console de la plateforme", french, StringComparison.Ordinal);
        Assert.Contains("Serveur d'envoi (SMTP)", french, StringComparison.Ordinal);
        Assert.Contains("Console de la plateforme", again, StringComparison.Ordinal);
    }

    private static AccountsHost TeamHost(string connectionString) => new(connectionString,
        ("Platform:SuperAdmin:Email", Team), ("Platform:SuperAdmin:Password", "horizon-2026"), ("Platform:SuperAdmin:Name", "Équipe Linkivi"));

    private static async Task<Guid?> AccountAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        var accounts = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Linkivi.Accounts.Contracts.IAccountDirectory>(scope.ServiceProvider);
        return (await accounts.FindByEmailAsync(email, TestContext.Current.CancellationToken))?.Id;
    }
}
