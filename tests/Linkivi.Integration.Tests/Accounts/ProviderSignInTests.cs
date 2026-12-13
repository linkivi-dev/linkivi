using System.Net;
using Linkivi.Organizations.Contracts;
using static Linkivi.Integration.Tests.Accounts.ProviderSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Accounts;

/// <summary>« Se connecter avec … » with the fake providers (comptes.md, rules 19 to 22 and 25; ADR 0035).</summary>
public class ProviderSignInTests(PostgresFixture postgres)
{
    private const string Claire = "claire.martin@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_sign_in_page_shows_a_button_per_plugged_provider_in_order_and_none_without()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await using var bare = new AccountsHost(await postgres.CreateDatabaseAsync());

        var page = await PageAsync(host.CreateClient(), "/login");
        var none = await PageAsync(bare.CreateClient(), "/login");

        Assert.True(page.IndexOf("data-provider=\"google\"", StringComparison.Ordinal) < page.IndexOf("data-provider=\"github\"", StringComparison.Ordinal));
        Assert.Contains("Sign in with Google", page, StringComparison.Ordinal);
        Assert.Equal(2, page.Split("data-provider=", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("data-provider=", none, StringComparison.Ordinal);
        Assert.DoesNotContain("auth-or", none, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_address_names_its_company_and_gets_a_verified_space_it_owns()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();

        using var back = await SignInWithAsync(client, "google", Claire, name: "Claire Martin");
        var page = await PageAsync(client, Where(back));
        Assert.Null(await AccountAsync(host, Claire));
        using var created = await CreateSpaceAsync(client, "Horizon SA", Claire);
        var account = await AccountAsync(host, Claire);
        var membership = await MembershipOfAsync(host, account!.Id);
        var logins = await LoginsAsync(host, Claire);
        using var home = await client.GetAsync(new Uri("/", UriKind.Relative), Token);
        using var again = await SignInWithAsync(host.CreateClient(), "google", Claire);

        Assert.Equal("/signup/provider", Where(back));
        Assert.Contains("Your company's name", page, StringComparison.Ordinal);
        Assert.Contains("Signed in with Google", page, StringComparison.Ordinal);
        Assert.Equal("/", Where(created));
        Assert.True(account.EmailConfirmed);
        Assert.False(await HasPasswordAsync(host, Claire));
        Assert.Equal(("Horizon SA", MemberRole.Owner), (membership!.OrganizationName, membership.Role));
        Assert.Equal(("google", "fake-" + Claire, Claire), (logins.Single().LoginProvider, logins.Single().ProviderKey, logins.Single().ProviderDisplayName));
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Equal("/", Where(again));
    }

    [Fact]
    public async Task Leaving_the_company_page_creates_nothing_and_another_address_must_be_verified()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();

        using var back = await SignInWithAsync(client, "google", Claire);
        using var other = await CreateSpaceAsync(client, "Horizon SA", "claire@horizon-sa.test");
        var account = await AccountAsync(host, "claire@horizon-sa.test");
        using var unverified = await SignInWithAsync(host.CreateClient(), "google", Claire);

        Assert.Null(await AccountAsync(host, Claire));
        Assert.StartsWith("/signup/check-inbox", Where(other), StringComparison.Ordinal);
        Assert.False(account!.EmailConfirmed);
        Assert.NotNull(host.Outbox.LastTo("claire@horizon-sa.test"));
        Assert.Equal("/login?provider=notverified&key=google", Where(unverified));
    }

    [Fact]
    public async Task An_address_of_an_account_is_linked_only_when_the_provider_vouches_for_it()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");

        using var refused = await SignInWithAsync(host.CreateClient(), "github", Claire, verified: false);
        var message = await PageAsync(host.CreateClient(), Where(refused));
        var unlinked = await LoginsAsync(host, Claire);
        using var linked = await SignInWithAsync(host.CreateClient(), "google", Claire, verified: true);

        Assert.Equal("/login?provider=unverified&key=github", Where(refused));
        Assert.Contains("A Linkivi account already uses this address. Sign in with your password (or « Forgot password » if you have none), then link your GitHub account in My account.", message,
            StringComparison.Ordinal);
        Assert.Empty(unlinked);
        Assert.Equal("/", Where(linked));
        Assert.Equal("google", (await LoginsAsync(host, Claire)).Single().LoginProvider);
        Assert.True(await HasPasswordAsync(host, Claire));
    }

    [Fact]
    public async Task A_pending_invitation_is_accepted_instead_of_creating_a_space()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var ownerId = await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var owner = await host.SignedInClientAsync(Claire);
        await PostAsync(owner, "/organization/members?invite=true", "invite", ("Input.Email", "lucas@horizon-sa.test"), ("Input.Role", "Editor"),
            ("Input.Scope", "all"));

        using var joined = await SignInWithAsync(host.CreateClient(), "google", "lucas@horizon-sa.test");
        var lucas = await AccountAsync(host, "lucas@horizon-sa.test");
        var membership = await MembershipOfAsync(host, lucas!.Id);

        Assert.Equal("/", Where(joined));
        Assert.Equal((await OrganizationOfAsync(host, ownerId), MemberRole.Editor), (membership!.OrganizationId, membership.Role));
    }

    [Fact]
    public async Task The_Linkivi_team_signs_in_only_with_its_password_and_an_address_is_needed()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());

        using var team = await SignInWithAsync(host.CreateClient(), "google", Team);
        using var cancelled = await host.CreateClient().GetAsync(new Uri("/login/provider/google/callback?state=forged&code=x", UriKind.Relative), Token);
        using var unplugged = await host.CreateClient().GetAsync(new Uri("/login/provider/apple", UriKind.Relative), Token);

        Assert.Equal("/login?provider=superadmin&key=google", Where(team));
        Assert.Empty(await LoginsAsync(host, Team));
        Assert.Equal("/login?provider=failed&key=google", Where(cancelled));
        Assert.Equal("/login?provider=failed&key=apple", Where(unplugged));
    }
}
