using Linkivi.Accounts.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Linkivi.Host.Localization;

internal static class CultureEndpoint
{
    public const string Path = "/culture";

    /// <summary>
    /// <c>GET /culture?culture=fr&amp;returnUrl=/somewhere</c>, sent by the language list: stores the
    /// choice in the browser and, for a signed-in person, on their account, then goes back to the page.
    /// Only local return addresses are followed.
    /// </summary>
    public static IEndpointRouteBuilder MapCultureEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, async (string? culture, string? returnUrl, HttpContext http, ISignedInPerson person, IAccountPreferences preferences) =>
        {
            if (!Cultures.IsSupported(culture))
            {
                return Results.NotFound();
            }

            Cultures.WriteCookie(http, culture!);
            if (person.Account is { } account)
            {
                await preferences.SetLanguageAsync(account.Id, culture!.ToLowerInvariant(), http.RequestAborted).ConfigureAwait(false);
            }

            return Results.LocalRedirect(RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        }).AllowAnonymous();
        return endpoints;
    }
}
