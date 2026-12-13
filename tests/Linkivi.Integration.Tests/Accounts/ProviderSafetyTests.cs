using System.Net;
using Linkivi.Accounts;
using Linkivi.Integrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Accounts.ProviderSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Accounts;

/// <summary>
/// What « Se connecter avec … » must never allow (comptes.md, rules 21 to 23; ADR 0035): entering an account through a password or an identity
/// set by someone else before the address was proven, a second identity of a provider, an answer replayed or sent elsewhere.
/// </summary>
public class ProviderSafetyTests(PostgresFixture postgres)
{
    private const string Claire = "claire.martin@horizon-sa.test";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_account_never_verified_loses_the_password_set_before_when_a_provider_proves_the_address()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<AccountService>().SignUpAsync(SignUpTests.Claire(Claire), Token);
        }

        using var entered = await SignInWithAsync(host.CreateClient(), "google", Claire);

        Assert.Equal("/", Where(entered));
        Assert.True((await AccountAsync(host, Claire))!.EmailConfirmed);
        Assert.False(await HasPasswordAsync(host, Claire));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.SignedInClientAsync(Claire));
    }

    [Fact]
    public async Task An_identity_linked_before_the_address_was_proven_is_removed_when_the_owner_proves_it()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var other = host.CreateClient();
        await SignInWithAsync(other, "github", "someone@example.test", subject: "intruder");
        await CreateSpaceAsync(other, "Horizon SA", Claire);
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<PasswordService>().RequestResetAsync(Claire, Token);
        }

        var (account, code) = host.LastLinkTo(Claire);
        await using (var scope = host.Request())
        {
            Assert.Equal(PasswordOutcome.Done, await scope.ServiceProvider.GetRequiredService<PasswordService>().ResetAsync(account, code, "horizon-2026"));
        }

        using var intruder = await SignInWithAsync(host.CreateClient(), "github", "someone@example.test", subject: "intruder");

        Assert.Empty(await LoginsAsync(host, Claire));
        Assert.Equal("/signup/provider", Where(intruder));
    }

    [Fact]
    public async Task A_second_identity_of_the_same_provider_is_refused()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        await SignInWithAsync(host.CreateClient(), "github", Claire, subject: "personal");

        using var second = await SignInWithAsync(host.CreateClient(), "github", Claire, subject: "work");
        var message = await PageAsync(host.CreateClient(), Where(second));

        Assert.Equal("/login?provider=otheridentity&key=github", Where(second));
        Assert.Contains("already linked to another GitHub account", message, StringComparison.Ordinal);
        Assert.Equal("personal", (await LoginsAsync(host, Claire)).Single().ProviderKey);
    }

    [Fact]
    public async Task An_invitation_waits_for_its_e_mail_when_the_provider_does_not_vouch_for_the_address()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var owner = await host.SignedInClientAsync(Claire);
        await PostAsync(owner, "/organization/members?invite=true", "invite", ("Input.Email", "lucas@horizon-sa.test"),
            ("Input.Role", "Editor"), ("Input.Scope", "all"));

        using var waiting = await SignInWithAsync(host.CreateClient(), "google", "lucas@horizon-sa.test", verified: false);

        Assert.Equal("/login?provider=invitationwaiting&key=google", Where(waiting));
        Assert.Null(await AccountAsync(host, "lucas@horizon-sa.test"));
    }

    [Fact]
    public async Task An_answer_counts_once_only_for_its_provider_and_the_way_back_stays_on_Linkivi()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var client = host.CreateClient();
        var other = host.CreateClient();

        var callback = await CallbackAsync(client, "/login/provider/google?returnUrl=%2F%2Fevil.test");
        using var back = await client.GetAsync(new Uri(callback, UriKind.Relative), Token);
        using var replayed = await client.GetAsync(new Uri(callback, UriKind.Relative), Token);
        var forOther = await CallbackAsync(other, "/login/provider/google");
        using var elsewhere = await other.GetAsync(new Uri(forOther.Replace("/google/", "/github/", StringComparison.Ordinal), UriKind.Relative), Token);
        var cancelling = host.CreateClient();
        var cancelled = (await CallbackAsync(cancelling, "/login/provider/google")).Split("&code=")[0] + "&error=access_denied";
        using var denied = await cancelling.GetAsync(new Uri(cancelled, UriKind.Relative), Token);

        Assert.Equal("/", Where(back));
        Assert.Equal("/account?provider=failed&key=google", Where(replayed));
        Assert.Equal("/login?provider=failed&key=github", Where(elsewhere));
        Assert.Equal("/login", Where(denied));
    }

    private static async Task<string> CallbackAsync(HttpClient client, string start)
    {
        using var fake = await client.GetAsync(new Uri(start, UriKind.Relative), Token);
        var state = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri("http://x" + Where(fake)).Query)["state"].ToString();
        using var allow = await client.GetAsync(
            new Uri($"/login/provider/google/fake/allow?state={Uri.EscapeDataString(state)}&email={Claire}&verified=true", UriKind.Relative), Token);
        return Where(allow);
    }

    [Fact]
    public async Task A_posted_answer_is_posted_again_from_Linkivi_so_the_cookies_come_back()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());

        using var posted = await host.CreateClient().PostAsync(new Uri("/login/provider/google/callback", UriKind.Relative),
            new FormUrlEncodedContent(new Dictionary<string, string> { ["state"] = "s\"1", ["code"] = "c<2>" }), Token);
        var page = await posted.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        Assert.Contains("action=\"/login/provider/google/callback\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"code\" value=\"c&lt;2&gt;\"", page, StringComparison.Ordinal);
        Assert.Contains("name=\"relayed\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("c<2>", page, StringComparison.Ordinal);
    }

    [Fact]
    public void The_fake_providers_are_refused_in_production()
    {
        var production = new ConfigurationBuilder()
            .AddInMemoryCollection([new("environment", "Production"), new(IntegrationsModule.SourceKey, "Fake")]).Build();

        var error = Assert.Throws<InvalidOperationException>(() => new IntegrationsModule().AddServices(new ServiceCollection(), production));

        Assert.Contains("refused in Production", error.Message, StringComparison.Ordinal);
    }
}
