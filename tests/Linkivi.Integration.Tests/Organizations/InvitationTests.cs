using System.Net;
using Linkivi.Accounts;
using Linkivi.Accounts.Data;
using Linkivi.Integration.Tests.Accounts;
using Linkivi.Organizations;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Organizations;

public class InvitationTests(PostgresFixture postgres)
{
    private const string Owner = "claire@horizon-sa.test";
    private const string Lucas = "lucas@horizon-sa.test";

    [Fact]
    public async Task An_invited_person_creates_an_account_and_lands_in_the_organization_with_the_given_access()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var accueil = await AddZoneAsync(host, horizon, "Accueil");
        var owner = await host.SignedInClientAsync(Owner);

        var sent = await InviteAsync(owner, " Lucas@Horizon-SA.test ", "Editor", accueil);
        var link = host.LastInvitationTo(Lucas);
        var lucas = host.CreateClient();
        var invitation = await PageAsync(lucas, link);
        var joined = await PostAsync(lucas, link, "create-join", ("Input.Name", "Lucas Bernard"), ("Input.Password", "horizon-2026"));
        var reserved = await PageAsync(lucas, "/organization/zones");
        var members = await PageAsync(owner, "/organization/members");
        var usedAgain = await PageAsync(host.CreateClient(), link);

        Assert.Equal("/organization/members?done=Invited", sent.Headers.Location?.PathAndQuery);
        Assert.Contains("Join Horizon SA", invitation, StringComparison.Ordinal);
        Assert.Contains("Claire Martin invites you as", invitation, StringComparison.Ordinal);
        Assert.Contains("for: Accueil.", invitation, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        Assert.Contains("In Horizon SA, you are Editor. You see the zones Accueil.", reserved, StringComparison.Ordinal);
        Assert.Contains("Lucas Bernard", members, StringComparison.Ordinal);
        Assert.DoesNotContain("Invitations en attente", members, StringComparison.Ordinal);
        Assert.Contains("Invitation already used", usedAgain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_person_with_an_account_signs_in_to_join_and_a_wrong_password_counts()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, "paul@atlas.test", "Viewer");
        var link = host.LastInvitationTo("paul@atlas.test");
        var paul = await LoneAccountAsync(host, "paul@atlas.test");
        var browser = host.CreateClient();

        var page = await PageAsync(browser, link);
        var refused = await PostAsync(browser, link, "sign-in-join", ("Input.Password", "wrong-password"));
        var joined = await PostAsync(browser, link, "sign-in-join", ("Input.Password", "horizon-2026"));

        Assert.Contains("You already have a Linkivi account. Sign in to join Horizon SA as", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        var horizon = await OrganizationOfAsync(host, claire);
        var membership = await MembershipOfAsync(host, paul);
        Assert.Equal((horizon, MemberRole.Viewer), (membership!.OrganizationId, membership.Role));
    }

    [Fact]
    public async Task Someone_signed_in_with_another_address_is_told_and_the_right_account_joins_in_one_click()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        await host.VerifiedAccountAsync("julien@atlas.test", "Atlas");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, "paul@nordic.test", "Admin");
        var link = host.LastInvitationTo("paul@nordic.test");
        var paul = await LoneAccountAsync(host, "paul@nordic.test");

        var julien = await PageAsync(await host.SignedInClientAsync("julien@atlas.test"), link);
        var paulClient = await host.SignedInClientAsync("paul@nordic.test");
        var joined = await PostAsync(paulClient, link, "join");

        Assert.Contains("Cette invitation n'est pas pour ce compte", julien, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        var membership = await MembershipOfAsync(host, paul);
        Assert.Equal(("Horizon SA", MemberRole.Admin), (membership!.OrganizationName, membership.Role));
    }

    [Fact]
    public async Task An_invitation_is_refused_for_a_member_a_pending_address_a_bad_address_or_no_zone()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");

        var member = await TextAsync(await InviteAsync(owner, Owner.ToUpperInvariant(), "Viewer"));
        var pending = await TextAsync(await InviteAsync(owner, Lucas, "Viewer"));
        var invalid = await TextAsync(await InviteAsync(owner, "lucas@", "Viewer"));
        var noZone = await TextAsync(await PostAsync(owner, "/organization/members?invite=true", "invite",
            ("Input.Email", "ines@horizon-sa.test"), ("Input.Role", "Viewer"), ("Input.Scope", "some")));

