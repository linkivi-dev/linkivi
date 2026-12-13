using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;

namespace Linkivi.Accounts.Providers;

/// <summary>
/// Apple posts its answer from its own site (ADR 0035): the browser sends no « Lax » cookie with that post, neither the session nor the state.
/// The answer is posted again from Linkivi's own page, now from the same site, with the cookies.
/// </summary>
internal static class ProviderRelay
{
    public const string Relayed = "relayed";

    private static readonly string[] Fields = ["state", "code", "error", "user"];

    public static IResult Page(PathString path, IReadOnlyDictionary<string, string?> answer, IStringLocalizer<Pages.ProviderText> text)
    {
        var html = HtmlEncoder.Default;
        var hidden = string.Concat(Fields.Where(f => answer.GetValueOrDefault(f) is not null)
            .Select(f => $"""<input type="hidden" name="{f}" value="{html.Encode(answer[f]!)}">"""));
        return Results.Content($"""
            <!DOCTYPE html>
            <html><head><meta charset="utf-8"><meta name="robots" content="noindex"><title>Linkivi</title></head>
            <body><form method="post" action="{html.Encode(path.Value ?? "")}">{hidden}<input type="hidden" name="{Relayed}" value="1">
            <noscript><button type="submit">{html.Encode(text["Continue"])}</button></noscript></form>
            <script>document.forms[0].submit();</script></body></html>
            """, "text/html; charset=utf-8");
    }
}
