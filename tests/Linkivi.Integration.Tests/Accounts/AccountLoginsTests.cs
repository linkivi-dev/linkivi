using Linkivi.Accounts;
using Linkivi.Accounts.Providers;
using Microsoft.Extensions.DependencyInjection;
using static Linkivi.Integration.Tests.Accounts.ProviderSteps;
using static Linkivi.Integration.Tests.Integrations.IntegrationSteps;
using static Linkivi.Integration.Tests.Organizations.OrganizationSteps;

namespace Linkivi.Integration.Tests.Accounts;

/// <summary>Mon compte › Connexion (comptes.md, rules 23 and 24): link, remove, never the last way to sign in.</summary>
public class AccountLoginsTests(PostgresFixture postgres)
{
    private const string Claire = "claire.martin@horizon-sa.test";

    [Fact]
    public async Task A_person_links_then_removes_a_provider_and_stays_signed_in()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var id = await host.VerifiedAccountAsync(Claire, "Horizon SA");
        var client = await host.SignedInClientAsync(Claire);

        using var linked = await SignInWithAsync(client, "github", "claire.perso@example.test", verified: false, link: true);
        var page = await PageAsync(client, Where(linked));
        var methods = await ListAsync(host, id);
        using var removed = await PostAsync(client, "/account", "remove-github");
        var after = await ListAsync(host, id);

        Assert.Equal("/account?provider=linked&key=github", Where(linked));
        Assert.Contains("Compte GitHub lié. Vous pouvez vous connecter avec.", page, StringComparison.Ordinal);
        Assert.Contains("claire.perso@example.test", page, StringComparison.Ordinal);
        Assert.Equal([("github", true), ("google", false)], methods.Providers.Select(p => (p.Key, p.Linked)));
        Assert.True(methods.Providers.Single(p => p.Linked).CanRemove);
        Assert.Equal("/account?provider=removed&key=github", Where(removed));
        Assert.DoesNotContain(after.Providers, p => p.Linked);
    }

    [Fact]
    public async Task An_identity_linked_to_another_account_is_refused()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        await host.VerifiedAccountAsync(Claire, "Horizon SA");
        await host.VerifiedAccountAsync("paul@atlas.test", "Atlas");
        await SignInWithAsync(host.CreateClient(), "google", Claire);
        var paul = await host.SignedInClientAsync("paul@atlas.test");

        using var taken = await SignInWithAsync(paul, "google", Claire, link: true);

        Assert.Equal("/account?provider=taken&key=google", Where(taken));
        Assert.Empty(await LoginsAsync(host, "paul@atlas.test"));
    }

    [Fact]
    public async Task The_last_way_to_sign_in_cannot_be_removed_until_a_password_is_chosen()
    {
        await using var host = ProviderHost(await postgres.CreateDatabaseAsync());
        var client = host.CreateClient();
        await SignInWithAsync(client, "google", Claire);
        await CreateSpaceAsync(client, "Horizon SA", Claire);
        var id = (await AccountAsync(host, Claire))!.Id;

        var page = await PageAsync(client, "/account");
        var refused = await RemoveAsync(host, id, "google");
        await using (var scope = host.Request())
        {
            await scope.ServiceProvider.GetRequiredService<PasswordService>().RequestResetAsync(Claire, TestContext.Current.CancellationToken);
        }

        var (account, code) = host.LastLinkTo(Claire);
        await using (var scope = host.Request())
        {
            Assert.Equal(PasswordOutcome.Done, await scope.ServiceProvider.GetRequiredService<PasswordService>().ResetAsync(account, code, "horizon-2026"));
        }

        var removed = await RemoveAsync(host, id, "google");

        Assert.Contains("Choose a password", page, StringComparison.Ordinal);
        Assert.Contains("It is your only way to sign in.", page, StringComparison.Ordinal);
        Assert.Equal(RemoveOutcome.LastWay, refused);
        Assert.Equal(RemoveOutcome.Removed, removed);
        Assert.True(await HasPasswordAsync(host, Claire));
    }

    private static async Task<SignInMethods> ListAsync(AccountsHost host, Guid id)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<AccountLogins>().ListAsync(id, TestContext.Current.CancellationToken);
    }

    private static async Task<RemoveOutcome> RemoveAsync(AccountsHost host, Guid id, string key)
    {
        await using var scope = host.Request();
        return await scope.ServiceProvider.GetRequiredService<AccountLogins>().RemoveAsync(id, key, TestContext.Current.CancellationToken);
    }
}
