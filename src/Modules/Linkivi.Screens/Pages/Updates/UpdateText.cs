using System.Globalization;
using Linkivi.Screens.Updates;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages.Updates;

/// <summary>Marker for the texts of the updates of the players (<c>Resources/Pages/Updates/UpdateText.resx</c>).</summary>
public sealed class UpdateText;

/// <summary>How the pages say the updates of the players (ecrans.md, rules 62 to 68).</summary>
internal static class UpdateWords
{
    public const string Path = "/settings/updates";

    /// <summary>« 3 players », « 1 player ».</summary>
    public static string Count(string key, int count, IStringLocalizer<UpdateText> t) => t[key + (count == 1 ? "One" : "Many"), count];

    /// <summary>« Android 14 », « Raspberry Pi », « Navigateur »; nothing for a screen never connected.</summary>
    public static string Device(PlayerStatus player, IStringLocalizer<UpdateText> t) => player.Type switch
    {
        OfferedPlayers.Android => player.System ?? "Android",
        OfferedPlayers.RaspberryPi => "Raspberry Pi",
        null => "",
        _ => t["Browser"],
    };

    /// <summary>« Android » or « Raspberry Pi », beside a note that concerns only this player.</summary>
    public static string Family(string type) => type == OfferedPlayers.Android ? "Android" : "Raspberry Pi";

    public static string Why(UpdateFailure? failure, IStringLocalizer<UpdateText> t) => t["Why" + (failure ?? UpdateFailure.Install)];

    public static string Day(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.CurrentCulture);
}
