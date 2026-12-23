using System.Globalization;
using Linkivi.Media.Contracts;
using Linkivi.Monitoring.Alerts;
using Linkivi.Monitoring.Health;
using Microsoft.Extensions.Localization;

namespace Linkivi.Monitoring.Pages;

/// <summary>What the page and the alerts say of each light, in the current language.</summary>
internal sealed class HealthWords(IStringLocalizer<HealthText> t)
{
    /// <summary>Where the reader is; the server's own hour when nothing tells it, as in an alert.</summary>
    public TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Local;

    /// <summary>The line of the summary, and the first sentence of the alert.</summary>
    public string Point(HealthKey key, HealthSnapshot now)
    {
        switch (key)
        {
            case HealthKey.Conversion:
                var stuck = now.Conversions.Videos.First(v => v.State == ConversionState.Stuck);
                return t["Point_Conversion", Length(now.At - stuck.Since), Many("Waiting", Waiting(now))];
            case HealthKey.Screens:
                var lost = now.Application.Screens;
                return t["Point_Screens", lost.Lost, lost.Lost + lost.Online, lost.LostClients];
            case HealthKey.Emails:
                return now.Application.Emails.Broken ? t["Point_EmailsBroken"] : Many("EmailsFailed", now.Application.Emails.Failed);
            case HealthKey.Payments:
                return Many("Undelivered", now.Application.Payments!.Undelivered!.Value);
            case HealthKey.ObjectStorage or HealthKey.Canva or HealthKey.Google or HealthKey.Weather:
                return t["Point_Service", t["Name_" + key], HealthRules.CallsOf(key, now)!.Failures];
            case HealthKey.Deployment:
                return t[$"Point_{now.LastRun!.Action}_{now.LastRun.Result}"];
            case HealthKey.Backup:
                return HealthRules.Backup(now) is var finding && now.Server.Backup.Success is { } success && finding is BackupFinding.Failed or BackupFinding.Late
                    ? t["Point_Backup_Old", Length(now.At - success.At)]
                    : t["Point_Backup_" + finding];
            case HealthKey.Certificates:
                var first = now.Server.Certificates.OrderBy(c => c.EndsAt ?? DateTimeOffset.MinValue).First();
                return first.EndsAt is not { } end ? t["Point_CertificateNone", first.Host]
                    : end <= now.At ? t["Point_CertificateOver", first.Host]
                    : t["Point_Certificate", first.Host, Length(end - now.At)];
            case HealthKey.Disk:
                return t["Point_Disk", now.Server.Disk!.Percent];
            case HealthKey.Memory:
                return t["Point_Memory", now.Server.Memory!.Percent];
            case HealthKey.PcCopy:
                return now.CopiedOn is { } day ? t["Point_PcCopy", Many("Days", HealthRules.DaysSince(day, now.At))] : t["Point_PcCopyNever"];
            case HealthKey.WorkFiles:
                return t["Point_WorkFiles", Many("Files", now.Conversions.ForgottenFiles), Size(now.Conversions.ForgottenBytes)];
            case HealthKey.Updates:
                return now.Server.Updates is { Security: > 0 and var security } ? Many("Security", security) : t["Point_Restart"];
            default:
                return t["Point_" + key];
        }
    }

    /// <summary>What to do, in the alert; only for the lights that send one.</summary>
    public string Advice(HealthKey key, HealthSnapshot now)
    {
        if (key == HealthKey.Conversion)
        {
            var stuck = now.Conversions.Videos.First(v => v.State == ConversionState.Stuck);
            return t["Advice_Conversion", Client(stuck.OrganizationId, now), Hour(stuck.Since + IVideoConversions.SetAsideAfter)];
        }

        return key == HealthKey.Disk ? t["Advice_Disk", Full(now.DaysToFull)]
            : AlertRules.KindOf(key) == AlertKind.Application ? t["Advice_" + (HealthRules.IsOutside(key) ? "Service" : key.ToString())]
            : t["Advice_Command", Command(key, now) ?? ""];
    }

