using System.Reflection;
using Linkivi.Monitoring.Data;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Monitoring.Errors;

/// <summary>A line of « Dernières erreurs »: the same error over the last days.</summary>
public sealed record ErrorLine(string Key, string Source, string Message, string Detail, int Count, DateTimeOffset LastAt, string Version);

/// <summary>Keeps the errors grouped by day for 30 days, and shows those of the last 7 (administration.md, rule 35).</summary>
internal sealed class ErrorBook(MonitoringDbContext db, ErrorLog log, TimeProvider clock)
{
    public const int ShownDays = 7;
    private const int KeptDays = 30;
    private const int Lines = 20;

    /// <summary>The short number of the version put on the server, as deployer.sh shows it.</summary>
    public static string Version { get; } = Commit();

    public async Task KeepAsync(CancellationToken cancellationToken)
    {
        var taken = log.Take();
        try
        {
            await WriteAsync(taken, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            log.Return(taken);
            throw;
        }

        var oldest = Today().AddDays(-KeptDays);
        await db.Errors.Where(e => e.Day < oldest).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ErrorLine>> ReadAsync(CancellationToken cancellationToken = default)
    {
        var since = Today().AddDays(1 - ShownDays);
        var days = await db.Errors.AsNoTracking().Where(e => e.Day >= since).ToListAsync(cancellationToken).ConfigureAwait(false);
        return
        [
            .. days.GroupBy(d => d.Key).Select(g => (Last: g.MaxBy(d => d.LastAt)!, Count: g.Sum(d => d.Count)))
                .OrderByDescending(e => e.Last.LastAt).Take(Lines)
                .Select(e => new ErrorLine(e.Last.Key, e.Last.Source, e.Last.Message, e.Last.Detail, e.Count, e.Last.LastAt, e.Last.Version)),
        ];
    }

    private async Task WriteAsync(IReadOnlyList<SeenError> errors, CancellationToken cancellationToken)
    {
        var today = Today();
        foreach (var error in errors)
        {
            var row = await db.Errors.FindAsync([error.Key, today], cancellationToken).ConfigureAwait(false)
                ?? db.Errors.Add(new ErrorDay { Key = error.Key, Day = today, Source = Cut(error.Source, 200), Message = error.Message }).Entity;
            row.Count += error.Count;
            row.LastAt = error.LastAt;
            row.Detail = error.Detail;
            row.Version = Version;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..length];

    private static string Commit()
    {
        var full = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var version = full.Split('+') is [_, { Length: >= 7 } sha] ? sha[..7] : full;
        return Cut(version, 40);
    }
}
