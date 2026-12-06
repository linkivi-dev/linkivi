using System.Text.Json.Nodes;
using Linkivi.Feeds.Contracts;

namespace Linkivi.Screens.Player;

/// <summary>
/// The page of a composition as the player reads it (compositions.md, rules 11 ter and 27; ADR 0022): each media with its address, each
/// Flux RSS element with the address where it asks for its articles.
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
            }
        }

        return root.ToJsonString();
    }

    /// <summary>The feed addresses the Flux RSS elements of the page read.</summary>
    public static IEnumerable<string> Feeds(string page) =>
        JsonNode.Parse(page) is JsonObject { } root && root["els"] is JsonArray els ? els.OfType<JsonObject>().Select(FeedOf).OfType<string>() : [];

    private static string? FeedOf(JsonObject el) =>
        el["type"] is JsonValue type && type.TryGetValue<string>(out var kind) && kind == "rss"
        && el["url"] is JsonValue url && url.TryGetValue<string>(out var text) ? FeedAddress.Normalize(text) : null;

    private static Guid? Id(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : null;
}
