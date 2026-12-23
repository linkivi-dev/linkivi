using System.Globalization;
using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the list knows of a Google Drive content: the copies its files wait for, and what Google says of them (applications.md, rules 130 and 130 bis).</summary>
public sealed record DriveState(GoogleDriveSettings Drive, IReadOnlyDictionary<Guid, GoogleCopyView> Copies, GoogleFileChecks Checks)
{
    private GoogleCopyView? CopyOf(GoogleDriveFile file) => file.Awaited is { } copy ? Copies.GetValueOrDefault(copy) : null;

    /// <summary>The copies asked together, while one still runs: they join the content together.</summary>
    public IReadOnlyList<GoogleCopyView> Following
    {
        get
        {
            var copies = Drive.Files.Select(CopyOf).OfType<GoogleCopyView>().ToList();
            return copies.Any(c => c.State is GoogleCopyState.Waiting or GoogleCopyState.Running) ? copies : [];
        }
    }

    /// <summary>The copies followed, as their address takes them (canva.js); null when none runs.</summary>
    public string? FollowedIds => Following is [_, ..] copies ? string.Join(',', copies.Select(c => c.Id)) : null;

    /// <summary>Why the last copy of a file failed; null when it did not.</summary>
    public GoogleCopyProblem? Failed(GoogleDriveFile file) =>
        CopyOf(file) is { State: GoogleCopyState.Failed, Problem: var problem } && problem is not (GoogleCopyProblem.None or GoogleCopyProblem.Gone) ? problem : null;

    /// <summary>Deleted from Google Drive, or no longer shared with the account.</summary>
    public bool Gone(GoogleDriveFile file) => Checks.Files.GetValueOrDefault(file.FileId) is { Gone: true } || CopyOf(file) is { State: GoogleCopyState.Failed, Problem: GoogleCopyProblem.Gone };

    public bool Running(GoogleDriveFile file) => CopyOf(file) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running };

    /// <summary>Changed in Google after it was taken.</summary>
    public bool Changed(GoogleDriveFile file) =>
        Checks.Files.GetValueOrDefault(file.FileId) is { Gone: false, UpdatedAt: { } updated } && file.FileUpdatedAt is { } copied && updated > copied;

    /// <summary>The update made more than 100 pictures or 60 minutes: what was shown before keeps playing.</summary>
    public bool Unfit => Following.Count == 0 && GoogleDriveJoin.Joined(Drive, Copies) is { } joined && GoogleDriveJoin.Unfit(Drive, joined);
}

/// <summary>The row and the window of a Google Drive content (maquette applications-google, sections 8 and 9).</summary>
internal static class DriveWords
{
    public static IReadOnlyList<(string Text, bool Warn)> Badges(DriveState state, IStringLocalizer<GooglePageText> text, IStringLocalizer<PlaylistText> words)
    {
        var drive = state.Drive;
        var shown = drive.Files.Where(f => !f.Out).ToList();
        var badges = new List<(string, bool)> { (Files(shown.Count, text), false) };
        if (shown.Any(f => f.Form != DriveForm.Video))
        {
            badges.Add((text["DriveBadgeEach", drive.SecondsPerImage], false));
        }

        if (ContentBadges.Transition(drive.Transition, drive.TransitionSpeed, words) is { } transition)
        {
            badges.Add((transition, false));
        }

        if (ContentBadges.Period(drive.From, drive.To, words) is { } period)
        {
            badges.Add((period, false));
        }

        var (gone, failed) = (drive.Files.Count(state.Gone), drive.Files.Count(f => state.Failed(f) is not null));
        if (state.Checks.Reach == GoogleReach.Lost)
        {
            badges.Add((text["ProblemLost"], true));
        }

        if (drive.TooMuch)
        {
            badges.Add((text["DriveBadgeTooMuch"], true));
        }

        if (gone > 0)
        {
            badges.Add((gone == 1 ? text["DriveBadgeGoneOne"] : text["DriveBadgeGoneMany", gone], true));
        }

        if (state.Following.Count == 0)
        {
            if (failed > 0)
            {
                badges.Add((failed == 1 ? text["DriveBadgeFailedOne"] : text["DriveBadgeFailedMany", failed], true));
            }

            if (state.Unfit)
            {
                badges.Add((text["DriveBadgeUnfit"], true));
            }
            else if (drive.Files.Any(f => state.Failed(f) is null && state.Changed(f)))
            {
                badges.Add((text["DriveBadgeChanged"], true));
            }
        }

        return badges;
    }

    public static string Files(int count, IStringLocalizer<GooglePageText> text) => count == 1 ? text["DriveFilesOne"] : text["DriveFilesMany", count];

    /// <summary>« Préparation · fichier 2 sur 6 », or « Mise à jour · … » once the content shows something, and its template for the page; null when no copy runs.</summary>
    public static (string Text, string Template, int Ended, int Total)? Progress(DriveState state, IStringLocalizer<GooglePageText> text)
    {
        if (state.Following is not [_, ..] copies)
        {
            return null;
        }

        var key = state.Drive.CopiedAt is null ? "BadgePreparing" : "UpdatingSlide";
        if (copies.Count == 1)
        {
            return (text[key + "First"], text[key + "First"], 0, 1);
        }

        var ended = copies.Count(c => c.State is GoogleCopyState.Done or GoogleCopyState.Failed);
        return (text["Drive" + key, Math.Min(ended + 1, copies.Count), copies.Count], text["Drive" + key, "{0}", "{1}"], ended, copies.Count);
    }

    /// <summary>« Repris de Google le 21 déc. » for the last file taken, « En cours » while the first copies run; null when they all failed.</summary>
    public static string? When(DriveState state, TimeZoneInfo zone, IStringLocalizer<GooglePageText> text, string format = "ShortFormat")
    {
        if (state.Drive.Files.Where(f => f.CopiedAt is not null).MaxBy(f => f.CopiedAt) is not { } last)
        {
            return state.Following.Count > 0 ? text["Running"].Value : null;
        }

        var day = TimeZoneInfo.ConvertTime(last.CopiedAt!.Value, zone).ToString(text[format].Value, CultureInfo.CurrentCulture);
        return text[last.AutoCopyId == last.CopyId ? "DriveAutoUpdated" : "DriveTaken", day];
    }

    /// <summary>« Image », « Vidéo · 0:42 » or « PDF · 2 pages »; the length and the pages are known once the file is copied.</summary>
    public static string Kind(GoogleDriveFile file, IStringLocalizer<GooglePageText> text) => file switch
    {
        { Form: DriveForm.Video, Seconds: > 0 } => text["DriveVideoOf", Durations.Clock(file.Seconds)],
        { Form: DriveForm.Pdf, Pages.Count: 1 } => text["DrivePdfOne"],
        { Form: DriveForm.Pdf, Pages.Count: > 1 } => text["DrivePdfMany", file.Pages.Count],
        _ => text["DriveForm" + file.Form],
    };
}
