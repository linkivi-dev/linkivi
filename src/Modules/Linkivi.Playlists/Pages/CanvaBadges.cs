using System.Globalization;
using Linkivi.Canva.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the list knows of a Canva content: its first export, its update, what Canva says of its design and whether the account answers.</summary>
public sealed record CanvaState(CanvaExportView? First, CanvaExportView? Update, CanvaDesignCheck? Check, CanvaReach Reach)
{
    public static CanvaState Of(CanvaSettings canva, IReadOnlyDictionary<Guid, CanvaExportView> exports, CanvaDesignChecks checks)
    {
        ArgumentNullException.ThrowIfNull(canva);
        return new CanvaState(
            exports.GetValueOrDefault(canva.ExportId),
            canva.UpdateId is { } update ? exports.GetValueOrDefault(update) : null,
            checks.Designs.GetValueOrDefault(canva.DesignId),
            checks.Reach);
    }

    /// <summary>The export the content waits for: its first one, or the update asked for.</summary>
    public CanvaExportView? Followed(CanvaSettings canva) => canva.UpdateId is not null ? Update : canva.ExportedAt is null ? First : null;

    /// <summary>The export followed, while it runs.</summary>
    public CanvaExportView? Running(CanvaSettings canva) =>
        Followed(canva) is { State: CanvaExportState.Waiting or CanvaExportState.Running } export ? export : null;

    /// <summary>The design changed in Canva after the pages were exported (rule 92).</summary>
    public bool Changed(CanvaSettings canva) =>
        Check is { Gone: false, UpdatedAt: { } updated } && canva.DesignUpdatedAt is { } exported && updated > exported;
}

/// <summary>
/// The row of a Canva content (maquette applications-canva, section 6): the pages of an image design (« Animé » or « Image fixe » comes
/// before, maquette applications-canva-anime), the duration of a page, the period, the
/// progress of its export and, in orange, what asks for an action: « Modifié dans Canva », « Supprimé dans Canva », the account to reconnect.
/// </summary>
internal static class CanvaBadges
{
    public static IReadOnlyList<(string Text, bool Warn)> Of(CanvaSettings canva, CanvaState state, IStringLocalizer<CanvaPageText> text, IStringLocalizer<PlaylistText> words)
    {
        ArgumentNullException.ThrowIfNull(canva);
        ArgumentNullException.ThrowIfNull(state);
        var pages = canva.Pages.Count > 0 ? canva.Pages.Count : canva.PageCount;
        var badges = new List<(string, bool)>();
        if (!canva.IsVideo)
        {
            badges.Add((!canva.AllPages ? text["BadgeSomePages", canva.PlayedCount, pages]
                : pages == 1 ? text["BadgeOnePage"] : text["BadgePages", pages], false));
        }
        if (!canva.IsVideo && canva.PlayedCount > 1)
        {
            badges.Add((text["BadgeEach", canva.SecondsPerPage], false));
        }

        if (!canva.IsVideo && ContentBadges.Transition(canva.Transition, canva.TransitionSpeed, words) is { } transition)
        {
            badges.Add((transition, false));
        }

        if (ContentBadges.Period(canva.From, canva.To, words) is { } period)
        {
            badges.Add((period, false));
        }

        if (state.Reach == CanvaReach.Lost)
        {
            badges.Add((text["ProblemLost"], true));
        }
        else if (state.Check is { Gone: true })
        {
            badges.Add((text["ProblemGone"], true));
        }
        else if (state.Followed(canva) is { State: CanvaExportState.Failed, Problem: var problem } && problem != CanvaExportProblem.None)
        {
            badges.Add((text["Problem" + problem], true));
        }
        else if (state.Running(canva) is null && state.Changed(canva))
        {
            badges.Add((text["BadgeChanged"], true));
        }

        return badges;
    }

    /// <summary>
    /// The page being prepared and the number of pages, while the export runs: « Préparation · page 2 sur 6 », or « Mise à jour · page 2 sur 6 »
    /// for an update; null otherwise.
    /// </summary>
    public static (string Key, int Page, int Total)? Progress(CanvaSettings canva, CanvaState state) =>
        state.Running(canva) is { } export
            ? (export.IsVideo ? "PrepConverting" : canva.UpdateId is null ? "BadgePreparing" : "UpdatingPage", Math.Min(export.PagesDone + 1, Math.Max(1, export.PageCount)), Math.Max(1, export.PageCount))
            : null;

    /// <summary>« Exporté le 10 déc. » (« Mis à jour automatiquement le 10 déc. », rule 101) once exported, « En cours » before; null when the first export failed.</summary>
    public static string? When(CanvaSettings canva, CanvaState state, TimeZoneInfo zone, IStringLocalizer<CanvaPageText> text)
    {
        ArgumentNullException.ThrowIfNull(canva);
        ArgumentNullException.ThrowIfNull(state);
        return canva.ExportedAt is { } at
            ? text[canva.AutoUpdated ? "AutoUpdated" : "Exported", TimeZoneInfo.ConvertTime(at, zone).ToString(text["ExportedFormat"].Value, CultureInfo.CurrentCulture)].Value
            : state.First is { State: CanvaExportState.Failed } ? null : text["Running"].Value;
    }
}
