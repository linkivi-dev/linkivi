using System.Text.Encodings.Web;
using Linkivi.Integrations.Added;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Integrations.SignIn;

/// <summary>
/// « Se connecter en tant que … » (ADR 0035): the authorization page of the fake providers, mapped only with « Integrations:Source » =
/// « Fake ». « Se connecter » sends the browser back to the return address with a code for the person typed; « Annuler » with
/// « access_denied », as a provider does.
/// </summary>
internal static class FakeSignInPage
{
    public static string Path(string key) => $"/login/provider/{key}/fake";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/login/provider/{key}/fake", async (string key, string? state, IStringLocalizer<FakeSignInText> t, AddedDirectory added) =>
            await FindAsync(key, added).ConfigureAwait(false) is { } provider
                ? Results.Content(Page(provider, state ?? "", t), "text/html; charset=utf-8")
                : Results.NotFound()).AllowAnonymous();
        endpoints.MapGet("/login/provider/{key}/fake/allow", async (string key, string? state, string? email, string? name, string? verified, string? subject,
            AddedDirectory added) =>
        {
            if (await FindAsync(key, added).ConfigureAwait(false) is not { } provider || string.IsNullOrWhiteSpace(email))
            {
                return Results.NotFound();
            }

            var code = FakeIdentityExchange.CodeFor(state ?? "", new FakePerson(email, name, verified == "true", subject));
            return Results.Redirect($"{provider.Callback}?state={Uri.EscapeDataString(state ?? "")}&code={Uri.EscapeDataString(code)}");
        }).AllowAnonymous();
    }

    /// <summary>A shipped provider one signs in with, or an added one, drafts included for the team's test.</summary>
    private static async Task<ShippedProvider?> FindAsync(string key, AddedDirectory added) =>
        ProviderCatalog.Find(key) is { SignIn: true } shipped ? shipped : (await added.FindAsync(key, test: true).ConfigureAwait(false))?.Provider;

    private static string Page(ShippedProvider provider, string state, IStringLocalizer<FakeSignInText> t)
    {
        var html = HtmlEncoder.Default;
        var title = html.Encode(t["Title", provider.Name]);
        var refuse = html.Encode($"{provider.Callback}?state={Uri.EscapeDataString(state)}&error=access_denied");
        return $"""
            <!DOCTYPE html>
            <html lang="{html.Encode(t["Lang"])}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title></head>
            <body style="font-family:system-ui,sans-serif;max-width:28rem;margin:4rem auto;padding:0 1rem;line-height:1.5">
            <h1 style="font-size:1.4rem">{title}</h1>
            <p>{html.Encode(t["Text"])}</p>
            <form method="get" action="{html.Encode(Path(provider.Key))}/allow" style="display:flex;flex-direction:column;gap:.8rem">
            <input type="hidden" name="state" value="{html.Encode(state)}">
            <label>{html.Encode(t["Email"])}<br><input id="fake-email" name="email" type="email" required style="width:100%"></label>
            <label>{html.Encode(t["Name"])}<br><input id="fake-name" name="name" style="width:100%"></label>
            <label><input id="fake-verified" name="verified" type="checkbox" value="true" checked> {html.Encode(t["Verified"])}</label>
            <p><button id="fake-continue" type="submit">{html.Encode(t["Continue"])}</button> · <a id="fake-refuse" href="{refuse}">{html.Encode(t["Refuse"])}</a></p>
            </form>
            </body></html>
            """;
    }
}

/// <summary>Marker for the texts of the fake sign-in page (<c>Resources/SignIn/FakeSignInText.resx</c>).</summary>
public sealed class FakeSignInText;
