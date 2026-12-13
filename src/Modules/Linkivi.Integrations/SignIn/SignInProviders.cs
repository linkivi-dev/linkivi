using Linkivi.Integrations.Added;
using Linkivi.Integrations.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// The buttons of the sign-in page and the exchanges behind them (comptes.md, rules 19 to 26; ADR 0035): only a provider plugged with
/// « Connexion » on is offered, and a provider switched off in the middle of a sign-in stops it. The providers added in the console come
/// after those shipped, by name (administration.md, rule 17).
/// </summary>
internal sealed class SignInProviders(
    IntegrationsDbContext db, ServerSettings server, IIntegrations integrations, IIdentityExchange exchange, AddedDirectory added, IServiceProvider services)
    : ISignInProviders
{
    private Task<IReadOnlyList<SignInProvider>>? list;

    /// <summary>Read once per request: the sign-in page asks from several components at the same time.</summary>
    public Task<IReadOnlyList<SignInProvider>> ListAsync(CancellationToken cancellationToken = default) => list ??= LoadAsync(cancellationToken);

    private async Task<IReadOnlyList<SignInProvider>> LoadAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Providers.AsNoTracking().ToDictionaryAsync(p => p.Key, cancellationToken).ConfigureAwait(false);
        var shipped = ProviderCatalog.All.Where(p => p.SignIn && SignInRecipe.Shipped.ContainsKey(p.Key)).Select(p =>
        {
            var row = rows.GetValueOrDefault(p.Key);
            var on = (server.For(p.Key) is not null || row is { HasCredentials: true }) && (row?.SignInOn ?? true);
            return new SignInProvider(p.Key, p.Name, on);
        });
        var others = (await added.ListAsync(cancellationToken).ConfigureAwait(false)).Select(a => new SignInProvider(a.Provider.Key, a.Provider.Name, a.IsOn));
        return [.. SignInOrder.Sort(shipped, p => p.Key, p => p.Name), .. others];
    }

    public async Task<string?> StartAsync(string key, SignInStart start, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(start);
        return await ResolveAsync(key, start.Test, cancellationToken).ConfigureAwait(false) is ({ } provider, { } recipe, { } credentials)
            ? exchange.AuthorizeAddress(provider, recipe, credentials, start)
            : null;
    }

    public async Task<ProviderIdentity?> FinishAsync(string key, SignInAnswer answer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return await ResolveAsync(key, answer.Test, cancellationToken).ConfigureAwait(false) is ({ } provider, { } recipe, { } credentials)
            ? await exchange.ExchangeAsync(provider, recipe, credentials, answer, cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <summary>The console's service is asked here only: it checks the person is the Linkivi team.</summary>
    public Task RecordTestAsync(string key, ProviderIdentity? identity, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<AddedSettings>().RecordTestAsync(key, identity, cancellationToken);

    private async Task<(ShippedProvider, SignInRecipe, ProviderCredentials)?> ResolveAsync(string key, bool test, CancellationToken cancellationToken)
    {
        if (AddedProvider.IsAdded(key))
        {
            return await added.FindAsync(key, test, cancellationToken).ConfigureAwait(false) is { Credentials: { } found } one && (one.IsOn || test)
                ? (one.Provider, one.Recipe, found)
                : null;
        }

        if (test || ProviderCatalog.Find(key) is not { } provider || !SignInRecipe.Shipped.TryGetValue(key, out var recipe)
            || !await integrations.IsOnAsync(key, ProviderUse.SignIn, cancellationToken).ConfigureAwait(false)
            || await integrations.GetAsync(key, cancellationToken).ConfigureAwait(false) is not { } credentials)
        {
            return null;
        }

        return (provider, recipe, credentials);
    }
}
