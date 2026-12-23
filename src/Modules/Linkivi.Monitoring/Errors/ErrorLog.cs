using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Linkivi.Monitoring.Errors;

/// <summary>An error of the server's log, without the values it carried; its <paramref name="Detail"/> went through <see cref="Redaction"/>.</summary>
internal sealed record SeenError(string Key, string Source, string Message, string Detail, int Count, DateTimeOffset LastAt);

/// <summary>
/// Listens to the server's log and groups its errors in memory (administration.md, rule 35); each check hands them to
/// <see cref="ErrorBook"/>. It logs nothing itself.
/// </summary>
internal sealed class ErrorLog(TimeProvider clock) : ILoggerProvider
{
    /// <summary>Between two checks; past it, new errors are left out: the ones known already tell enough.</summary>
    private const int Limit = 200;

    /// <summary>A refused query: the code that made it logs the same failure, and creating a new database makes harmless ones.</summary>
    private const string Queries = "Microsoft.EntityFrameworkCore.Database.Command";

    private readonly ConcurrentDictionary<string, SeenError> seen = new();

    public ILogger CreateLogger(string categoryName) => new Listener(this, categoryName);

    /// <summary>The errors since the last call.</summary>
    public IReadOnlyList<SeenError> Take()
    {
        var taken = new List<SeenError>();
        foreach (var key in seen.Keys)
        {
            if (seen.TryRemove(key, out var error))
            {
                taken.Add(error);
            }
        }

        return taken;
    }

    /// <summary>Those that could not be kept come back for the next check.</summary>
    public void Return(IReadOnlyList<SeenError> errors)
    {
        foreach (var error in errors)
        {
            seen.AddOrUpdate(error.Key, error, (_, newer) => newer with { Count = newer.Count + error.Count });
        }
    }

    public void Dispose()
    {
    }

    private void Note(string category, string template, Exception? exception)
    {
        var place = Redaction.Place(exception);
        var key = Redaction.KeyOf(category, template, exception?.GetType().FullName, place);
        if (seen.Count >= Limit && !seen.ContainsKey(key))
        {
            return;
        }

        var now = clock.GetUtcNow();
        seen.AddOrUpdate(
            key,
            _ => new SeenError(key, category, Redaction.Text(template), Redaction.Detail(exception), 1, now),
            (_, known) => known with { Count = known.Count + 1, LastAt = now });
    }

    private sealed class Listener(ErrorLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel is (LogLevel.Error or LogLevel.Critical) && category != Queries;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            // The template, never the message: its values may name a client.
            var template = (state as IReadOnlyList<KeyValuePair<string, object?>>)?.FirstOrDefault(p => p.Key == "{OriginalFormat}").Value as string;
            log.Note(category, template ?? eventId.Name ?? category, exception);
        }
    }
}
