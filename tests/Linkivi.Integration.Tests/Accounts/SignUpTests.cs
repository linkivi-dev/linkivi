using Linkivi.Accounts;
using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Accounts;

public class SignUpTests(PostgresFixture postgres)
{
    internal static SignUpRequest Claire(string email = "claire.martin@horizon-sa.test", string organization = "Horizon SA") =>
        new(organization, "Claire Martin", email, "horizon-2026", "fr", "Europe/Zurich");

    [Fact]
    public async Task Sign_up_creates_the_account_its_organization_and_makes_it_owner()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        Assert.Equal(SignUpOutcome.Created, await accounts.SignUpAsync(Claire(), TestContext.Current.CancellationToken));

        var (accountId, _) = host.LastLinkTo("claire.martin@horizon-sa.test");
        var membership = Assert.Single(await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>()
            .ListMembershipsAsync(accountId, TestContext.Current.CancellationToken));
        Assert.Equal(("Horizon SA", MemberRole.Owner), (membership.OrganizationName, membership.Role));
        var email = host.Outbox.LastTo("claire.martin@horizon-sa.test")!;
        Assert.Equal("Confirmez votre adresse pour Linkivi", email.Subject);
        Assert.Contains("https://linkivi.test/verify-email?account=", email.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task E_mailed_links_use_the_configured_public_address_not_the_request_host()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync(), ("Platform:PublicUrl", "https://app.linkivi.test/"));
        await using var scope = host.Request();

        await scope.ServiceProvider.GetRequiredService<AccountService>().SignUpAsync(Claire(), TestContext.Current.CancellationToken);

        Assert.Contains("https://app.linkivi.test/verify-email?account=", host.Outbox.LastTo("claire.martin@horizon-sa.test")!.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_address_with_an_apostrophe_or_an_accent_can_sign_up()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        Assert.Equal(SignUpOutcome.Created, await accounts.SignUpAsync(Claire("jo.o'neil@atlas.test"), TestContext.Current.CancellationToken));
        Assert.Equal(SignUpOutcome.Created, await accounts.SignUpAsync(Claire("élodie@atlas.test", "Atlas"), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("claire.martin@horizon-sa.test")]
    [InlineData("  CLAIRE.Martin@Horizon-SA.test ")]
    public async Task An_address_that_already_has_an_account_is_refused(string again)
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SignUpAsync(Claire(), TestContext.Current.CancellationToken);

        Assert.Equal(SignUpOutcome.EmailTaken, await accounts.SignUpAsync(Claire(again, "Atlas"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task When_the_organization_cannot_be_created_no_account_is_left()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            accounts.SignUpAsync(Claire(organization: new string('x', 101)), TestContext.Current.CancellationToken));

        Assert.Equal(SignUpOutcome.Created, await accounts.SignUpAsync(Claire(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task An_unverified_account_cannot_sign_in_until_the_link_is_opened()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SignUpAsync(Claire(), TestContext.Current.CancellationToken);

        Assert.Equal(SignInOutcome.NotVerified, (await accounts.SignInAsync("claire.martin@horizon-sa.test", "horizon-2026")).Outcome);
        Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync("claire.martin@horizon-sa.test", "wrong-password")).Outcome);

        var (account, code) = host.LastLinkTo("claire.martin@horizon-sa.test");
        Assert.False(await accounts.ConfirmEmailAndSignInAsync(account, "forged"));
        Assert.True(await accounts.ConfirmEmailAndSignInAsync(account, code));
        Assert.False(await accounts.ConfirmEmailAndSignInAsync(account, code));

        var signedIn = await accounts.SignInAsync("claire.martin@horizon-sa.test", "horizon-2026");
        Assert.Equal((SignInOutcome.Success, "fr"), (signedIn.Outcome, signedIn.Language));
    }
}
