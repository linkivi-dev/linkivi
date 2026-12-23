using Linkivi.Notifications.Contracts;
using Linkivi.Notifications.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Notifications;

/// <summary>What became of an e-mail; neither its address nor its subject is kept.</summary>
internal sealed class EmailLogRow
{
    /// <summary>The same for every try of an e-mail.</summary>
    public Guid Id { get; set; }

    /// <summary>The last try.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>Null once it left.</summary>
    public EmailTrouble? Trouble { get; set; }
}

/// <summary>Keeps for 30 days how each e-mail went (administration.md, rule 34).</summary>
internal sealed class EmailJournal(IServiceScopeFactory scopes, TimeProvider clock) : IEmailPulse
{
    /// <summary>So many failures in a row: the e-mails no longer leave.</summary>
    private const int InARow = 3;

    private static readonly TimeSpan Kept = TimeSpan.FromDays(30);
    private static readonly TimeSpan Shown = TimeSpan.FromHours(24);

    public async Task NoteAsync(Guid id, EmailTrouble? trouble, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var now = clock.GetUtcNow();
        var known = await db.EmailLog.Where(e => e.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.At, now).SetProperty(e => e.Trouble, trouble), cancellationToken).ConfigureAwait(false);
        if (known == 0)
        {
            db.EmailLog.Add(new EmailLogRow { Id = id, At = now, Trouble = trouble });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await db.EmailLog.Where(e => e.At < now - Kept).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<EmailPulse> ReadAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var since = clock.GetUtcNow() - Shown;
        var last = await db.EmailLog.Where(e => e.At > since).OrderByDescending(e => e.At).Select(e => new { e.At, e.Trouble })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // What failed before the settings were saved again says nothing of the new ones.
        var saved = await db.EmailSettings.Select(s => (DateTimeOffset?)s.SavedAt).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var recent = last.Where(e => saved is null || e.At > saved).Take(InARow).ToList();
        return new EmailPulse(
            last.Count(e => e.Trouble is null), last.Count(e => e.Trouble is not null), last.Find(e => e.Trouble is not null)?.Trouble,
            recent.Count == InARow && recent.TrueForAll(e => e.Trouble is not null));
    }
}
