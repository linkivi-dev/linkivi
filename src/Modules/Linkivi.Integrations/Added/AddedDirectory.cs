using System.Security.Cryptography;
using Linkivi.Integrations.Contracts;
using Linkivi.Integrations.SignIn;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.Added;

/// <summary>An added provider as the sign-in reads it: its description, how to ask it, and its credentials.</summary>
internal sealed record AddedSignIn(ShippedProvider Provider, SignInRecipe Recipe, ProviderCredentials? Credentials, bool IsOn, bool HasLogo);

/// <summary>
/// The added providers for the sign-in (administration.md, rule 17; ADR 0035), read in the database at each request: a change in the console
/// applies at once. A draft, and the trial of a provider already added, are read only for the team's test sign-in.
/// </summary>
internal sealed class AddedDirectory(IntegrationsDbContext db, IDataProtectionProvider protection)
{
    private readonly IDataProtector secrets = protection.CreateProtector(IntegrationReader.Purpose);

    /// <summary>A provider shell for an added key: its return address is « /login/provider/&lt;key&gt;/callback ».</summary>
    public static ShippedProvider Shell(string key, string? name = null, string tokenAddress = "") =>
        new(key, name ?? key, Protocol.OAuth2, tokenAddress, SignIn: true, AppNames: null, Portal: "", PortalAddress: "");

    /// <summary>The added providers, drafts left out, by name.</summary>
    public async Task<IReadOnlyList<AddedSignIn>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.AddedProviders.AsNoTracking().Where(a => a.AddedAt != null).OrderBy(a => a.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        var plugged = await db.Providers.AsNoTracking().Where(p => p.Key.StartsWith(AddedProvider.KeyPrefix)).ToDictionaryAsync(p => p.Key, cancellationToken)
            .ConfigureAwait(false);
        return [.. rows.Select(row => Describe(row, plugged.GetValueOrDefault(row.Key)))];
    }

    /// <summary>One added provider; a draft only when <paramref name="test"/>, for « Tester ».</summary>
    public async Task<AddedSignIn?> FindAsync(string key, bool test, CancellationToken cancellationToken = default)
    {
        if (!AddedProvider.IsAdded(key)
            || await db.AddedProviders.AsNoTracking().SingleOrDefaultAsync(a => a.Key == key, cancellationToken).ConfigureAwait(false) is not { } row
            || (row.AddedAt is null && !test))
        {
            return null;
        }

        var plugged = await db.Providers.AsNoTracking().SingleOrDefaultAsync(p => p.Key == key, cancellationToken).ConfigureAwait(false);
        if (test && AddedTrial.Read(row) is { } trial)
        {
            return Describe(trial.Settings, new PluggedProvider { Key = row.Key, ClientId = trial.ClientId, Secret = trial.Secret ?? plugged?.Secret });
        }

        return Describe(row, plugged);
    }

    public async Task<(string Type, byte[] Bytes)?> LogoAsync(string key, CancellationToken cancellationToken = default) =>
        await db.AddedProviders.AsNoTracking().Where(a => a.Key == key && a.Logo != null).Select(a => new { a.LogoType, a.Logo })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { LogoType: { } type, Logo: { } bytes } ? (type, bytes) : null;

    private AddedSignIn Describe(AddedProvider row, PluggedProvider? plugged)
    {
        var recipe = row.Protocol == AddedProtocol.OpenIdConnect
            ? new SignInRecipe(row.AuthorizeAddress, Scopes(row.Scopes, "openid email profile"), IdentitySource.IdToken, row.Pkce, Nonce: true,
                [row.Issuer ?? ""], row.ProfileAddress, Guarded: true)
            : new SignInRecipe(row.AuthorizeAddress, Scopes(row.Scopes, ""), IdentitySource.Fields, Pkce: false, Nonce: false, [], row.ProfileAddress,
                Fields: new IdentityFields(row.IdField ?? "id", row.EmailField ?? "email", row.VerifiedField, row.NameField), Guarded: true);
        var credentials = Credentials(plugged);
        return new AddedSignIn(Shell(row.Key, row.Name, row.TokenAddress), recipe, credentials,
            row.AddedAt is not null && credentials is not null && (plugged?.SignInOn ?? true), row.Logo is not null);
    }

    private ProviderCredentials? Credentials(PluggedProvider? plugged)
    {
        if (plugged is not { HasCredentials: true })
        {
            return null;
        }

        try
        {
            return new ProviderCredentials(plugged.ClientId!, secrets.Unprotect(plugged.Secret!));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string Scopes(string? typed, string fallback) => string.IsNullOrWhiteSpace(typed) ? fallback : typed.Trim();
}
