using System.Globalization;
using Linkivi.Screens.Remote;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages.Remote;

/// <summary>Marker for the texts of the actions at a distance (<c>Resources/Pages/Remote/RemoteText.resx</c>).</summary>
public sealed class RemoteText;

/// <summary>How the pages say the actions at a distance (ecrans.md, rules 52 to 59).</summary>
internal static class RemoteWords
{
    /// <summary>« 13:20 » for today, « 23 déc. 13:20 » otherwise.</summary>
    public static string Moment(DateTime local, bool today) =>
        today ? ScheduleText.Time(local) : $"{local.ToString("d MMM", CultureInfo.CurrentCulture)} {ScheduleText.Time(local)}";

    /// <summary>« 22:30 » for today, « demain 06:00 », « 28 déc. 06:00 » later.</summary>
    public static string Coming(DateTime local, DateTime now, IStringLocalizer<RemoteText> t) =>
        local.Date == now.Date.AddDays(1) ? t["Tomorrow", ScheduleText.Time(local)] : Moment(local, local.Date == now.Date);

    /// <summary>« En veille depuis 13:20, par Claire Martin », or « En veille jusqu'à demain 07:00, par… » (rule 53).</summary>
    public static string Sleep(HandSleep sleep, DateTime now, IStringLocalizer<RemoteText> t)
    {
        var when = sleep.Until is { } until
            ? until.Date > now.Date.AddDays(1) ? t["SleepUntilDay", Moment(until, today: false)]
            : t[until.Date > now.Date ? "SleepUntilTomorrow" : "SleepUntil", ScheduleText.Time(until)]
            : t["SleepSince", Moment(sleep.Since, sleep.Today)];
        return sleep.By is { } by ? t["SleepBy", when, by] : when;
    }

    public static string Change(ScreenChange change, IStringLocalizer<RemoteText> t) =>
        change.Name is { } name ? t[$"Change{change.Kind}", name] : t[$"Change{change.Kind}None"];

    /// <summary>« À jour, publié hier à 17:40 », « 2 changements attendent « Publier » » or « Envoi à l'écran… 40 % ».</summary>
    public static string Publication(RemoteView view, IStringLocalizer<RemoteText> t) =>
        view.Refresh is { } percent ? t["Sending", percent]
        : view.Waiting > 0 ? t[view.Waiting == 1 ? "WaitingOne" : "WaitingMany", view.Waiting]
        : view.PublishedAt is { } at ? t[view.PublishedToday ? "PublishedAt" : "PublishedOn", Moment(at, view.PublishedToday)]
        : t["UpToDate"];
}