        Assert.Contains("CLAIRE@HORIZON-SA.TEST est déjà membre de Horizon SA.", member, StringComparison.Ordinal);
        Assert.Contains("Cette adresse est déjà invitée.", pending, StringComparison.Ordinal);
        Assert.Contains("Saisissez une adresse e-mail valide.", invalid, StringComparison.Ordinal);
        Assert.Contains("Cochez au moins une zone.", noZone, StringComparison.Ordinal);
        Assert.Single(host.Outbox.Sent, m => m.To == Lucas);
    }

    [Fact]
    public async Task An_expired_invitation_stays_listed_and_a_new_invitation_replaces_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");
        var oldLink = host.LastInvitationTo(Lucas);
        await ExpireAsync(host, horizon);

        var listed = await PageAsync(owner, "/organization/members");
        var expired = await PageAsync(host.CreateClient(), oldLink);
        var again = await InviteAsync(owner, Lucas, "Viewer");
        var invitations = await InAsync(host, horizon, db => db.Invitations.ToListAsync(TestContext.Current.CancellationToken));

        Assert.Contains("Expirée le", listed, StringComparison.Ordinal);
        Assert.Contains("Invitation expired", expired, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        var invitation = Assert.Single(invitations);
        Assert.Equal(MemberRole.Viewer, invitation.Role);
        Assert.True(invitation.ExpiresAt > DateTimeOffset.UtcNow.AddDays(6));
        Assert.Contains("Link not valid", await PageAsync(host.CreateClient(), oldLink), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resending_gives_a_new_link_and_cancelling_closes_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");
        var first = host.LastInvitationTo(Lucas);
        var id = await InAsync(host, horizon, db => db.Invitations.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));

        var resent = await PostAsync(owner, "/organization/members", $"invitation-{id}", ("act", "resend"));
        var second = host.LastInvitationTo(Lucas);
        var cancelled = await PostAsync(owner, "/organization/members", $"invitation-{id}", ("act", "cancel"));

        Assert.Equal("/organization/members?done=Resent", resent.Headers.Location?.PathAndQuery);
        Assert.NotEqual(first, second);
        Assert.Contains("Link not valid", await PageAsync(host.CreateClient(), first), StringComparison.Ordinal);
        Assert.Equal("/organization/members?done=Cancelled", cancelled.Headers.Location?.PathAndQuery);
        Assert.Contains("Invitation cancelled", await PageAsync(host.CreateClient(), second), StringComparison.Ordinal);
        Assert.DoesNotContain("Invitations en attente", await PageAsync(owner, "/organization/members"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_link_with_a_wrong_code_shows_nothing_about_the_invitation()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");
        var link = host.LastInvitationTo(Lucas);
        var forged = link[..link.IndexOf("code=", StringComparison.Ordinal)] + "code=forged";

        var page = await PageAsync(host.CreateClient(), forged);

        Assert.Contains("Link not valid", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Horizon SA", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_who_never_confirmed_their_address_joins_with_their_password_and_the_link_confirms_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");
        var link = host.LastInvitationTo(Lucas);
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<AccountService>()
                .SignUpAsync(SignUpTests.Claire(Lucas, "Atlas"), TestContext.Current.CancellationToken);
            var lucas = host.LastLinkTo(Lucas).Account;
            await scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>().Memberships.IgnoreQueryFilters()
                .Where(m => m.AccountId == lucas).ExecuteDeleteAsync(TestContext.Current.CancellationToken);
        }

        var browser = host.CreateClient();

        var refused = await PostAsync(browser, link, "sign-in-join", ("Input.Password", "wrong-password"));
        var stillUnverified = await ConfirmedAsync(host, Lucas);
        var joined = await PostAsync(browser, link, "sign-in-join", ("Input.Password", "horizon-2026"));

        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.False(stillUnverified);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        Assert.True(await ConfirmedAsync(host, Lucas));
        await host.SignedInClientAsync(Lucas);
    }

    [Fact]
    public async Task When_an_address_got_too_many_e_mails_the_last_link_keeps_working_and_the_page_says_so()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        var claire = await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var horizon = await OrganizationOfAsync(host, claire);
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, Lucas, "Editor");
        var id = await InAsync(host, horizon, db => db.Invitations.Select(i => i.Id).SingleAsync(TestContext.Current.CancellationToken));
        await PostAsync(owner, "/organization/members", $"invitation-{id}", ("act", "resend"));
        await PostAsync(owner, "/organization/members", $"invitation-{id}", ("act", "resend"));
        var last = host.LastInvitationTo(Lucas);

        var refused = await TextAsync(await PostAsync(owner, "/organization/members", $"invitation-{id}", ("act", "resend")));

        Assert.Contains("Cette adresse a reçu trop d'e-mails ces derniers temps.", refused, StringComparison.Ordinal);
        Assert.Equal(3, host.Outbox.Sent.Count(m => m.To == Lucas));
        Assert.Equal(
            [JournalAction.Invited],
            await InAsync(host, horizon, db => db.JournalEntries.Select(e => e.Action).ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Contains("Join Horizon SA", await PageAsync(host.CreateClient(), last), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_invitation_is_accepted_once_even_if_sent_twice()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await InviteAsync(owner, "paul@atlas.test", "Viewer");
        var query = QueryHelpers.ParseQuery(new Uri("https://linkivi.test" + host.LastInvitationTo("paul@atlas.test")).Query);
        var paul = await LoneAccountAsync(host, "paul@atlas.test");
        var id = Guid.Parse(query["id"]!);
        string code = query["code"]!;
        await using var scope = host.Request();
        var invitations = scope.ServiceProvider.GetRequiredService<IInvitations>();

        var first = await invitations.AcceptAsync(id, code, paul, TestContext.Current.CancellationToken);
        var second = await invitations.AcceptAsync(id, code, paul, TestContext.Current.CancellationToken);

        Assert.Equal(InvitationAcceptance.Accepted, first);
        Assert.Equal(InvitationAcceptance.Invalid, second);
        Assert.NotNull(await MembershipOfAsync(host, paul));
    }

    [Fact]
    public async Task An_address_whose_account_belongs_to_another_company_is_not_invited_and_cannot_join_later()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Owner, "Horizon SA");
        var owner = await host.SignedInClientAsync(Owner);
        await host.VerifiedAccountAsync("julien@atlas.test", "Atlas");
        await InviteAsync(owner, "paul@nordic.test", "Editor");
        var link = host.LastInvitationTo("paul@nordic.test");
        var paul = await host.VerifiedAccountAsync("paul@nordic.test", "Nordic");

        var refused = await TextAsync(await InviteAsync(owner, "julien@atlas.test", "Editor"));
        var joining = await TextAsync(await PostAsync(await host.SignedInClientAsync("paul@nordic.test"), link, "join"));

        Assert.Contains("Cette adresse a déjà un compte Linkivi. Un compte ne peut appartenir qu'à une seule entreprise", refused, StringComparison.Ordinal);
        Assert.Contains("Votre compte appartient déjà à une autre entreprise.", joining, StringComparison.Ordinal);
        Assert.Equal("Nordic", (await MembershipOfAsync(host, paul))!.OrganizationName);
    }

    private static async Task<bool> ConfirmedAsync(AccountsHost host, string email)
    {
        await using var scope = host.Request();
        var account = await scope.ServiceProvider.GetRequiredService<UserManager<Account>>().FindByEmailAsync(email);
        return account!.EmailConfirmed;
    }

    private static Task<HttpResponseMessage> InviteAsync(HttpClient client, string email, string role, params Guid[] zones)
    {
        var fields = new List<(string, string)> { ("Input.Email", email), ("Input.Role", role), ("Input.Scope", zones.Length == 0 ? "all" : "some") };
        fields.AddRange(zones.Select(z => ("zone", z.ToString())));
        return PostAsync(client, "/organization/members?invite=true", "invite", [.. fields]);
    }

    private static Task<int> ExpireAsync(AccountsHost host, Guid organization) =>
        InAsync(host, organization, db => db.Invitations.ExecuteUpdateAsync(
            u => u.SetProperty(i => i.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)), TestContext.Current.CancellationToken));
}
