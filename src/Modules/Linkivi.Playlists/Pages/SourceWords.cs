using System.Globalization;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Picked;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The words of a content whose media come from a source: how its copies go, and why one is missing (applications.md, rules 135 to 137).</summary>
internal static class SourceWords
{
    private static bool Running(PickedView file) => file.State is PickedState.Copying or PickedState.Converting;

    /// <summary>The files still copied or converted, that the row follows (sources.js).</summary>
    public static IReadOnlyList<PickedView> Followed(ContentView content) => content.Origins.Where(Running).ToList();

    /// <summary>« Préparation · copie », « Préparation · conversion pour les écrans », or « Préparation · 2 sur 5 » for a slideshow; null when nothing runs.</summary>
    public static string? Progress(ContentView content, IStringLocalizer<SourceText> text)
    {
        var running = Followed(content);
        return running.Count == 0 ? null
            : (content.IsSlideshow && content.Clips.Count > 1 ? text["PreparingMany", content.Clips.Count - running.Count, content.Clips.Count]
                : text[running.All(f => f.State == PickedState.Converting) ? "Converting" : "Copying"]).Value;
    }

    /// <summary>What asks for an action: the files that could not be copied, a slideshow longer than an hour once its videos are there.</summary>
    public static IReadOnlyList<string> Warnings(ContentView content, IStringLocalizer<SourceText> text)
    {
        var failed = content.Origins.Where(f => !Running(f) && f.Problem != LibraryCopyProblem.None).ToList();
        var warnings = new List<string>();
        if (failed.Count > 0)
        {
            var missing = failed.Count(f => f.Waiting);
            warnings.Add(content.IsSlideshow && missing > 0 ? text["SomeFailed", missing] : Problem(failed[0], text));
        }

        if (content.IsSlideshow && content.Origins.Count > 0 && content.DurationSeconds > Applications.MaxSeconds)
        {
            warnings.Add(text["TooLong"]);
        }

        return warnings;
    }

    /// <summary>« Pas prêt · Immich n'a pas répondu. »; once an earlier copy plays, « Immich n'a pas répondu. La dernière copie continue de passer. ».</summary>
    public static string Problem(PickedView file, IStringLocalizer<SourceText> text)
    {
        var why = text["Problem" + file.Problem, PickerSources.NameOf(file.Source)].Value;
        return file.Waiting ? $"{text["NotReady"].Value} · {why}" : $"{why} {text["StillPlays"].Value}";
    }

    /// <summary>The length of a content is not known while its only videos are being prepared.</summary>
    public static bool LengthUnknown(ContentView content) => content.DurationSeconds == 0 && content.Origins.Any(f => f is { Video: true, Waiting: true });

    public static string CopiedOn(PickedView file, TimeZoneInfo zone, IStringLocalizer<SourceText> text, IStringLocalizer<CanvaPageText> formats) =>
        text["CopiedOn", TimeZoneInfo.ConvertTime(file.CopiedAt!.Value, zone).ToString(formats["ExportedFormat"].Value, CultureInfo.CurrentCulture)];
}
