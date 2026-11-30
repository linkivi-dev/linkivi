using System.Net;
using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Modularity;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Linkivi.Organizations.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

public class OwnershipTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Marc = "marc@atlas.test";

    [Fact]
    public async Task The_owner_transfers_the_ownership_to_an_administrator_after_typing_their_password()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire, marc, membership) = await TeamAsync(host);
        var owner = await host.SignedInClientAsync(Owner);
        const string path = "/organization/settings?transfer=true";

        var dialog = await PageAsync(owner, path);
        var wrong = await TextAsync(await PostAsync(owner, path, "transfer", ("owner", membership.ToString()), ("password", "wrong-password")));
        var unchanged = await RolesAsync(host, horizon);
        var done = await PostAsync(owner, path, "transfer", ("owner", membership.ToString()), ("password", "horizon-2026"));
        var members = await PageAsync(owner, "/organization/members?done=Transferred");
        var settings = await PageAsync(owner, "/organization/settings");

        Assert.Contains("Seuls les administrateurs actifs sont proposés.", dialog, StringComparison.Ordinal);
        Assert.Contains("Mot de passe incorrect.", wrong, StringComparison.Ordinal);
        Assert.Equal(MemberRole.Owner, unchanged[claire]);
        Assert.Equal("/organization/members?done=Transferred", done.Headers.Location?.PathAndQuery);
        var roles = await RolesAsync(host, horizon);
        Assert.Equal(MemberRole.Admin, roles[claire]);
        Assert.Equal(MemberRole.Owner, roles[marc]);
        Assert.Contains("est maintenant propriétaire de Horizon SA. Votre rôle est maintenant Administrateur.", members, StringComparison.Ordinal);
        Assert.DoesNotContain("Transférer la propriété", settings, StringComparison.Ordinal);
        Assert.Equal("Vous êtes maintenant propriétaire de Horizon SA", host.Outbox.LastTo(Marc)?.Subject);
        var line = await InAsync(host, horizon, db => db.JournalEntries.SingleAsync(e => e.Action == JournalAction.OwnershipTransferred, TestContext.Current.CancellationToken));
        Assert.Equal((claire, marc), (line.ActorId, line.TargetId!.Value));
    }

    [Fact]
    public async Task Without_an_active_administrator_the_transfer_is_explained_and_cannot_be_posted()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, _, membership) = await TeamAsync(host);
        await InAsync(host, horizon, db => db.Memberships.Where(m => m.Id == membership)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.IsActive, false), TestContext.Current.CancellationToken));
        var owner = await host.SignedInClientAsync(Owner);
        var token = await AccountsHost.FormTokenAsync(owner, "/organization/settings");

        var settings = await PageAsync(owner, "/organization/settings?transfer=true");
        var posted = await owner.PostAsync(new Uri("/organization/settings?transfer=true", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "transfer",
            ["__RequestVerificationToken"] = token,
            ["owner"] = membership.ToString(),
            ["password"] = "horizon-2026",
        }), TestContext.Current.CancellationToken);

        Assert.Contains("Pour transférer la propriété, il faut d'abord un administrateur actif.", settings, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, posted.StatusCode);
        Assert.Equal(MemberRole.Admin, (await RolesAsync(host, horizon)).Values.Single(r => r != MemberRole.Owner));
    }

    [Fact]
    public async Task An_administrator_sees_no_ownership_section_and_cannot_post_the_transfer()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire, _, _) = await TeamAsync(host);
        var ownerMembership = await InAsync(host, horizon, db => db.Memberships
            .Where(m => m.AccountId == claire).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken));
        var admin = await host.SignedInClientAsync(Marc);
        await SelectAsync(admin, horizon);
        var token = await AccountsHost.FormTokenAsync(admin, "/organization/settings");

        var settings = await PageAsync(admin, "/organization/settings?transfer=true");
        var posted = await admin.PostAsync(new Uri("/organization/settings?transfer=true", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "transfer",
            ["__RequestVerificationToken"] = token,
            ["owner"] = ownerMembership.ToString(),
            ["password"] = "horizon-2026",
        }), TestContext.Current.CancellationToken);

        Assert.DoesNotContain("Transférer la propriété", settings, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, posted.StatusCode);
        Assert.Equal(MemberRole.Owner, (await RolesAsync(host, horizon))[claire]);
    }

    [Fact]
    public async Task An_administrator_deactivated_meanwhile_cannot_receive_the_ownership()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire, _, membership) = await TeamAsync(host);
        var sophie = await host.VerifiedAccountAsync("sophie@nordic.test", "Nordic");
        await AddMemberAsync(host, horizon, sophie, MemberRole.Admin);
        var owner = await host.SignedInClientAsync(Owner);
        const string path = "/organization/settings?transfer=true";
        var token = await AccountsHost.FormTokenAsync(owner, path);
        await InAsync(host, horizon, db => db.Memberships.Where(m => m.Id == membership)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.IsActive, false), TestContext.Current.CancellationToken));

        var response = await owner.PostAsync(new Uri(path, UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "transfer",
            ["__RequestVerificationToken"] = token,
            ["owner"] = membership.ToString(),
            ["password"] = "horizon-2026",
        }), TestContext.Current.CancellationToken);

        Assert.Contains("Cette personne ne peut plus recevoir la propriété : son accès a changé.", await TextAsync(response), StringComparison.Ordinal);
        Assert.Equal(MemberRole.Owner, (await RolesAsync(host, horizon))[claire]);
    }

    [Fact]
    public async Task The_database_never_holds_two_owners()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, marc, membership) = await TeamAsync(host);

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => InAsync(host, horizon, db => db.Memberships.Where(m => m.Id == membership)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Role, MemberRole.Owner), TestContext.Current.CancellationToken)));
        Assert.Equal(MemberRole.Admin, (await RolesAsync(host, horizon))[marc]);
    }

    [Fact]
    public async Task Wrong_passwords_lock_the_transfer_like_the_sign_in()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire, _, membership) = await TeamAsync(host);
        var owner = await host.SignedInClientAsync(Owner);
        const string path = "/organization/settings?transfer=true";

        var answers = new List<string>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            answers.Add(await TextAsync(await PostAsync(owner, path, "transfer", ("owner", membership.ToString()), ("password", "wrong-password"))));
        }

        var right = await TextAsync(await PostAsync(owner, path, "transfer", ("owner", membership.ToString()), ("password", "horizon-2026")));

        Assert.All(answers[..4], answer => Assert.Contains("Mot de passe incorrect.", answer, StringComparison.Ordinal));
        Assert.Contains("Trop d'essais incorrects.", answers[4], StringComparison.Ordinal);
        Assert.Contains("Trop d'essais incorrects.", right, StringComparison.Ordinal);
        Assert.Equal(MemberRole.Owner, (await RolesAsync(host, horizon))[claire]);
    }

    [Fact]
    public async Task A_target_changed_during_the_transfer_leaves_everything_as_it_was()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, claire, marc, membership) = await TeamAsync(host);
        await using var scope = host.Request();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(horizon);
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        var person = new Owned(new AccountSummary(claire, "Claire Martin", Owner, "fr"), new MembershipSummary(horizon, "Horizon SA", MemberRole.Owner));
        var demoting = new DemotingPassword(() => InAsync(host, horizon, other => other.Memberships.Where(m => m.Id == membership)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.Role, MemberRole.Editor), TestContext.Current.CancellationToken)));
        var service = new OwnershipService(
            db, person, scope.ServiceProvider.GetRequiredService<IAccountDirectory>(), demoting,
            scope.ServiceProvider.GetRequiredService<IOwnershipMailer>(), new JournalWriter(db, person, TimeProvider.System));

        var outcome = await service.TransferAsync(membership, "horizon-2026", TestContext.Current.CancellationToken);

        Assert.Equal(TransferOutcome.TargetChanged, outcome);
        var roles = await RolesAsync(host, horizon);
        Assert.Equal((MemberRole.Owner, MemberRole.Editor), (roles[claire], roles[marc]));
        Assert.Equal(0, await InAsync(host, horizon, other => other.JournalEntries.CountAsync(TestContext.Current.CancellationToken)));
        Assert.DoesNotContain(host.Outbox.Sent, m => m.To == Marc && m.Subject.Contains("propriétaire", StringComparison.Ordinal));
    }

    /// <summary>Accepts the password, but another administrator changes the target at that very moment.</summary>
    private sealed class DemotingPassword(Func<Task<int>> change) : IPasswordConfirmation
    {
        public async Task<PasswordCheck> CheckAsync(Guid accountId, string? password, CancellationToken cancellationToken = default)
        {
            await change();
            return PasswordCheck.Correct;
        }
    }

    private sealed class Owned(AccountSummary account, MembershipSummary organization) : ISignedInPerson
    {
        public AccountSummary? Account => account;

        public IReadOnlyList<MembershipSummary> Memberships => [organization];

        public MembershipSummary? Organization => organization;

        public MembershipSummary? Suspended => null;
    }

    /// <summary>Claire owns Horizon SA; Marc, from Atlas, is one of its administrators.</summary>
    private static async Task<(Guid Horizon, Guid Claire, Guid Marc, Guid MarcMembership)> TeamAsync(AccountsHost host)
    {
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var marc = await host.VerifiedAccountAsync(Marc, "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        return (horizon, claire, marc, await AddMemberAsync(host, horizon, marc, MemberRole.Admin));
    }

    private static Task<Dictionary<Guid, MemberRole>> RolesAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Memberships.ToDictionaryAsync(m => m.AccountId, m => m.Role, TestContext.Current.CancellationToken));
}
