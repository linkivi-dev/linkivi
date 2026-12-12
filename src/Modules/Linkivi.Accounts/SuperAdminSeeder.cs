using Linkivi.Accounts.Data;
using Linkivi.Ui;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Linkivi.Accounts;

/// <summary>
/// Creates the super-administrator from the server's variables (<c>Platform__SuperAdmin__Email</c>,
/// <c>Platform__SuperAdmin__Password</c>, optionally <c>__Name</c> and <c>__Language</c>) when no account has that address (spec comptes.md, rule 17).
/// </summary>
internal sealed class SuperAdminSeeder(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var email = configuration["Platform:SuperAdmin:Email"];
        var password = configuration["Platform:SuperAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        if (await users.FindByEmailAsync(email.Trim()).ConfigureAwait(false) is not null)
        {
            return;
        }

        var account = new Account
        {
            Id = Guid.CreateVersion7(),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            DisplayName = configuration["Platform:SuperAdmin:Name"] ?? "Super admin",
            Language = Cultures.IsSupported(configuration["Platform:SuperAdmin:Language"]) ? configuration["Platform:SuperAdmin:Language"]!.ToLowerInvariant() : Cultures.Default,
            IsSuperAdmin = true,
        };
        var result = await users.CreateAsync(account, password).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "The super-administrator could not be created: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
