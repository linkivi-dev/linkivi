using System.Net;
using Linkivi.Accounts.Contracts;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

public class MemberTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Paul = "paul@atlas.test";

    [Fact]
    public async Task The_owner_changes_a_role_and_zones_and_a_stale_form_is_refused()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, membership) = await TeamAsync(host, MemberRole.Viewer);
        var siege = await AddZoneAsync(host, horizon, "Siège");
        var accueil = await ZoneOfAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);
        var version = await VersionAsync(host, horizon, membership);
        var path = $"/organization/members?edit={membership}";

        var saved = await PostAsync(owner, path, "edit-member", ("version", version.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Input.Role", "Editor"), ("Input.Scope", "some"), ("zone", accueil.ToString()), ("zone", siege.ToString()));
        var stale = await TextAsync(await PostAsync(owner, path, "edit-member", ("version", version.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ("Input.Role", "Admin"), ("Input.Scope", "all")));
        var stored = await MembershipAsync(host, horizon, membership);

        Assert.Equal("/organization/members?done=Updated", saved.Headers.Location?.PathAndQuery);
        Assert.Contains("Ce membre a changé, rechargez la page.", stale, StringComparison.Ordinal);
        Assert.Equal(MemberRole.Editor, stored.Role);
        Assert.False(stored.AllZones);
        Assert.Equal([accueil, siege], stored.ZoneIds.Order());
        Assert.Equal(1, await InAsync(host, horizon, db => db.JournalEntries.CountAsync(e => e.Action == JournalAction.MemberChanged, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_deactivated_member_is_told_their_access_is_suspended_until_reactivated_then_removal_is_final()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, paul, membership) = await TeamAsync(host, MemberRole.Editor);
        var owner = await host.SignedInClientAsync(Owner);
        var member = await host.SignedInClientAsync(Paul);

        var deactivated = await PostAsync(owner, $"/organization/members?deactivate={membership}", "deactivate-member");
        var suspended = await PageAsync(member, "/organizations");
        var listed = await PageAsync(owner, "/organization/members");
        var reactivated = await PostAsync(owner, $"/organization/members?reactivate={membership}", "reactivate-member");
        var back = await PageAsync(member, "/organization/zones");
        var removed = await PostAsync(owner, $"/organization/members?remove={membership}", "remove-member");

        Assert.Equal("/organization/members?done=Deactivated", deactivated.Headers.Location?.PathAndQuery);
        Assert.Contains("Votre accès est suspendu", suspended, StringComparison.Ordinal);
        Assert.Contains("Désactivé", listed, StringComparison.Ordinal);
        Assert.Equal("/organization/members?done=Reactivated", reactivated.Headers.Location?.PathAndQuery);
        Assert.Contains("Dans Horizon SA, vous êtes Éditeur. Vous voyez les zones Accueil.", back, StringComparison.Ordinal);
        Assert.Equal("/organization/members?done=Removed", removed.Headers.Location?.PathAndQuery);
        Assert.Null(await MembershipOfAsync(host, paul));
        Assert.DoesNotContain(Paul, await PageAsync(owner, "/organization/members"), StringComparison.Ordinal);
        await using var scope = host.Request();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IAccountDirectory>().FindByEmailAsync(Paul, TestContext.Current.CancellationToken));
        Assert.Contains("a retiré Claire Martin", await PageAsync(owner, "/organization/journal"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_administrator_cannot_change_themselves_or_the_owner()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, membership) = await TeamAsync(host, MemberRole.Admin);
        var ownerMembership = await InAsync(host, horizon, db => db.Memberships
            .Where(m => m.Role == MemberRole.Owner).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken));
        var admin = await host.SignedInClientAsync(Paul);
        var token = await AccountsHost.FormTokenAsync(admin, "/organization/members");

        var list = await PageAsync(admin, "/organization/members");
        var self = await PageAsync(admin, $"/organization/members?edit={membership}");
        var ownerDialog = await PageAsync(admin, $"/organization/members?remove={ownerMembership}");
        var posted = await admin.PostAsync(new Uri($"/organization/members?remove={ownerMembership}", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["_handler"] = "remove-member", ["__RequestVerificationToken"] = token }), TestContext.Current.CancellationToken);

        Assert.Contains("Votre rôle", list, StringComparison.Ordinal);
        Assert.Contains("Membre introuvable", self, StringComparison.Ordinal);
        Assert.Contains("Membre introuvable", ownerDialog, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, posted.StatusCode);
        Assert.Equal(2, await InAsync(host, horizon, db => db.Memberships.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(MemberRole.Editor)]
    [InlineData(MemberRole.Viewer)]
    public async Task Editors_and_viewers_cannot_invite_or_change_members(MemberRole role)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, _) = await TeamAsync(host, role);
        var ownerMembership = await InAsync(host, horizon, db => db.Memberships
            .Where(m => m.Role == MemberRole.Owner).Select(m => m.Id).SingleAsync(TestContext.Current.CancellationToken));
        var client = await host.SignedInClientAsync(Paul);
        var token = await AccountsHost.FormTokenAsync(client, "/");

        var page = await PageAsync(client, "/organization/members?invite=true");
        var invite = await client.PostAsync(new Uri("/organization/members?invite=true", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "invite",
            ["__RequestVerificationToken"] = token,
            ["Input.Email"] = "ines@horizon-sa.test",
            ["Input.Role"] = "Admin",
            ["Input.Scope"] = "all",
        }), TestContext.Current.CancellationToken);
        var deactivate = await client.PostAsync(new Uri($"/organization/members?deactivate={ownerMembership}", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["_handler"] = "deactivate-member", ["__RequestVerificationToken"] = token }), TestContext.Current.CancellationToken);

        Assert.Contains("Cette page est réservée aux administrateurs", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invite.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);
        Assert.Equal(0, await InAsync(host, horizon, db => db.Invitations.CountAsync(TestContext.Current.CancellationToken)));
        Assert.True((await MembershipAsync(host, horizon, ownerMembership)).IsActive);
    }

    [Fact]
    public async Task Deleting_a_zone_warns_who_loses_it_and_takes_it_out_of_their_access()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, membership) = await TeamAsync(host, MemberRole.Editor);
        var accueil = await ZoneOfAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);

        var dialog = await PageAsync(owner, $"/organization/zones?delete={accueil}");
        await PostAsync(owner, $"/organization/zones?delete={accueil}", "delete-zone");
        var members = await PageAsync(owner, "/organization/members");

        Assert.Contains("Ces membres n'y auront plus accès : Claire Martin.", dialog, StringComparison.Ordinal);
        Assert.Contains("Claire Martin ne verra plus aucun écran.", dialog, StringComparison.Ordinal);
        Assert.Empty((await MembershipAsync(host, horizon, membership)).ZoneIds);
        Assert.Contains("Claire Martin ne voit plus aucun écran.", members, StringComparison.Ordinal);
        Assert.Contains("Aucune zone", members, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_owner_cannot_reach_a_member_of_another_organization()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var (horizon, _, membership) = await TeamAsync(host, MemberRole.Editor);
        await host.VerifiedAccountAsync("nora@nordic.test", "Nordic");
        var nordic = await host.SignedInClientAsync("nora@nordic.test");
        var token = await AccountsHost.FormTokenAsync(nordic, "/");

        var dialog = await PageAsync(nordic, $"/organization/members?edit={membership}");
        var list = await PageAsync(nordic, "/organization/members");
        var removed = await nordic.PostAsync(new Uri($"/organization/members?remove={membership}", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["_handler"] = "remove-member", ["__RequestVerificationToken"] = token }), TestContext.Current.CancellationToken);

        Assert.Contains("Membre introuvable", dialog, StringComparison.Ordinal);
        Assert.DoesNotContain(Paul, list, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, removed.StatusCode);
        Assert.True((await MembershipAsync(host, horizon, membership)).IsActive);
    }

    /// <summary>Claire owns Horizon SA with a zone « Accueil »; Paul, from Atlas, joins it limited to that zone.</summary>
    private static async Task<(Guid Horizon, Guid Paul, Guid Membership)> TeamAsync(AccountsHost host, MemberRole role)
    {
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var paul = await host.VerifiedAccountAsync(Paul, "Atlas");
        var horizon = await OrganizationOfAsync(host, claire);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var membership = role == MemberRole.Admin
            ? await AddMemberAsync(host, horizon, paul, role)
            : await AddMemberAsync(host, horizon, paul, role, accueil);
        return (horizon, paul, membership);
    }

    private static Task<Guid> ZoneOfAsync(AccountsHost host, Guid organization, string name) =>
        InAsync(host, organization, db => db.Zones.Where(z => z.Name == name).Select(z => z.Id).SingleAsync(TestContext.Current.CancellationToken));

    private static Task<Membership> MembershipAsync(AccountsHost host, Guid organization, Guid id) =>
        InAsync(host, organization, db => db.Memberships.SingleAsync(m => m.Id == id, TestContext.Current.CancellationToken));

    private static Task<uint> VersionAsync(AccountsHost host, Guid organization, Guid id) =>
        InAsync(host, organization, db => db.Memberships.Where(m => m.Id == id).Select(m => m.Version).SingleAsync(TestContext.Current.CancellationToken));
}
