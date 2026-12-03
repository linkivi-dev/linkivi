using System.Globalization;
using Linkivi.Screens.Schedules;
using Microsoft.Extensions.Localization;

namespace Linkivi.Screens.Pages;

/// <summary>A schedule said in plain words (ecrans.md, rules 33 and 35): « Du lundi au vendredi, de 11:30 à 14:00 ».</summary>
internal static class ScheduleText
{
    /// <summary>One colour per schedule, in the order of the list.</summary>
    private static readonly string[] Colors = ["#2f6fad", "#7b5cc4", "#d9822b", "#3a9399", "#c2410c", "#4f6bed", "#b5478a", "#5a8f3a"];

    public static string Color(int index) => Colors[index % Colors.Length];

    public static string Time(int minutes) => $"{minutes / 60 % 24:00}:{minutes % 60:00}";

    public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>« 11:30 » read back as minutes after midnight; « 24:00 » is the end of the day.</summary>
    public static int? Minutes(string? typed) =>
        typed == "24:00" ? AgendaSlot.DayMinutes
        : TimeOnly.TryParseExact(typed, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? (time.Hour * 60) + time.Minute
        : null;

    /// <summary>The name of a day, Monday 0.</summary>
    public static string Day(int index) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)((index + 1) % 7));

    public static string DayLetter(int index) => CultureInfo.CurrentCulture.DateTimeFormat.GetShortestDayName((DayOfWeek)((index + 1) % 7))[..1].ToUpperInvariant();

    public static string Days(int days, IStringLocalizer<ScreenText> t) => (days & AgendaSlot.AllDays) switch
    {
        AgendaSlot.AllDays => t["EveryDay"],
        0b001_1111 => t["Weekdays"],
        0b110_0000 => t["Weekend"],
        var some => Capital(string.Join(", ", Enumerable.Range(0, 7).Where(i => (some & (1 << i)) != 0).Select(Day))),
    };

    public static string Hours(int start, int end, IStringLocalizer<ScreenText> t) =>
        start == 0 && end == AgendaSlot.DayMinutes ? t["AllDayLower"]
        : end <= start ? t["FromToNextDay", Time(start), Time(end)]
        : t["FromTo", Time(start), Time(end)];

    public static string Period(DateOnly? from, DateOnly? to, IStringLocalizer<ScreenText> t) => (from, to) switch
    {
        (null, null) => t["NoEnd"],
        ({ } a, { } b) when a == b => t["OnDay", Date(a)],
        ({ } a, { } b) => t["FromDayToDay", Date(a), Date(b)],
        ({ } a, null) => t["FromDay", Date(a)],
        (null, { } b) => t["UntilDay", Date(b)],
    };

    /// <summary>« Du lundi au vendredi, de 11:30 à 14:00 · Sans fin ».</summary>
    public static string When(PlaylistSchedule s, IStringLocalizer<ScreenText> t) =>
        $"{Days(s.Days, t)}, {Hours(s.Start, s.End, t)} · {Period(s.From, s.To, t)}";

    private static string Date(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    public static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
}
