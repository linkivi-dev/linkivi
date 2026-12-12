using System.Text.Encodings.Web;
using Linkivi.Accounts.Contracts;
using Linkivi.Canva.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace Linkivi.Canva;

/// <summary>
/// « Se connecter à Canva » and Canva's answer (connexions.md, « Compte Canva »; ADR 0034). Every way out goes back to Réglages ›
/// Applications, with what happened.
/// </summary>
internal static class CanvaEndpoints
{
    public const string CallbackPath = "/canva/callback";

    /// <summary>The authorization page of the fake Canva, mapped only with « Canva:Source » = « Fake ».</summary>
    public const string FakePath = "/canva/fake";

    /// <summary>Réglages › Applications, the page of the Listes module where the account is shown.</summary>
    private const string Settings = "/settings/apps";

    public static void Map(IEndpointRouteBuilder endpoints, bool fake)
    {
        endpoints.MapGet(ICanvaAccount.ConnectPath, async (HttpContext http, ISignedInPerson person, IInstalledApplications applications, ICanvaProvider provider,
            CanvaConnection connection, IOptions<CanvaOptions> options, CancellationToken cancellationToken) =>
        {
            if (person.Organization is not { CanManage: true } member
                || !await applications.IsOnAsync(IInstalledApplications.Canva, cancellationToken).ConfigureAwait(false))
            {
                return Results.Redirect(Settings);
            }

            if (!provider.IsReady)
            {
                return Back("unavailable");
            }

            var (state, challenge) = connection.Start(http, member.OrganizationId);
            return Results.Redirect(provider.AuthorizeAddress(state, challenge, Redirect(http, options.Value)));
        });
        endpoints.MapGet(CallbackPath, async (string? code, string? state, string? error, HttpContext http, ISignedInPerson person, CanvaConnection connection,
            ICanvaProvider provider, CanvaAccountService accounts, IOptions<CanvaOptions> options, CancellationToken cancellationToken) =>
        {
            if (person.Organization is not { CanManage: true } member)
            {
                return Results.Redirect(Settings);
            }

            if (connection.Finish(http, state, member.OrganizationId) is not { } verifier)
            {
                return Back("failed");
            }

            if (error is not null || code is null)
            {
                return Back(error == "access_denied" ? "refused" : "failed");
            }

            if (await provider.ExchangeAsync(code, verifier, Redirect(http, options.Value), cancellationToken).ConfigureAwait(false) is not { } grant)
            {
                return Back("failed");
            }

            return Back(await accounts.SaveAsync(grant, cancellationToken).ConfigureAwait(false) ? "connected" : "failed");
        });
        if (fake)
        {
            endpoints.MapGet(FakePath, (string? state, IStringLocalizer<CanvaText> t) => Results.Content(FakePage(state ?? "", t), "text/html; charset=utf-8"));
        }
    }

    private static IResult Back(string outcome) => Results.Redirect($"{Settings}?canva={outcome}");

    private static string Redirect(HttpContext http, CanvaOptions options) =>
        options.RedirectUri is { Length: > 0 } configured ? configured : $"{http.Request.Scheme}://{http.Request.Host}{CallbackPath}";

    private static string FakePage(string state, IStringLocalizer<CanvaText> t)
    {
        var html = HtmlEncoder.Default;
        var back = $"{CallbackPath}?state={Uri.EscapeDataString(state)}";
        return $"""
            <!DOCTYPE html>
            <html lang="{html.Encode(t["Lang"])}"><head><meta charset="utf-8"><title>{html.Encode(t["FakeTitle"])}</title></head>
            <body style="font-family:system-ui,sans-serif;max-width:32rem;margin:4rem auto;padding:0 1rem">
            <h1>{html.Encode(t["FakeTitle"])}</h1>
            <p>{html.Encode(t["FakeText"])}</p>
            <p><a id="fake-allow" href="{html.Encode($"{back}&code={Uri.EscapeDataString(FakeCanvaProvider.CodeFor(state))}")}">{html.Encode(t["FakeAllow"])}</a>
            · <a id="fake-refuse" href="{html.Encode($"{back}&error=access_denied")}">{html.Encode(t["FakeRefuse"])}</a></p>
            </body></html>
            """;
    }
}

/// <summary>Marker for the texts of the fake Canva page (<c>Resources/CanvaText.resx</c>).</summary>
public sealed class CanvaText;
