using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Screens.Remote;

/// <summary>What the pages show of the actions at a distance (ecrans.md, rules 52 to 61).</summary>
internal sealed class RemoteViews(
    ScreensDbContext db, ScreenAccess access, ScreenDirectory directory, IAccountDirectory accounts, IOffers offers, RefreshProgress progress)
{
    private const int Shown = 3;

    /// <summary>Whether the offer of the organization has it (rule 61; facturation.md, rule 26).</summary>
    public async Task<bool> OfferedAsync(CancellationToken cancellationToken = default) =>
        await offers.CurrentAsync(cancellationToken).ConfigureAwait(false) is { Suspended: false } offer && offer.Plan.HasRemoteControl();

    public async Task<RemoteView?> ReadAsync(Guid screenId, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var snapshot = await directory.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Screens.AsNoTracking().SingleOrDefaultAsync(s => s.Id == screenId, cancellationToken).ConfigureAwait(false) is not { } screen
            || !access.Sees(snapshot.ZoneOf(screen)))
        {
            return null;
        }

        var commands = await db.Commands.AsNoTracking().Where(c => c.ScreenId == screenId).OrderByDescending(c => c.AskedAt).Take(Shown)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var people = await accounts.FindAsync(commands.Select(c => c.AskedBy).Distinct(), cancellationToken).ConfigureAwait(false);
        var published = screen.PublishedAt is { } at ? snapshot.At(at) : (DateTime?)null;
        return new RemoteView(
            await OfferedAsync(cancellationToken).ConfigureAwait(false),
            commands.Select(c => new RemoteLine(
                snapshot.At(c.AskedAt), IsToday(snapshot, snapshot.At(c.AskedAt)), c.Action, c.State, people.GetValueOrDefault(c.AskedBy)?.DisplayName, c.Version)).ToList())
        {
            Waiting = ScreenChange.Of(screen, snapshot).Count,
            PublishedAt = published,
            PublishedToday = published is { } day && IsToday(snapshot, day),
            Refresh = commands.FirstOrDefault(c => c.Action == RemoteAction.Publish) switch
            {
                { State: CommandState.Sent } => 0,
                { State: CommandState.Received } sent => progress.Of(sent.Id),
                _ => null,
            },
        };
    }

    private static bool IsToday(ScreenDirectory.Snapshot snapshot, DateTime local) => DateOnly.FromDateTime(local) == snapshot.Today;
}
