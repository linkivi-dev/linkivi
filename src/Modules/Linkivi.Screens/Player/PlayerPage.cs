using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Linkivi.Accounts.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace Linkivi.Screens.Player;

/// <summary>Marker for the texts of the player (<c>Resources/Player/PlayerText.resx</c>).</summary>
public sealed class PlayerText;

/// <summary>
/// The page <c>/player</c> (spec players.md, rule 1): the compiled player, its delays and its texts
/// in the language of the browser, and in every language for a paired screen that follows its organization's (rule 13).
/// </summary>
internal static class PlayerPage
{
    private static readonly string[] TextKeys = ["CodeInstruction", "ScanCode", "NoConnection", "Offline", "Loading", "Downloading", "LocalCopy", "Starting", "Suspended", "SuspendedHint", "FeedNow", "FeedMinutes", "FeedHours", "FeedYesterday", "FeedRead",
        "SkyClear", "SkyClearNight", "SkyPartly", "SkyCloudy", "SkyFog", "SkyRain", "SkySleet", "SkySnow", "SkyStorm", "WeatherWind", "WeatherRain", "WeatherHumidity",
        "WeatherUpdated", "WeatherCredit", "CountdownUnits", "SheetUpdated", "SheetUpdatedOn"];

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/player", (HttpContext http, IOptions<PlayerOptions> options, IStringLocalizer<PlayerText> texts, PlayerBuild build) =>
            {
                http.Response.Headers.CacheControl = "no-cache";
                return Results.Content(Render(http.Request.Host.Value ?? "", options.Value, texts, build.Current), "text/html; charset=utf-8");
            })
            .AllowAnonymous()
            .WithMetadata(WithoutSignedInPerson.Instance)
            .ExcludeFromDescription();

    private static string Render(string address, PlayerOptions options, IStringLocalizer<PlayerText> texts, string? build)
    {
        var html = HtmlEncoder.Default;
        var json = JsonSerializer.Serialize(Texts(texts));
        var all = JsonSerializer.Serialize(Cultures.Supported.ToDictionary(c => c, c => In(c, () => Texts(texts))));
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return $"""
            <!DOCTYPE html>
            <html lang="{html.Encode(language)}" translate="no">
            <head>
              <meta charset="utf-8" />
              <meta name="google" content="notranslate" />
              <meta name="viewport" content="width=device-width, initial-scale=1.0" />
              <title>Linkivi</title>
              <link rel="icon" href="/app-icons/favicon.svg" type="image/svg+xml" />
              <link rel="stylesheet" href="/fonts.css" />
              <link rel="stylesheet" href="/composition-fonts.css" />
              <link rel="stylesheet" href="/player/player.css" />
            </head>
            <body data-address="{html.Encode(address)}" data-pairing-poll="{options.PairingPollSeconds}" data-heartbeat="{options.HeartbeatSeconds}" data-sleep-heartbeat="{options.SleepHeartbeatSeconds}" data-state-poll="{options.StatePollSeconds}" data-offline-after="{options.OfflineAfterSeconds}" data-build="{html.Encode(build ?? "")}">
              <main id="player"></main>
              <script type="application/json" id="player-texts">{json}</script>
              <script type="application/json" id="player-languages">{all}</script>
              <script src="/player/player.js"></script>
            </body>
            </html>
            """;
    }

    private static Dictionary<string, string> Texts(IStringLocalizer<PlayerText> texts) => TextKeys.ToDictionary(k => k, k => texts[k].Value);

    private static T In<T>(string culture, Func<T> read)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            return read();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
