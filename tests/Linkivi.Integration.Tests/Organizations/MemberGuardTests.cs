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

/// <summary>The rules hold in the services themselves, whatever the pages show (rules 9, 13 and 16).</summary>
public class MemberGuardTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";

    [Fact]
    public async Task An_administrator_cannot_change_themselves_the_owner_or_give_the_owner_role()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var marc = await host.VerifiedAccountAsync("marc@atlas.test", "Atlas");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        var marcMembership = await AddMemberAsync(host, horizon, marc, MemberRole.Admin);
        var paulMembership = await AddMemberAsync(host, horizon, paul, MemberRole.Viewer);
        var ownerMembership = await InAsync(host, horizon, db => db.Memberships
            .Where(m => m.Role == MemberRole.Owner).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken));
        await using var scope = host.Request();
        var members = Members(scope, horizon, marc, MemberRole.Admin);
        var cancel = TestContext.Current.CancellationToken;

        Assert.Equal(MemberOutcome.NotAllowed, await members.UpdateAsync(marcMembership, MemberRole.Viewer, true, [], 0, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.DeactivateAsync(marcMembership, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.RemoveAsync(marcMembership, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.UpdateAsync(ownerMembership, MemberRole.Viewer, true, [], 0, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.DeactivateAsync(ownerMembership, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.RemoveAsync(ownerMembership, cancel));
        Assert.Equal(MemberOutcome.NotAllowed, await members.UpdateAsync(paulMembership, MemberRole.Owner, true, [], 0, cancel));
        Assert.Equal(MemberOutcome.NotFound, await members.RemoveAsync(Guid.NewGuid(), cancel));
        var roles = await InAsync(host, horizon, db => db.Memberships.Where(m => m.IsActive).Select(m => m.Role).ToListAsync(cancel));
        Assert.Equal([MemberRole.Owner, MemberRole.Admin, MemberRole.Viewer], roles.Order());
    }

    [Theory]
    [InlineData(MemberRole.Editor)]
    [InlineData(MemberRole.Viewer)]
    public async Task The_member_service_refuses_editors_and_viewers(MemberRole role)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        await AddMemberAsync(host, horizon, paul, role);
        await using var scope = host.Request();
        var members = Members(scope, horizon, paul, role);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => members.ListAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => members.RemoveAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_owner_cannot_resend_or_cancel_an_invitation_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        await host.VerifiedAccountAsync("nora@nordic.test", "Nordic");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        await PostAsync(owner, "/organization/members?invite=true", "invite",
            ("Input.Email", "lucas@horizon-sa.test"), ("Input.Role", "Viewer"), ("Input.Scope", "all"));
        var link = host.LastInvitationTo("lucas@horizon-sa.test");
        var id = await InAsync(host, horizon, db => db.Invitations.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        var nordic = await host.SignedInClientAsync("nora@nordic.test");
        var token = await AccountsHost.FormTokenAsync(nordic, "/");

        var page = await PageAsync(nordic, "/organization/members");
        var responses = new List<HttpStatusCode>();
        foreach (var act in new[] { "resend", "cancel" })
        {
            var response = await nordic.PostAsync(new Uri("/organization/members", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["_handler"] = $"invitation-{id}",
                ["__RequestVerificationToken"] = token,
                ["act"] = act,
            }), TestContext.Current.CancellationToken);
            responses.Add(response.StatusCode);
        }

        Assert.DoesNotContain("lucas@horizon-sa.test", page, StringComparison.Ordinal);
        Assert.All(responses, status => Assert.Equal(HttpStatusCode.BadRequest, status));
        Assert.Equal(link, host.LastInvitationTo("lucas@horizon-sa.test"));
        Assert.Equal(InvitationStatus.Pending, await InAsync(host, horizon, db => db.Invitations.Select(i => i.Status).SingleAsync(TestContext.Current.CancellationToken)));
    }

    private static MemberService Members(AsyncServiceScope scope, Guid organization, Guid account, MemberRole role)
    {
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(organization);
        var person = new Person(new AccountSummary(account, "Marc Dubois", "marc@atlas.test", "fr"), new MembershipSummary(organization, "Horizon SA", role));
        return new MemberService(
            scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>(), new OrganizationAccess(person),
            scope.ServiceProvider.GetRequiredService<IAccountDirectory>(), person,
            new JournalWriter(scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>(), person, TimeProvider.System));
    }

    private sealed class Person(AccountSummary account, MembershipSummary organization) : ISignedInPerson
    {
        public AccountSummary? Account => account;

        public IReadOnlyList<MembershipSummary> Memberships => [organization];

        public MembershipSummary? Organization => organization;

        public MembershipSummary? Suspended => null;
    }
}
