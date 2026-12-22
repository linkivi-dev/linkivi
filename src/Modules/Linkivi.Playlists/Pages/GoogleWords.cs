using Linkivi.Google.Contracts;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The words of the windows shared by the Google applications: those of Google Slides, unless the application has its own (« SheetsPickTitle »
/// beside « PickTitle »).
/// </summary>
internal static class GoogleWords
{
    public static LocalizedString Of(this IStringLocalizer<GooglePageText> text, GoogleFileKind kind, string key, params object[] args) =>
        kind != GoogleFileKind.Slides && text[kind + key, args] is { ResourceNotFound: false } own ? own : text[key, args];

    /// <summary>The kind of file of a Google application; null for another application.</summary>
    public static GoogleFileKind? KindOf(string? application) => application switch
    {
        Applications.GoogleSlides => GoogleFileKind.Slides,
        Applications.GoogleSheets => GoogleFileKind.Sheets,
        Applications.GoogleDocs => GoogleFileKind.Docs,
        Applications.GoogleDrive => GoogleFileKind.Drive,
        _ => null,
    };

    public static string ApplicationOf(GoogleFileKind kind) => kind switch
    {
        GoogleFileKind.Sheets => Applications.GoogleSheets,
        GoogleFileKind.Docs => Applications.GoogleDocs,
        GoogleFileKind.Drive => Applications.GoogleDrive,
        _ => Applications.GoogleSlides,
    };

    /// <summary>« 6 diapositives · modifiée le 21 déc. », « Image · modifié le 12 déc. »; Google does not say how many pages a document has.</summary>
    public static string Meta(this IStringLocalizer<GooglePageText> text, GoogleFile file, TimeZoneInfo zone)
    {
        var day = file.UpdatedAt is { } at ? TimeZoneInfo.ConvertTime(at, zone).ToString(text["ShortFormat"].Value, System.Globalization.CultureInfo.CurrentCulture) : null;
        if (file.Kind == GoogleFileKind.Docs)
        {
            return day is null ? "" : text["DocsMetaChanged", day];
        }

        var what = What(text, file);
        return day is null ? what : text["MetaChanged", what, day];
    }

    /// <summary>« 6 diapositives », « 3 onglets », « Vidéo »; the name of the application for a document.</summary>
    public static string What(IStringLocalizer<GooglePageText> text, GoogleFile file) => file.Kind switch
    {
        GoogleFileKind.Drive => text["DriveForm" + (file.Form ?? DriveForm.Image)],
        GoogleFileKind.Sheets => file.Tabs.Count == 1 ? text["TabsOne"] : text["TabsMany", file.Tabs.Count],
        GoogleFileKind.Slides => file.Slides == 1 ? text["SlidesOne"] : text["SlidesMany", file.Slides],
        _ => "Google Docs",
    };

    /// <summary>« Lu aujourd’hui à 09 h 42 », or « Lu le 21 déc. à 09 h 42 », at the company's time.</summary>
    public static string ReadAt(this IStringLocalizer<GooglePageText> text, DateTimeOffset at, TimeZoneInfo zone, DateTimeOffset now)
    {
        var (local, today) = (TimeZoneInfo.ConvertTime(at, zone), TimeZoneInfo.ConvertTime(now, zone));
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var time = local.ToString(text["TimeFormat"].Value, culture);
        return local.Date == today.Date ? text["ReadToday", time] : text["ReadOn", local.ToString(text["ShortFormat"].Value, culture), time];
    }
}
