using Linkivi.Accounts.Contracts;
using Linkivi.Integrations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Providers;

/// <summary>
/// « Se connecter avec … » and « Lier » (comptes.md, rules 19 to 25; ADR 0035): the way out to the provider, and its answer. Every way back
/// lands on the sign-in page or on Mon compte, with what happened.
/// </summary>
internal static class ProviderEndpoints
{
    public const string Account = "/account";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/login/provider/{key}", async (string key, bool? link, bool? test, string? returnUrl, HttpContext http, ISignedInPerson person,
            ProviderCookies cookies, ISignInProviders providers, IIntegrations integrations, CancellationToken cancellationToken) =>
        {
            Guid? linkTo = null;
            if (link == true)
            {
                if (person.Account is not { IsSuperAdmin: false } account)
                {
                    return Results.LocalRedirect(Account);
                }

                linkTo = account.Id;
            }

            var testing = test == true;
            if (testing && person.Account is not { IsSuperAdmin: true })
            {
                return Results.LocalRedirect("/login");
            }

            if (!testing && !(await providers.ListAsync(cancellationToken).ConfigureAwait(false)).Any(p => p.Key == key && p.IsOn))
            {
                return Back(linkTo is not null, "failed", key);
            }

            var start = cookies.Start(http, key, linkTo, RedirectHttpResult.IsLocalUrl(returnUrl) ? returnUrl : null, testing);
            var address = await providers.StartAsync(key, new SignInStart(Callback(http, integrations, key), start.State, start.Nonce,
                ProviderCookies.Challenge(start.Verifier), testing), cancellationToken).ConfigureAwait(false);
            return address is not null ? Results.Redirect(address)
                : testing ? await TestedAsync(providers, key, null, cancellationToken).ConfigureAwait(false)
                : Back(linkTo is not null, "failed", key);
        }).AllowAnonymous();

        endpoints.MapMethods("/login/provider/{key}/callback", [HttpMethods.Get, HttpMethods.Post], CallbackAsync).AllowAnonymous().DisableAntiforgery();
    }

    private static async Task<IResult> CallbackAsync(string key, HttpContext http, ISignedInPerson person, ProviderCookies cookies,
        ISignInProviders providers, IIntegrations integrations, ProviderAccounts accounts, AccountLogins logins, IStringLocalizer<Pages.ProviderText> relay,
        CancellationToken cancellationToken)
    {
        var answer = http.Request.HasFormContentType ? (IReadOnlyDictionary<string, string?>)(await http.Request.ReadFormAsync(cancellationToken)
            .ConfigureAwait(false)).ToDictionary(f => f.Key, f => (string?)f.Value.ToString()) : http.Request.Query.ToDictionary(q => q.Key, q => (string?)q.Value.ToString());
        if (HttpMethods.IsPost(http.Request.Method) && answer.GetValueOrDefault(ProviderRelay.Relayed) is null)
        {
            return ProviderRelay.Page(http.Request.Path, answer, relay);
        }

        if (cookies.Finish(http, key, answer.GetValueOrDefault("state")) is not { } start)
        {
            return Back(link: person.Account is not null, "failed", key);
        }

        if (start.Test)
        {
            return await TestAsync(key, http, person, start, answer, providers, integrations, cancellationToken).ConfigureAwait(false);
        }

        var linking = start.LinkTo is not null;
        if (answer.GetValueOrDefault("code") is not { Length: > 0 } code)
        {
            return answer.GetValueOrDefault("error") == "access_denied" ? Back(linking, null, key) : Back(linking, "failed", key);
        }

        var identity = await providers.FinishAsync(key, new SignInAnswer(code, Callback(http, integrations, key), start.Nonce, start.Verifier,
            answer.GetValueOrDefault("user")), cancellationToken).ConfigureAwait(false);
        if (identity is null)
        {
            return Back(linking, "failed", key);
        }

        if (start.LinkTo is { } accountId)
        {
            if (person.Account?.Id != accountId)
            {
                return Results.LocalRedirect("/login");
            }

            return Back(link: true, await logins.LinkAsync(accountId, identity).ConfigureAwait(false) switch
            {
                LinkOutcome.Linked => "linked",
                LinkOutcome.TakenByAnother => "taken",
                _ => "failed",
            }, key);
        }

        var result = await accounts.SignInAsync(identity, Cultures.FromCookie(http), cancellationToken).ConfigureAwait(false);
        switch (result.Outcome)
        {
            case ProviderSignInOutcome.SignedIn:
                Cultures.WriteCookie(http, result.Language!);
                return Results.LocalRedirect(start.ReturnUrl ?? "/");
            case ProviderSignInOutcome.NeedsCompany:
                cookies.KeepIdentity(http, identity);
                return Results.LocalRedirect("/signup/provider");
            default:
                return Back(link: false, result.Outcome.ToString().ToLowerInvariant(), key);
        }
    }

    /// <summary>
    /// The team's test sign-in with a provider added in the console (administration.md, rule 17): nobody is signed in nor linked, the identity
    /// read is shown in the console. « Annuler » at the provider records nothing.
    /// </summary>
    private static async Task<IResult> TestAsync(string key, HttpContext http, ISignedInPerson person, ProviderStart start,
        IReadOnlyDictionary<string, string?> answer, ISignInProviders providers, IIntegrations integrations, CancellationToken cancellationToken)
    {
        if (person.Account is not { IsSuperAdmin: true })
        {
            return Results.LocalRedirect("/login");
        }

        if (answer.GetValueOrDefault("code") is not { Length: > 0 } code)
        {
            return answer.GetValueOrDefault("error") == "access_denied"
                ? Results.LocalRedirect(ISignInProviders.TestPage(key))
                : await TestedAsync(providers, key, null, cancellationToken).ConfigureAwait(false);
        }

        var identity = await providers.FinishAsync(key, new SignInAnswer(code, Callback(http, integrations, key), start.Nonce, start.Verifier,
            answer.GetValueOrDefault("user"), Test: true), cancellationToken).ConfigureAwait(false);
        return await TestedAsync(providers, key, identity, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IResult> TestedAsync(ISignInProviders providers, string key, ProviderIdentity? identity, CancellationToken cancellationToken)
    {
        await providers.RecordTestAsync(key, identity, cancellationToken).ConfigureAwait(false);
        return Results.LocalRedirect(ISignInProviders.TestPage(key));
    }

    /// <summary>The address declared at the provider, the one the console shows (administration.md, rule 11).</summary>
    private static string Callback(HttpContext http, IIntegrations integrations, string key) =>
        integrations.Callback(key, $"{http.Request.Scheme}://{http.Request.Host}");

    private static IResult Back(bool link, string? outcome, string key) =>
        Results.LocalRedirect((link ? Account : "/login") + (outcome is null ? "" : $"?provider={outcome}&key={Uri.EscapeDataString(key)}"));
}
