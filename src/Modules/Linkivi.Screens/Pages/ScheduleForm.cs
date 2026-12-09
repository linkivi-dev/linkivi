using System.Globalization;
using Linkivi.Screens.Schedules;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Screens.Pages;

/// <summary>A screen or a zone that a schedule can aim at; the detail is the zone of a screen.</summary>
public sealed record ScreenOption(Guid Id, string Name, string? Detail = null);

/// <summary>The fields of « Programmer une liste » as typed, shown again when one is refused (ecrans.md, rules 32 and 35).</summary>
public sealed class ScheduleForm
{
    public const string All = "all";

    public const string Some = "some";

    public const string Sleep = "sleep";

    public const string NoEnd = "none";

    /// <summary>« list » or « sleep » (rule 41).</summary>
    public string Kind { get; set; } = "list";

    /// <summary>The sleep preset chosen (rule 42), kept so that « Soirs et week-end » also saves its weekend.</summary>
    public string? Preset { get; set; }

    public string? Playlist { get; set; }

    public string Target { get; set; } = "zones";

    public HashSet<Guid> Zones { get; set; } = [];

    public HashSet<Guid> Screens { get; set; } = [];

    public string DaysMode { get; set; } = All;

    public HashSet<int> Days { get; set; } = [];

    public string HoursMode { get; set; } = All;

    public string Start { get; set; } = "08:00";

    public string End { get; set; } = "12:00";

    public string PeriodMode { get; set; } = NoEnd;

    public string? From { get; set; }

    public string? To { get; set; }

    internal static ScheduleForm Of(PlaylistSchedule s) => new()
    {
        Kind = s.Kind == ScheduleKind.Sleep ? Sleep : "list",
        Playlist = s.Kind == ScheduleKind.Scene ? ScreenShow.ScenePrefix + s.SceneId : s.PlaylistId?.ToString(),
        Target = s.Target.ToString().ToLowerInvariant(),
        Zones = s.Target == ScheduleTarget.Zones ? [.. s.Targets] : [],
        Screens = s.Target == ScheduleTarget.Screens ? [.. s.Targets] : [],
        DaysMode = s.Days == AgendaSlot.AllDays ? All : Some,
        Days = [.. Enumerable.Range(0, 7).Where(i => (s.Days & (1 << i)) != 0)],
        HoursMode = s.Start == 0 && s.End == AgendaSlot.DayMinutes ? All : Some,
        Start = ScheduleText.Time(s.Start),
        End = s.End == AgendaSlot.DayMinutes ? "24:00" : ScheduleText.Time(s.End),
        PeriodMode = s.From is null && s.To is null ? NoEnd : Some,
        From = s.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        To = s.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// The posted form (rule 35 bis): the switches « Toute la journée » and « Sans fin » post « all » and « none » when on; the days
    /// are always the boxes ticked, « days-mode » kept for callers that still say « all ».
    /// </summary>
    public static ScheduleForm Read(IFormCollection form) => new()
    {
        Kind = form["kind"] == Sleep ? Sleep : "list",
        Preset = form["preset"].ToString() is { Length: > 0 } preset ? preset : null,
        Playlist = form["playlist"].ToString(),
        Target = form["target"].ToString() is var target && target is "all" or "zones" or "screens" ? target : "zones",
        Zones = [.. Guids(form["zone"])],
        Screens = [.. Guids(form["screen"])],
        DaysMode = form["days-mode"] == Some ? Some : All,
        Days = [.. form["day"].Select(d => int.TryParse(d, CultureInfo.InvariantCulture, out var i) ? i : -1).Where(i => i is >= 0 and < 7)],
        HoursMode = form["hours-mode"] == All ? All : Some,
        Start = form["start"].ToString(),
        End = form["end"].ToString(),
        PeriodMode = form["period-mode"] == NoEnd ? NoEnd : Some,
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

        var show = ScreenShow.Parse(Playlist);
        var kind = Kind == Sleep ? ScheduleKind.Sleep : show.Scene is not null ? ScheduleKind.Scene : ScheduleKind.List;
        return new ScheduleInput(
            kind, show.Playlist, target,
            target == ScheduleTarget.Zones ? [.. Zones] : target == ScheduleTarget.Screens ? [.. Screens] : [], days, start, end, from, to)
        {
            SceneId = show.Scene,
        };
    }

    /// <summary>
    /// A sleep from a preset (rule 42): « evenings » (weekdays 20:00 to 06:30; its weekend is <see cref="Weekend"/>), « nights »
    /// (every day 22:00 to 06:00) or « weekend » (Saturday and Sunday all day). Null for an unknown preset.
    /// </summary>
    public static ScheduleForm? FromPreset(string? name) => name switch
    {
        "evenings" => new() { Kind = Sleep, Preset = name, DaysMode = Some, Days = [0, 1, 2, 3, 4], HoursMode = Some, Start = "20:00", End = "06:30" },
        "nights" => new() { Kind = Sleep, Preset = name, HoursMode = Some, Start = "22:00", End = "06:00" },
        "weekend" => new() { Kind = Sleep, Preset = name, DaysMode = Some, Days = [5, 6] },
        _ => null,
    };

    /// <summary>The weekend that comes with « Soirs et week-end », on the same screens.</summary>
    internal ScheduleForm Weekend() => new() { Kind = Sleep, Target = Target, Zones = Zones, Screens = Screens, DaysMode = Some, Days = [5, 6] };

    private static DateOnly? Date(string? typed) =>
        DateOnly.TryParseExact(typed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static IEnumerable<Guid> Guids(IEnumerable<string?> values) =>
        values.Select(v => Guid.TryParse(v, out var id) ? id : Guid.Empty).Where(id => id != Guid.Empty);
}
