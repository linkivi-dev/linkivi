using Linkivi.Integrations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// The buttons of the sign-in page and the exchanges behind them (comptes.md, rules 19 to 26; ADR 0035): only a provider plugged with
/// « Connexion » on is offered, and a provider switched off in the middle of a sign-in stops it.
/// </summary>
internal sealed class SignInProviders(IntegrationsDbContext db, ServerSettings server, IIntegrations integrations, IIdentityExchange exchange)
    : ISignInProviders
{
    private Task<IReadOnlyList<SignInProvider>>? list;

    /// <summary>Read once per request: the sign-in page asks from several components at the same time.</summary>
    public Task<IReadOnlyList<SignInProvider>> ListAsync(CancellationToken cancellationToken = default) => list ??= LoadAsync(cancellationToken);

    private async Task<IReadOnlyList<SignInProvider>> LoadAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Providers.AsNoTracking().ToDictionaryAsync(p => p.Key, cancellationToken).ConfigureAwait(false);
        var providers = ProviderCatalog.All.Where(p => p.SignIn && SignInRecipe.Shipped.ContainsKey(p.Key)).Select(p =>
        {
            var row = rows.GetValueOrDefault(p.Key);
            var on = (server.For(p.Key) is not null || row is { HasCredentials: true }) && (row?.SignInOn ?? true);
            return new SignInProvider(p.Key, p.Name, on);
        });
        return SignInOrder.Sort(providers, p => p.Key, p => p.Name);
    }

    public async Task<string?> StartAsync(string key, SignInStart start, CancellationToken cancellationToken = default) =>
        await ResolveAsync(key, cancellationToken).ConfigureAwait(false) is ({ } provider, { } recipe, { } credentials)
            ? exchange.AuthorizeAddress(provider, recipe, credentials, start)
            : null;

    public async Task<ProviderIdentity?> FinishAsync(string key, SignInAnswer answer, CancellationToken cancellationToken = default) =>
        await ResolveAsync(key, cancellationToken).ConfigureAwait(false) is ({ } provider, { } recipe, { } credentials)
            ? await exchange.ExchangeAsync(provider, recipe, credentials, answer, cancellationToken).ConfigureAwait(false)
            : null;

    private async Task<(ShippedProvider, SignInRecipe, ProviderCredentials)?> ResolveAsync(string key, CancellationToken cancellationToken)
    {
        if (ProviderCatalog.Find(key) is not { } provider || !SignInRecipe.Shipped.TryGetValue(key, out var recipe)
            || !await integrations.IsOnAsync(key, ProviderUse.SignIn, cancellationToken).ConfigureAwait(false)
            || await integrations.GetAsync(key, cancellationToken).ConfigureAwait(false) is not { } credentials)
        {
            return null;
        }

        return (provider, recipe, credentials);
    }
}
