using System.Text.Json.Nodes;
using Linkivi.Feeds.Contracts;
using Linkivi.Screens.Widgets;
using Linkivi.Weather.Contracts;

namespace Linkivi.Screens.Player;

/// <summary>
/// The page of a composition as the player reads it (compositions.md, rules 11 ter and 27; ADR 0022): each media with its address, each
/// Flux RSS element with the address where it asks for its articles, each Météo element with the address of its forecast.
/// </summary>
internal static class PlayerPages
{
    public static string WithAddresses(string page, Func<Guid, string> address, Func<string, string> feed)
    {
        if (JsonNode.Parse(page) is not JsonObject root)
        {
            return page;
        }

        if (Id(root["bgMedia"]) is { } background)
        {
            root["bgSrc"] = address(background);
        }

        if (root["els"] is JsonArray els)
        {
            foreach (var el in els.OfType<JsonObject>())
            {
                if (Id(el["media"]) is { } media)
                {
                    el["src"] = address(media);
                }

                if (FeedOf(el) is { } url)
                {
                    el["feed"] = feed(url);
                }

                if (WeatherOf(el) is { } key)
                {
                    el["weather"] = WidgetRules.WeatherUrl(key);
                }
            }
        }

        return root.ToJsonString();
    }

    /// <summary>The feed addresses the Flux RSS elements of the page read.</summary>
    public static IEnumerable<string> Feeds(string page) =>
        JsonNode.Parse(page) is JsonObject { } root && root["els"] is JsonArray els ? els.OfType<JsonObject>().Select(FeedOf).OfType<string>() : [];

    /// <summary>The points (<see cref="WeatherPoint.KeyOf"/>) whose forecasts the Météo elements of the page show.</summary>
    public static IEnumerable<string> Weathers(string page) =>
        JsonNode.Parse(page) is JsonObject { } root && root["els"] is JsonArray els ? els.OfType<JsonObject>().Select(WeatherOf).OfType<string>() : [];

    private static string? WeatherOf(JsonObject el) =>
        el["type"] is JsonValue type && type.TryGetValue<string>(out var kind) && kind == "weather"
        && el["lat"] is JsonValue lat && lat.TryGetValue<double>(out var latitude) && el["lon"] is JsonValue lon && lon.TryGetValue<double>(out var longitude)
        && latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180
            ? WeatherPoint.KeyOf(latitude, longitude)
            : null;

    private static string? FeedOf(JsonObject el) =>
        el["type"] is JsonValue type && type.TryGetValue<string>(out var kind) && kind == "rss"
        && el["url"] is JsonValue url && url.TryGetValue<string>(out var text) ? FeedAddress.Normalize(text) : null;

    private static Guid? Id(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : null;
}
