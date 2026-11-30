using Microsoft.Extensions.Caching.Memory;

namespace Linkivi.Accounts;

/// <summary>
/// Counts failed sign-ins for addresses that have no account, with the same rule as Identity's
/// lockout (5 failures, 15 minutes). An unknown address then answers exactly like a known one,
/// so nobody can learn which addresses have an account.
/// </summary>
public sealed class SignInGuard(IMemoryCache cache, TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

    public TimeSpan? LockedFor(string normalizedEmail) =>
        cache.TryGetValue(Key(normalizedEmail), out Failures? failures) && failures!.LockedUntil is { } until && until > clock.GetUtcNow()
            ? until - clock.GetUtcNow()
            : null;

    /// <summary>Records a failure; returns how long the address is now locked, if it is.</summary>
    public TimeSpan? Fail(string normalizedEmail)
    {
        var failures = cache.GetOrCreate(Key(normalizedEmail), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = LockoutTime;
            return new Failures();
        })!;
        lock (failures)
        {
            failures.Count++;
            if (failures.Count >= MaxFailures)
            {
                failures.Count = 0;
                failures.LockedUntil = clock.GetUtcNow() + LockoutTime;
            }
        }

        return LockedFor(normalizedEmail);
    }

    private static string Key(string normalizedEmail) => "sign-in-failures:" + normalizedEmail;

    private sealed class Failures
    {
        public int Count { get; set; }

        public DateTimeOffset? LockedUntil { get; set; }
    }
}
