using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Linkivi.Integrations.Checks;

/// <summary>A request to a provider's token address, with the client id and secret where the provider wants them (<see cref="TokenAuth"/>).</summary>
internal static class TokenRequest
{
    public static HttpRequestMessage Build(ShippedProvider provider, string clientId, string secret, Dictionary<string, string> fields)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(fields);
        if (provider.Auth == TokenAuth.Query)
        {
            fields["client_id"] = clientId;
            fields["client_secret"] = secret;
            return new HttpRequestMessage(HttpMethod.Get, QueryHelpers.AddQueryString(provider.TokenAddress, fields!));
        }

        if (provider.Auth == TokenAuth.Form)
        {
            fields["client_id"] = clientId;
            fields["client_secret"] = secret;
        }

        var request = new HttpRequestMessage(HttpMethod.Post, provider.TokenAddress) { Content = new FormUrlEncodedContent(fields) };
        if (provider.Auth == TokenAuth.Basic)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{secret}")));
        }

        return request;
    }
}
