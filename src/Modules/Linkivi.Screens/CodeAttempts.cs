using System.Collections.Concurrent;

namespace Linkivi.Screens;

/// <summary>After 10 codes refused in 10 minutes, the person waits 10 minutes (spec ecrans.md, rule 3).</summary>
internal sealed class CodeAttempts(TimeProvider clock)
{
    public const int MaxRefusals = 10;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, Attempts> byAccount = new();

    public bool IsBlocked(Guid accountId) =>
        byAccount.TryGetValue(accountId, out var attempts) && attempts.BlockedUntil > clock.GetUtcNow();

    /// <summary>Counts a refused code; true when it is the one too many.</summary>
    public bool Refuse(Guid accountId)
    {
        var now = clock.GetUtcNow();
        var attempts = byAccount.AddOrUpdate(
            accountId,
            _ => new Attempts([now], null),
            (_, previous) => previous.Add(now, Window));
        if (attempts.Refusals.Count < MaxRefusals)
        {
            return false;
        }

        byAccount[accountId] = new Attempts([], now + Window);
        return true;
    }

    private sealed record Attempts(IReadOnlyList<DateTimeOffset> Refusals, DateTimeOffset? BlockedUntil)
    {
        public Attempts Add(DateTimeOffset now, TimeSpan window) =>
            new([.. Refusals.Where(r => r > now - window), now], BlockedUntil > now ? BlockedUntil : null);
    }
}
