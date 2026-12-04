using System.Globalization;
using System.Text.Encodings.Web;
using Linkivi.Accounts.Contracts;
using Linkivi.Ui;
using Microsoft.Extensions.Localization;

namespace Linkivi.Host.Waiting;

/// <summary>
/// The waiting screen of the back-office when the server does not answer (interface.md, rules 1 to 5;
/// maquettes/attente-filtres-logo.html, chapter 2): the logo with its floating dots, the next try, « Try now ».
/// Kept as a template in every page for reconnect.js, and served at <c>/waiting</c> for the service worker,
/// which shows it in place of the browser's error page.
/// </summary>
public sealed class WaitingScreen
{
    /// <summary>The page kept by the service worker, and the files it needs without the server.</summary>
    public const string Path = "/waiting";

    /// <summary>The box, with its texts in the data attributes read by reconnect.js.</summary>
    public static string Box(IStringLocalizer<WaitingScreen> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var html = HtmlEncoder.Default;
        string T(string key) => html.Encode(text[key].Value);
        return $"""
            <div class="wait-box" role="alertdialog" aria-modal="true" aria-labelledby="wait-title" aria-describedby="wait-text"
                 data-next="{T("NextTry")}" data-trying="{T("Trying")}" data-back-title="{T("BackTitle")}" data-back-text="{T("BackText")}" data-back-note="{T("BackNote")}">
              <span class="wordmark waiting" role="img" aria-label="Linkivi">{Wordmark.Markup}</span>
              <h2 id="wait-title">{T("Title")}</h2>
              <p id="wait-text" aria-live="polite">{T("Trying")}</p>
              <div class="wait-bar"><i></i></div>
              <div class="wait-note">{T("Note")}</div>
              <button class="btn btn-secondary btn-small" type="button" data-wait-retry>{T("Retry")}</button>
            </div>
            """;
    }

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, (HttpContext http, IStringLocalizer<WaitingScreen> text) =>
            {
                http.Response.Headers.CacheControl = "no-cache";
                return Results.Content(Page(text), "text/html; charset=utf-8");
            })
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();

    private static string Page(IStringLocalizer<WaitingScreen> text) => $"""
        <!DOCTYPE html>
        <html lang="{CultureInfo.CurrentUICulture.TwoLetterISOLanguageName}" data-theme="system">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <meta name="color-scheme" content="light dark" />
          <title>Linkivi</title>
          <link rel="icon" href="/app-icons/favicon.svg" type="image/svg+xml" />
          <link rel="stylesheet" href="/fonts.css" />
          <link rel="stylesheet" href="/app.css" />
          <link rel="stylesheet" href="/reconnect.css" />
          <script src="/reconnect.js" defer></script>
        </head>
        <body class="waiting-page">
          <div class="wait-veil">{Box(text)}</div>
        </body>
        </html>
        """;
}
