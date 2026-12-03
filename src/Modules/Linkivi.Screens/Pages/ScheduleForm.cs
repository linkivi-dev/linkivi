using System.Globalization;
using Linkivi.Screens.Schedules;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages;

/// <summary>A screen that a schedule can aim at.</summary>
public sealed record ScreenOption(Guid Id, string Name);

/// <summary>The fields of « Programmer une liste » as typed, shown again when one is refused (ecrans.md, rules 32 and 35).</summary>
public sealed class ScheduleForm
{
    public const string All = "all";

    public const string Some = "some";

    public string? Playlist { get; set; }

    public string Target { get; set; } = "zones";

    public HashSet<Guid> Zones { get; set; } = [];

    public HashSet<Guid> Screens { get; set; } = [];

    public string DaysMode { get; set; } = All;

    public HashSet<int> Days { get; set; } = [];

    public string HoursMode { get; set; } = All;

    public string Start { get; set; } = "08:00";

    public string End { get; set; } = "12:00";

    public string PeriodMode { get; set; } = "none";

    public string? From { get; set; }

    public string? To { get; set; }

    internal static ScheduleForm Of(PlaylistSchedule s) => new()
    {
        Playlist = s.PlaylistId.ToString(),
        Target = s.Target.ToString().ToLowerInvariant(),
        Zones = s.Target == ScheduleTarget.Zones ? [.. s.Targets] : [],
        Screens = s.Target == ScheduleTarget.Screens ? [.. s.Targets] : [],
        DaysMode = s.Days == AgendaSlot.AllDays ? All : Some,
        Days = [.. Enumerable.Range(0, 7).Where(i => (s.Days & (1 << i)) != 0)],
        HoursMode = s.Start == 0 && s.End == AgendaSlot.DayMinutes ? All : Some,
        Start = ScheduleText.Time(s.Start),
        End = s.End == AgendaSlot.DayMinutes ? "24:00" : ScheduleText.Time(s.End),
        PeriodMode = s.From is null && s.To is null ? "none" : Some,
        From = s.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        To = s.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    };

    public static ScheduleForm Read(IFormCollection form) => new()
    {
        Playlist = form["playlist"].ToString(),
        Target = form["target"].ToString() is var target && target is "all" or "zones" or "screens" ? target : "zones",
        Zones = [.. Guids(form["zone"])],
        Screens = [.. Guids(form["screen"])],
        DaysMode = form["days-mode"] == Some ? Some : All,
        Days = [.. form["day"].Select(d => int.TryParse(d, CultureInfo.InvariantCulture, out var i) ? i : -1).Where(i => i is >= 0 and < 7)],
        HoursMode = form["hours-mode"] == Some ? Some : All,
        Start = form["start"].ToString(),
        End = form["end"].ToString(),
        PeriodMode = form["period-mode"] == Some ? Some : "none",
        From = form["from"].ToString(),
        To = form["to"].ToString(),
    };

    /// <summary>What the service checks; an hour or a date that cannot be read is refused as such.</summary>
    internal ScheduleInput Input()
    {
        var target = Target switch { All => ScheduleTarget.All, "screens" => ScheduleTarget.Screens, _ => ScheduleTarget.Zones };
        var days = DaysMode == All ? AgendaSlot.AllDays : Days.Aggregate(0, (mask, d) => mask | (1 << d));
        var (start, end) = HoursMode == All ? (0, AgendaSlot.DayMinutes) : (ScheduleText.Minutes(Start) ?? -1, ScheduleText.Minutes(End) ?? -1);
        DateOnly? from = null, to = null;
        if (PeriodMode == Some)
        {
            from = Date(From);
            to = Date(To);
            if (from is null && to is null)
            {
                (from, to) = (DateOnly.MaxValue, DateOnly.MinValue);
            }
        }

        return new ScheduleInput(
            Guid.TryParse(Playlist, out var playlist) ? playlist : null, target,
            target == ScheduleTarget.Zones ? [.. Zones] : target == ScheduleTarget.Screens ? [.. Screens] : [], days, start, end, from, to);
    }

    private static DateOnly? Date(string? typed) =>
        DateOnly.TryParseExact(typed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static IEnumerable<Guid> Guids(IEnumerable<string?> values) =>
        values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty);
}
