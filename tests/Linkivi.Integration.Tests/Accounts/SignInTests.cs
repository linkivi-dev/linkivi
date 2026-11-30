using Linkivi.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integration.Tests.Accounts;

public class SignInTests(PostgresFixture postgres)
{
    private const string Email = "claire.martin@horizon-sa.test";

    [Fact]
    public async Task An_unknown_address_gets_the_same_answer_as_a_wrong_password()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        await VerifyAccountAsync(host, scope);
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync("nobody@horizon-sa.test", "horizon-2026")).Outcome);
        Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync(Email, "wrong-password")).Outcome);
    }

    [Fact]
    public async Task Five_failures_lock_the_account_for_fifteen_minutes()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        await VerifyAccountAsync(host, scope);
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync(Email, "wrong-password")).Outcome);
        }

        var fifth = await accounts.SignInAsync(Email, "wrong-password");
        var withRightPassword = await accounts.SignInAsync(Email, "horizon-2026");

        Assert.Equal(SignInOutcome.LockedOut, fifth.Outcome);
        Assert.Equal(SignInOutcome.LockedOut, withRightPassword.Outcome);
        Assert.InRange(withRightPassword.RetryAfter!.Value, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task An_unknown_address_is_locked_like_a_known_one()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync("nobody@horizon-sa.test", "wrong-password")).Outcome);
        }

        var fifth = await accounts.SignInAsync(" NOBODY@horizon-sa.test", "wrong-password");
        Assert.Equal(SignInOutcome.LockedOut, fifth.Outcome);
        Assert.InRange(fifth.RetryAfter!.Value, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task Guessing_the_password_of_an_unverified_account_also_locks_it()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SignUpAsync(SignUpTests.Claire(Email), TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync(Email, "wrong-password")).Outcome);
        }

        Assert.Equal(SignInOutcome.LockedOut, (await accounts.SignInAsync(Email, "wrong-password")).Outcome);
        Assert.Equal(SignInOutcome.LockedOut, (await accounts.SignInAsync(Email, "horizon-2026")).Outcome);
    }

    [Fact]
    public async Task A_reset_link_works_once_unlocks_the_account_and_replaces_the_password()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        await VerifyAccountAsync(host, scope);
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        var passwords = scope.ServiceProvider.GetRequiredService<PasswordService>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await accounts.SignInAsync(Email, "wrong-password");
        }

        await passwords.RequestResetAsync(" Claire.Martin@horizon-sa.test ", TestContext.Current.CancellationToken);
        var (account, code) = host.LastLinkTo(Email);

        Assert.Equal(PasswordOutcome.Done, await passwords.ResetAsync(account, code, "nouveau-2026"));
        Assert.Equal(PasswordOutcome.InvalidLink, await passwords.ResetAsync(account, code, "encore-2026"));
        Assert.Equal(SignInOutcome.Invalid, (await accounts.SignInAsync(Email, "horizon-2026")).Outcome);
        Assert.Equal(SignInOutcome.Success, (await accounts.SignInAsync(Email, "nouveau-2026")).Outcome);
    }

    [Fact]
    public async Task A_reset_request_for_an_unknown_address_sends_nothing()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();

        await scope.ServiceProvider.GetRequiredService<PasswordService>()
            .RequestResetAsync("nobody@horizon-sa.test", TestContext.Current.CancellationToken);

        Assert.Empty(host.Outbox.Sent);
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one()
    {
        await using var host = new AccountsHost(await postgres.CreateDatabaseAsync());
        await using var scope = host.Request();
        await VerifyAccountAsync(host, scope);
        var passwords = scope.ServiceProvider.GetRequiredService<PasswordService>();
        var (account, _) = host.LastLinkTo(Email);

        Assert.Equal(PasswordOutcome.WrongPassword, await passwords.ChangeAsync(account, "wrong-password", "nouveau-2026"));
        Assert.Equal(PasswordOutcome.Rejected, await passwords.ChangeAsync(account, "horizon-2026", "court"));
        Assert.Equal(PasswordOutcome.Done, await passwords.ChangeAsync(account, "horizon-2026", "nouveau-2026"));
    }

    [Fact]
    public async Task The_server_variables_create_the_super_administrator_who_keeps_the_first_browser_language()
    {
        await using var host = new AccountsHost(
            await postgres.CreateDatabaseAsync(),
            ("Platform:SuperAdmin:Email", "admin@linkivi.test"),
            ("Platform:SuperAdmin:Password", "plateforme-2026"));
        await using var scope = host.Request();

        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();

        var first = await accounts.SignInAsync("admin@linkivi.test", "plateforme-2026", browserLanguage: "fr");
        var second = await accounts.SignInAsync("admin@linkivi.test", "plateforme-2026", browserLanguage: "en");

        Assert.Equal((SignInOutcome.Success, "fr"), (first.Outcome, first.Language));
        Assert.Equal("fr", second.Language);
    }

    private static async Task VerifyAccountAsync(AccountsHost host, AsyncServiceScope scope)
    {
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.SignUpAsync(SignUpTests.Claire(Email), TestContext.Current.CancellationToken);
        var (account, code) = host.LastLinkTo(Email);
        await accounts.ConfirmEmailAndSignInAsync(account, code);
    }
}
