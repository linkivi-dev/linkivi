using Linkivi.Integrations.Contracts;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// The exchanges with the providers (ADR 0035): the real ones, or the fake ones of the tests and the demo (« Integrations:Source » =
/// « Fake »), whose authorization page is local.
/// </summary>
internal interface IIdentityExchange
{
    string AuthorizeAddress(ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInStart start);

    Task<ProviderIdentity?> ExchangeAsync(
        ShippedProvider provider, SignInRecipe recipe, ProviderCredentials credentials, SignInAnswer answer, CancellationToken cancellationToken);
}
