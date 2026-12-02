using Linkivi.Accounts.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Linkivi.Accounts;

/// <summary>Links from e-mails and the header's buttons: no page of their own.</summary>
internal static class AccountEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/verify-email", async (Guid account, string code, AccountService service, AccountPreferences preferences, HttpContext http) =>
        {
            if (!await service.ConfirmEmailAndSignInAsync(account, code).ConfigureAwait(false))
            {
                return Results.LocalRedirect("/verify-email/expired");
            }

            await ApplyAccountLanguageAsync(http, preferences, account).ConfigureAwait(false);
            return Results.LocalRedirect("/");
        }).AllowAnonymous();

        endpoints.MapPost("/logout", async (AccountService service, IAntiforgery antiforgery, HttpContext http) =>
        {
            if (!await antiforgery.IsRequestValidAsync(http).ConfigureAwait(false))
            {
                return Results.BadRequest();
            }

            await service.SignOutAsync().ConfigureAwait(false);
            var returnUrl = http.Request.HasFormContentType ? http.Request.Form["returnUrl"].ToString() : null;
            return Results.LocalRedirect(RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl! : "/login");
        }).RequireAuthorization(AccessPolicies.SignedIn).DisableAntiforgery();
    }

    /// <summary>The account's language wins over the browser's once the person is known (rule 16).</summary>
    internal static async Task ApplyAccountLanguageAsync(HttpContext http, AccountPreferences preferences, Guid accountId)
    {
        if (await preferences.LanguageAsync(accountId).ConfigureAwait(false) is { } language)
        {
            Cultures.WriteCookie(http, language);
        }
    }
}
