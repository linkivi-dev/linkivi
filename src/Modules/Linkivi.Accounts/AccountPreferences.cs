using Linkivi.Accounts.Contracts;
using Linkivi.Accounts.Data;
using Linkivi.Ui;
using Microsoft.AspNetCore.Identity;

namespace Linkivi.Accounts;

/// <summary>What a person changes on their own account (spec comptes.md, rules 3, 15 and 16).</summary>
public sealed class AccountPreferences(UserManager<Account> users) : IAccountPreferences
{
    public async Task SetLanguageAsync(Guid accountId, string culture, CancellationToken cancellationToken = default)
    {
        if (!Cultures.IsSupported(culture) || await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) is not { } account)
        {
            return;
        }

        account.Language = culture.ToLowerInvariant();
        await users.UpdateAsync(account).ConfigureAwait(false);
    }

    public async Task SetThemeAsync(Guid accountId, string theme, CancellationToken cancellationToken = default)
    {
        if (!Themes.IsSupported(theme) || await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) is not { } account)
        {
            return;
        }

        account.Theme = theme;
        await users.UpdateAsync(account).ConfigureAwait(false);
    }

    public async Task UpdateProfileAsync(Guid accountId, string displayName, string culture)
    {
        var account = await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The signed-in account no longer exists.");
        account.DisplayName = displayName.Trim();
        if (Cultures.IsSupported(culture))
        {
            account.Language = culture.ToLowerInvariant();
        }

        await users.UpdateAsync(account).ConfigureAwait(false);
    }

    public async Task RememberOrganizationAsync(Guid accountId, Guid organizationId)
    {
        if (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false) is { } account)
        {
            account.LastOrganizationId = organizationId;
            await users.UpdateAsync(account).ConfigureAwait(false);
        }
    }

    public async Task<string?> LanguageAsync(Guid accountId) =>
        (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))?.Language;

    public async Task<Guid?> LastOrganizationAsync(Guid accountId) =>
        (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))?.LastOrganizationId;
}
