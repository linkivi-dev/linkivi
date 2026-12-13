using System.Globalization;
using Linkivi.Canva.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The row of a Canva content (maquette applications-canva, section 6): the pages or « Vidéo », the duration of a page, the period, the
/// progress of its export and, in orange, what asks for an action.
/// </summary>
internal static class CanvaBadges
{
    public static IReadOnlyList<(string Text, bool Warn)> Of(CanvaSettings canva, CanvaExportView? export, IStringLocalizer<CanvaPageText> text, IStringLocalizer<PlaylistText> words)
    {
        ArgumentNullException.ThrowIfNull(canva);
        var pages = canva.Pages.Count > 0 ? canva.Pages.Count : canva.PageCount;
        var badges = new List<(string, bool)>
        {
            (canva.IsVideo ? text["BadgeVideo"] : pages == 1 ? text["BadgeOnePage"] : text["BadgePages", pages], false),
        };
        if (!canva.IsVideo && pages > 1)
        {
            badges.Add((text["BadgeEach", canva.SecondsPerPage], false));
        }

        if (ContentBadges.Period(canva.From, canva.To, words) is { } period)
        {
            badges.Add((period, false));
        }

        if (export is { State: CanvaExportState.Failed, Problem: var problem } && problem != CanvaExportProblem.None)
        {
            badges.Add((text["Problem" + problem], true));
        }

        return badges;
    }

    /// <summary>The page being prepared and the number of pages, while the export runs: « Préparation · page 2 sur 6 »; null otherwise.</summary>
    public static (int Page, int Total)? Progress(CanvaSettings canva, CanvaExportView? export) =>
        canva is { ExportedAt: null } && export is { State: CanvaExportState.Waiting or CanvaExportState.Running }
            ? (Math.Min(export.PagesDone + 1, Math.Max(1, export.PageCount)), Math.Max(1, export.PageCount))
            : null;

    /// <summary>« Exporté le 10 déc. » once exported, « En cours » before; null when the export failed.</summary>
    public static string? When(CanvaSettings canva, CanvaExportView? export, TimeZoneInfo zone, IStringLocalizer<CanvaPageText> text)
    {
        ArgumentNullException.ThrowIfNull(canva);
        return canva.ExportedAt is { } at
            ? text["Exported", TimeZoneInfo.ConvertTime(at, zone).ToString(text["ExportedFormat"].Value, CultureInfo.CurrentCulture)].Value
            : export is { State: CanvaExportState.Failed } ? null : text["Running"].Value;
    }
}
