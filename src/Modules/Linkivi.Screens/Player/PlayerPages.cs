using System.Text.Json.Nodes;

namespace Linkivi.Screens.Player;

/// <summary>The page of a composition as the player reads it (compositions.md, rule 27; ADR 0022): each media with its address.</summary>
internal static class PlayerPages
{
    public static string WithAddresses(string page, Func<Guid, string> address)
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
            }
        }

        return root.ToJsonString();
    }

    private static Guid? Id(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) && Guid.TryParse(text, out var id) ? id : null;
}
