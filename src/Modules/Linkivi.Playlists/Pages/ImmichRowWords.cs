using System.Globalization;
using Linkivi.Immich.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the row and the window of an « Album Immich » content say of its copy (applications.md, rules 112 to 115).</summary>
internal static class ImmichRowWords
{
    /// <summary>« Copie · 34 sur 50 », « Copié le … », « Mis à jour automatiquement le … », or why the last copy failed.</summary>
    public static string Status(ImmichSettings settings, ImmichCopyView? copy, TimeZoneInfo zone, IStringLocalizer<ImmichListText> t) => copy switch
    {
        { State: ImmichCopyState.Waiting } => t["CopyWaiting"],
        { State: ImmichCopyState.Running } running => t["Copying", running.Done, Math.Max(running.Done, running.Total)],
        { State: ImmichCopyState.Failed, Problem: ImmichCopyProblem.Lost } => t["LostRow"],
        { State: ImmichCopyState.Failed, Problem: ImmichCopyProblem.AlbumGone } => t["AlbumGone"],
        { State: ImmichCopyState.Failed } => t["CopyFailed"],
        _ when settings.CopiedAt is { } at => t[settings.AutoUpdated ? "AutoOn" : "CopiedOn", Day(at, zone)],
        _ => t["Waiting"],
    };

    /// <summary>The copy the content follows now: its update, or its first copy until it is done.</summary>
    public static ImmichCopyView? CopyOf(ImmichSettings settings, IReadOnlyDictionary<Guid, ImmichCopyView> copies) =>
        settings.UpdateId is { } update && copies.TryGetValue(update, out var updating) ? updating
        : settings.CopiedAt is null && copies.TryGetValue(settings.CopyId, out var first) ? first
        : null;

    private static string Day(DateTimeOffset at, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(at, zone).ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);
}
