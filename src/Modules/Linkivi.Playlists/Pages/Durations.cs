using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>« 0:20 » for a content, « 1 min 40 s » for a loop.</summary>
internal static class Durations
{
    public static string Clock(int seconds) => seconds < 3600
        ? string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}")
        : string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}");

    public static string Long(int seconds, IStringLocalizer<PlaylistText> text) => seconds switch
    {
        < 60 => text["Seconds", seconds],
        < 3600 when seconds % 60 == 0 => text["Minutes", seconds / 60],
        < 3600 => text["MinutesSeconds", seconds / 60, seconds % 60],
        _ => text["HoursMinutes", seconds / 3600, seconds / 60 % 60],
    };
}
