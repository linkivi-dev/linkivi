using System.Globalization;
using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the list knows of a Google Slides content: its first copy, its update, what Google says of its presentation and whether the account answers.</summary>
public sealed record GoogleState(GoogleCopyView? First, GoogleCopyView? Update, GoogleFileCheck? Check, GoogleReach Reach)
{
    public static GoogleState Of(GoogleSlidesSettings slides, IReadOnlyDictionary<Guid, GoogleCopyView> copies, GoogleFileChecks checks)
    {
        ArgumentNullException.ThrowIfNull(slides);
        ArgumentNullException.ThrowIfNull(copies);
        ArgumentNullException.ThrowIfNull(checks);
        return new GoogleState(
            copies.GetValueOrDefault(slides.CopyId),
            slides.UpdateId is { } update ? copies.GetValueOrDefault(update) : null,
            checks.Files.GetValueOrDefault(slides.FileId),
            checks.Reach);
    }

    /// <summary>The copy the content waits for: its first one, or the update asked for.</summary>
    public GoogleCopyView? Followed(GoogleSlidesSettings slides) => slides.UpdateId is not null ? Update : slides.CopiedAt is null ? First : null;

    /// <summary>The copy followed, while it runs.</summary>
    public GoogleCopyView? Running(GoogleSlidesSettings slides) =>
        Followed(slides) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running } copy ? copy : null;

    /// <summary>Why the copy followed failed; null when it did not.</summary>
    public GoogleCopyProblem? Failed(GoogleSlidesSettings slides) =>
        Followed(slides) is { State: GoogleCopyState.Failed, Problem: var problem } && problem != GoogleCopyProblem.None ? problem : null;

    /// <summary>« NoSlide » or « TooLong »: the new version of the presentation cannot pass as the content is set, the one before keeps playing; null otherwise.</summary>
    internal string? Unfit(GoogleSlidesSettings slides) =>
        slides.UpdateId is not null && Update is { State: GoogleCopyState.Done } copy ? GoogleJoin.Unfit(slides, copy)?.ToString() : null;

    /// <summary>The presentation changed in Google after its slides were taken.</summary>
    public bool Changed(GoogleSlidesSettings slides) =>
        Check is { Gone: false, UpdatedAt: { } updated } && slides.FileUpdatedAt is { } copied && updated > copied;
}

/// <summary>
/// The row of a Google Slides content (maquette applications-google, section 9): its slides, their duration, the period, the progress of its
/// copy and, in orange, what asks for an action.
/// </summary>
internal static class GoogleBadges
{
    public static IReadOnlyList<(string Text, bool Warn)> Of(GoogleSlidesSettings slides, GoogleState state, IStringLocalizer<GooglePageText> text, IStringLocalizer<PlaylistText> words)
    {
        var badges = new List<(string, bool)>
        {
            (slides.PlayedCount == 1 ? text["BadgeOneSlide"] : text["BadgeSlides", slides.PlayedCount], false),
        };
        if (slides.PlayedCount > 1)
        {
            badges.Add((text["BadgeEach", slides.SecondsPerPage], false));
        }

        if (ContentBadges.Period(slides.From, slides.To, words) is { } period)
        {
            badges.Add((period, false));
        }

        if (state.Reach == GoogleReach.Lost)
        {
            badges.Add((text["ProblemLost"], true));
        }
        else if (state.Check is { Gone: true })
        {
            badges.Add((text["ProblemGone"], true));
        }
        else if (state.Failed(slides) is { } problem)
        {
            badges.Add((text["Problem" + problem], true));
        }
        else if (state.Unfit(slides) is { } unfit)
        {
            badges.Add((text["BadgeUnfit" + unfit], true));
        }
        else if (state.Running(slides) is null && state.Changed(slides))
        {
            badges.Add((text["BadgeChanged"], true));
        }

        return badges;
    }

    /// <summary>« Préparation · diapositive 2 sur 6 », or « Mise à jour · … » for an update, while the copy runs; null otherwise.</summary>
    public static (string Key, int Slide, int Total)? Progress(GoogleSlidesSettings slides, GoogleState state)
    {
        if (state.Running(slides) is not { } copy)
        {
            return null;
        }

        var total = Math.Max(1, copy.SlideCount);
        return (slides.UpdateId is null ? "BadgePreparing" : "UpdatingSlide", Math.Min(copy.Slides.Count + 1, total), total);
    }

    /// <summary>« Repris de Google le 21 déc. » (« Mis à jour automatiquement le … ») once copied, « En cours » before; null when the first copy failed.</summary>
    public static string? When(GoogleSlidesSettings slides, GoogleState state, TimeZoneInfo zone, IStringLocalizer<GooglePageText> text, string format = "ShortFormat") =>
        slides.CopiedAt is { } at
            ? text[slides.AutoUpdated ? "AutoUpdated" : "Taken", TimeZoneInfo.ConvertTime(at, zone).ToString(text[format].Value, CultureInfo.CurrentCulture)].Value
            : state.First is { State: GoogleCopyState.Failed } ? null : text["Running"].Value;
}
