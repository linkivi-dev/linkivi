using System.Globalization;
using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>What the list knows of a Google Slides or Google Docs content: its first copy, its update, what Google says of its file and whether the account answers.</summary>
public sealed record GoogleState(GoogleCopyView? First, GoogleCopyView? Update, GoogleFileCheck? Check, GoogleReach Reach)
{
    public static GoogleState Of(GooglePagesSettings slides, IReadOnlyDictionary<Guid, GoogleCopyView> copies, GoogleFileChecks checks)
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
    public GoogleCopyView? Followed(GooglePagesSettings slides) => slides.UpdateId is not null ? Update : slides.CopiedAt is null ? First : null;

    /// <summary>The copy followed, while it runs.</summary>
    public GoogleCopyView? Running(GooglePagesSettings slides) =>
        Followed(slides) is { State: GoogleCopyState.Waiting or GoogleCopyState.Running } copy ? copy : null;

    /// <summary>Why the copy followed failed; null when it did not.</summary>
    public GoogleCopyProblem? Failed(GooglePagesSettings slides) =>
        Followed(slides) is { State: GoogleCopyState.Failed, Problem: var problem } && problem != GoogleCopyProblem.None ? problem : null;

    /// <summary>
    /// « NoSlide » or « TooLong »: the new version of the file cannot pass as the content is set, the one before keeps playing; « AllTooLong »: the
    /// document itself lasts too long and stays out of the screens; null otherwise.
    /// </summary>
    internal string? Unfit(GooglePagesSettings slides) =>
        slides.UpdateId is not null && Update is { State: GoogleCopyState.Done } copy ? GoogleJoin.Unfit(slides, copy)?.ToString()
        : slides is GoogleDocsSettings { TooLong: true } ? "AllTooLong" : null;

    /// <summary>The presentation changed in Google after its slides were taken.</summary>
    public bool Changed(GooglePagesSettings slides) =>
        Check is { Gone: false, UpdatedAt: { } updated } && slides.FileUpdatedAt is { } copied && updated > copied;
}

/// <summary>
/// The row of a Google Slides or Google Docs content (maquette applications-google, section 9): its slides or its pages, their duration, the period, the progress of its
/// copy and, in orange, what asks for an action.
/// </summary>
internal static class GoogleBadges
{
    public static IReadOnlyList<(string Text, bool Warn)> Of(GooglePagesSettings slides, GoogleState state, IStringLocalizer<GooglePageText> text, IStringLocalizer<PlaylistText> words)
    {
        var kind = KindOf(slides);
        var badges = new List<(string, bool)>();
        if (slides.Pages.Count > 0 || kind == GoogleFileKind.Slides)
        {
            badges.Add((slides.PlayedCount == 1 ? text.Of(kind, "BadgeOneSlide") : text.Of(kind, "BadgeSlides", slides.PlayedCount), false));
        }

        if (slides is GoogleDocsSettings document)
        {
            badges.Add((text["DocsLayout_" + document.Layout], false));
        }

        if (slides.PlayedCount > 1 && slides is not GoogleDocsSettings { Layout: GoogleDocsSettings.Scroll or GoogleDocsSettings.Two })
        {
            badges.Add((text.Of(kind, "BadgeEach", slides.SecondsPerPage), false));
        }

        if (slides is not GoogleDocsSettings && ContentBadges.Transition(slides.Transition, slides.TransitionSpeed, words) is { } transition)
        {
            badges.Add((transition, false));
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
            badges.Add((text.Of(kind, "ProblemGone"), true));
        }
        else if (state.Failed(slides) is { } problem)
        {
            badges.Add((text.Of(kind, "Problem" + problem), true));
        }
        else if (state.Unfit(slides) is { } unfit)
        {
            badges.Add((text.Of(kind, "BadgeUnfit" + unfit), true));
        }
        else if (state.Running(slides) is null && state.Changed(slides))
        {
            badges.Add((text.Of(kind, "BadgeChanged"), true));
        }

        return badges;
    }

    /// <summary>« Préparation · diapositive 2 sur 6 », or « Mise à jour · … » for an update, while the copy runs; null otherwise. <see cref="Step"/> writes it.</summary>
    public static (string Key, int Slide, int Total)? Progress(GooglePagesSettings slides, GoogleState state)
    {
        if (state.Running(slides) is not { } copy)
        {
            return null;
        }

        // The pages of a document are counted once Google gave them.
        var total = copy.SlideCount;
        return (slides.UpdateId is null ? "BadgePreparing" : "UpdatingSlide", Math.Min(copy.Slides.Count + 1, total), total);
    }

    /// <summary>« Préparation » alone while the pages are not counted yet.</summary>
    public static string Step((string Key, int Slide, int Total) progress, GooglePagesSettings slides, IStringLocalizer<GooglePageText> text) =>
        progress.Total == 0 ? text[progress.Key + "First"] : text.Of(KindOf(slides), progress.Key, progress.Slide, progress.Total);

    public static GoogleFileKind KindOf(GooglePagesSettings slides) => slides is GoogleDocsSettings ? GoogleFileKind.Docs : GoogleFileKind.Slides;

    /// <summary>« Repris de Google le 21 déc. » (« Mis à jour automatiquement le … ») once copied, « En cours » before; null when the first copy failed.</summary>
    public static string? When(GooglePagesSettings slides, GoogleState state, TimeZoneInfo zone, IStringLocalizer<GooglePageText> text, string format = "ShortFormat") =>
        slides.CopiedAt is { } at
            ? text.Of(KindOf(slides), slides.AutoUpdated ? "AutoUpdated" : "Taken", TimeZoneInfo.ConvertTime(at, zone).ToString(text[format].Value, CultureInfo.CurrentCulture)).Value
            : state.First is { State: GoogleCopyState.Failed } ? null : text["Running"].Value;
}
