using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The words under the name of a Google Sheets content (applications.md, rule 128): its tab, look, pages and period, and why it is not read any more.</summary>
internal static class SheetsBadges
{
    public static IReadOnlyList<(string Text, bool Warn)> Of(
        GoogleSheetsSettings sheet, IReadOnlyDictionary<string, SheetProblem> problems, IStringLocalizer<GooglePageText> text, IStringLocalizer<PlaylistText> words)
    {
        var badges = new List<(string, bool)>
        {
            (sheet.Range is { } range ? $"{sheet.TabName} · {range}" : sheet.TabName, false),
            (Look(sheet.Look, text, words), false),
        };
        if (sheet.Pages > 1)
        {
            badges.Add((text["SheetsScreens", sheet.Pages], false));
        }

        if (ContentBadges.Period(sheet.From, sheet.To, words) is { } period)
        {
            badges.Add((period, false));
        }

        if (problems.TryGetValue(sheet.Key, out var problem) && problem != SheetProblem.None)
        {
            badges.Add((text["SheetsBadge" + problem], true));
        }

        return badges;
    }

    public static string Look(string look, IStringLocalizer<GooglePageText> text, IStringLocalizer<PlaylistText> words) => look switch
    {
        GoogleSheetsSettings.Light => words["LookLight"],
        GoogleSheetsSettings.Color => words["LookColor"],
        GoogleSheetsSettings.Sheet => text["LookSheet"],
        _ => words["LookDark"],
    };
}