    /// <summary>The command that repairs, to copy on the server: Linkivi has no right to run it (administration.md, rule 28).</summary>
    public static string? Command(HealthKey key, HealthSnapshot now) => key switch
    {
        HealthKey.Backup => HealthRules.Backup(now) switch
        {
            BackupFinding.NotInstalled or BackupFinding.Silent => "sudo bash /opt/linkivi-src/scripts/installer-sauvegarde.sh",
            BackupFinding.Off => "sudo systemctl enable --now linkivi-sauvegarde.timer",
            BackupFinding.Failed or BackupFinding.Late => "sudo linkivi-sauvegarde",
            _ => null,
        },
        HealthKey.Caddy => "sudo systemctl restart caddy",
        HealthKey.Certificates => "sudo journalctl -u caddy --since -2d | grep -i certificate",
        HealthKey.Updates => now.Server.Updates switch
        {
            { Pending: > 0 } => "sudo apt update && sudo apt upgrade",
            { Restart: true } => "sudo reboot",
            _ => null,
        },
        _ => null,
    };

    public static int Waiting(HealthSnapshot now) => now.Conversions.Videos.Count(v => v.State == ConversionState.Waiting);

    /// <summary>« Horizon SA »; a dash when the client has just been erased.</summary>
    public static string Client(Guid organization, HealthSnapshot now) => now.Clients.GetValueOrDefault(organization, "–");

    /// <summary>« 1:12:00 · 1,8 Go »: never the name of the video.</summary>
    public string Video(VideoConversion video)
    {
        var length = TimeSpan.FromSeconds(video.Seconds).ToString(video.Seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
        return string.Join(" · ", new[] { video.Seconds > 0 ? length : "", video.Bytes > 0 ? Size(video.Bytes) : "" }.Where(p => p.Length > 0));
    }

    /// <summary>« Plein dans environ 5 mois à ce rythme. »</summary>
    public string Full(int? days) => days switch
    {
        null => t["FullUnknown"],
        > 365 => t["FullLate"],
        >= 60 => t["FullIn", Many("Months", days.Value / 30)],
        _ => t["FullIn", Many("Days", days.Value)],
    };

    /// <summary>« 28 minutes », « 45 heures », « 12 jours »; rounded down.</summary>
    public string Length(TimeSpan length) => length switch
    {
        { TotalMinutes: < 1 } => t["LessThanAMinute"],
        { TotalMinutes: < 60 } => Many("Minutes", (int)length.TotalMinutes),
        { TotalHours: < 48 } => Many("Hours", (int)length.TotalHours),
        _ => Many("Days", (int)length.TotalDays),
    };

    public string Many(string key, int count) => t[count == 0 && !t[key + "_0"].ResourceNotFound ? key + "_0" : key + (count == 1 ? "_1" : "_n"), count];

    public string Size(long bytes) => bytes switch
    {
        < 1L << 20 => t["Size_KB", Math.Ceiling(bytes / 1024d)],
        < 1L << 30 => t["Size_MB", (bytes / (double)(1L << 20)).ToString("0", CultureInfo.CurrentCulture)],
        _ => t["Size_GB", (bytes / (double)(1L << 30)).ToString("0.#", CultureInfo.CurrentCulture)],
    };

    public string Moment(DateTimeOffset at) => Here(at).ToString("d MMMM yyyy, HH:mm", CultureInfo.CurrentCulture);

    public string Day(DateTimeOffset at) => Here(at).ToString("d MMMM yyyy", CultureInfo.CurrentCulture);

    public string Hour(DateTimeOffset at) => Here(at).ToString("HH:mm", CultureInfo.CurrentCulture);

    public DateOnly Date(DateTimeOffset at) => DateOnly.FromDateTime(Here(at).DateTime);

    /// <summary>Before 6 o'clock of the same day.</summary>
    public bool IsLastNight(DateTimeOffset at, DateTimeOffset now) => Date(at) == Date(now) && Here(at).Hour < 6;

    /// <summary>« il y a 3 jours », « aujourd'hui ».</summary>
    public string Ago(DateOnly day, DateTimeOffset now) => Date(now).DayNumber - day.DayNumber is > 0 and var days ? t["Ago", Many("Days", days)] : t["Today"];

    public static string Upper(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];

    public static string Tag(HealthLevel level) => level switch
    {
        HealthLevel.Good => "tag tag-ok",
        HealthLevel.Watch => "tag tag-warn",
        HealthLevel.Problem => "tag tag-off",
        _ => "tag",
    };

    public static string Tag(ConversionState state) => state switch
    {
        ConversionState.Running => "tag tag-sync",
        ConversionState.Stuck => "tag tag-off",
        ConversionState.Failed => "tag tag-warn",
        _ => "tag",
    };

    private DateTimeOffset Here(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone);
}
