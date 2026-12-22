using System.Text.Encodings.Web;
using Linkivi.Accounts.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Integrations.Contracts;
using Linkivi.Playlists.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace Linkivi.Google;

/// <summary>
/// « Continuer avec Google » and Google's answer (connexions.md, « Compte Google »; ADR 0043). Every way out goes back to Réglages ›
/// Applications, with what happened.
/// </summary>
internal static partial class GoogleEndpoints
{
    public const string CallbackPath = "/google/callback";

    /// <summary>The authorization page of the fake Google, mapped only with « Google:Source » = « Fake ».</summary>
    public const string FakePath = "/google/fake";

    /// <summary>Réglages › Applications, the page of the Listes module where the account is shown.</summary>
    private const string Settings = "/settings/apps";

    public static void Map(IEndpointRouteBuilder endpoints, bool fake)
    {
        endpoints.MapGet(IGoogleAccount.ConnectPath, ConnectAsync);
        endpoints.MapGet(CallbackPath, FinishAsync);
        if (fake)
        {
            endpoints.MapGet(FakePath, (string? state, IStringLocalizer<GoogleText> t) => Results.Content(FakePage(state ?? "", t), "text/html; charset=utf-8"));
        }
    }

    private static async Task<IResult> ConnectAsync(HttpContext http, ISignedInPerson person, IInstalledApplications applications, IGoogleProvider provider,
        GoogleConnection connection, IIntegrations integrations, CancellationToken cancellationToken)
    {
        if (person.Organization is not { CanManage: true } member
            || !await applications.IsOnAsync(IInstalledApplications.GoogleSlides, cancellationToken).ConfigureAwait(false))
        {
            return Results.Redirect(Settings);
        }

        if (await CredentialsAsync(integrations, cancellationToken).ConfigureAwait(false) is not { } credentials)
        {
            return Back("unavailable");
        }

        var (state, challenge) = connection.Start(http, member.OrganizationId);
        return Results.Redirect(provider.AuthorizeAddress(credentials, state, challenge, Redirect(http, integrations)));
    }

    private static async Task<IResult> FinishAsync(string? code, string? state, string? error, HttpContext http, ISignedInPerson person, GoogleConnection connection,
        IGoogleProvider provider, GoogleAccountService accounts, IIntegrations integrations, ILogger<GoogleAccount> logger, CancellationToken cancellationToken)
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
            if (error != "access_denied")
            {
                LogRefused(logger, error ?? "no code");
            }

            return Back(error switch { "access_denied" => "refused", "admin_policy_enforced" => "blocked", _ => "failed" });
        }

        if (await CredentialsAsync(integrations, cancellationToken).ConfigureAwait(false) is not { } credentials)
        {
            return Back("unavailable");
        }

        var answer = await provider.ExchangeAsync(credentials, code, verifier, Redirect(http, integrations), cancellationToken).ConfigureAwait(false);
        return Back(answer is { Unticked: true } ? "unticked"
            : answer.Grant is { } grant && await accounts.SaveAsync(grant, cancellationToken).ConfigureAwait(false) ? "connected" : "failed");
    }

    /// <summary>Linkivi's registration at Google, while Google is plugged in the console with « Applications » on (applications.md, rule 98).</summary>
    private static async Task<ProviderCredentials?> CredentialsAsync(IIntegrations integrations, CancellationToken cancellationToken) =>
        await integrations.IsOnAsync(IIntegrations.Google, ProviderUse.Apps, cancellationToken).ConfigureAwait(false)
            ? await integrations.GetAsync(IIntegrations.Google, cancellationToken).ConfigureAwait(false)
            : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google refused the connection: {Error}.")]
    private static partial void LogRefused(ILogger logger, string error);

    private static IResult Back(string outcome) => Results.Redirect($"{Settings}?google={outcome}");

    private static string Redirect(HttpContext http, IIntegrations integrations) =>
        integrations.Callback(IIntegrations.Google, $"{http.Request.Scheme}://{http.Request.Host}", ProviderUse.Apps);

    private static string FakePage(string state, IStringLocalizer<GoogleText> t)
    {
        var html = HtmlEncoder.Default;
        var back = $"{CallbackPath}?state={Uri.EscapeDataString(state)}";
        string Link(string id, string query, string text) => $"""<a id="{id}" href="{html.Encode($"{back}&{query}")}">{html.Encode(t[text])}</a>""";
        return $"""
            <!DOCTYPE html>
            <html lang="{html.Encode(t["Lang"])}"><head><meta charset="utf-8"><title>{html.Encode(t["FakeTitle"])}</title></head>
            <body style="font-family:system-ui,sans-serif;max-width:32rem;margin:4rem auto;padding:0 1rem">
            <h1>{html.Encode(t["FakeTitle"])}</h1>
            <p>{html.Encode(t["FakeText"])}</p>
            <p>{Link("fake-allow", $"code={Uri.EscapeDataString(FakeGoogleProvider.CodeFor(state))}", "FakeAllow")}
            · {Link("fake-untick", $"code={Uri.EscapeDataString(FakeGoogleProvider.UntickedCodeFor(state))}", "FakeUntick")}
            · {Link("fake-refuse", "error=access_denied", "FakeRefuse")}</p>
            </body></html>
            """;
    }
}

/// <summary>Marker for the texts of the fake Google (<c>Resources/GoogleText.resx</c>).</summary>
public sealed class GoogleText;
