using Linkivi.Accounts.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Linkivi.Host.Localization;

internal static class ThemeEndpoint
{
    public const string Path = "/theme";

    /// <summary>
    /// <c>POST /theme</c> with <c>theme=dark&amp;returnUrl=/somewhere</c>, sent by the Appearance choices: stores the
    /// choice in the browser and, for a signed-in person, on their account, then goes back to the page.
    /// </summary>
    public static IEndpointRouteBuilder MapThemeEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(Path, async ([FromForm] string? theme, [FromForm] string? returnUrl, HttpContext http, ISignedInPerson person, IAccountPreferences preferences) =>
        {
            if (!Themes.IsSupported(theme))
            {
                return Results.NotFound();
            }

            Themes.WriteCookie(http, theme!);
            if (person.Account is { } account)
            {
                await preferences.SetThemeAsync(account.Id, theme!, http.RequestAborted).ConfigureAwait(false);
            }

            return Results.LocalRedirect(RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        }).AllowAnonymous();
        return endpoints;
    }
}
