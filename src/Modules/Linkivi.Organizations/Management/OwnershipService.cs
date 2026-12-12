using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Organizations.Management;

internal enum TransferOutcome
{
    Done,
    NotOwner,
    TargetChanged,
    WrongPassword,
    LockedOut,
}

/// <summary>An administrator who can receive the ownership.</summary>
public sealed record OwnerCandidate(Guid MembershipId, string Name, string Email);

/// <summary>Passing the ownership to an active administrator (spec organisations.md, rules 14 to 16).</summary>
internal sealed class OwnershipService(
    OrganizationsDbContext db, ISignedInPerson person, IAccountDirectory accounts, IPasswordConfirmation passwords,
    IOwnershipMailer mailer, JournalWriter journal)
{
    public bool IsOwner => person.Organization is { Role: MemberRole.Owner, ReadOnly: false };

    /// <summary>The active administrators, by name.</summary>
    public async Task<IReadOnlyList<OwnerCandidate>> CandidatesAsync(CancellationToken cancellationToken = default)
    {
        Demand();
        var admins = await db.Memberships.Where(m => m.Role == MemberRole.Admin && m.IsActive)
            .Select(m => new { m.Id, m.AccountId }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var people = await accounts.FindAsync(admins.Select(a => a.AccountId), cancellationToken).ConfigureAwait(false);
        return admins.Where(a => people.ContainsKey(a.AccountId))
            .Select(a => new OwnerCandidate(a.Id, people[a.AccountId].DisplayName, people[a.AccountId].Email))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The owner types their password again; they become an administrator and the other the owner,
    /// in one transaction, since the database never allows two owners (rule 14).
    /// </summary>
    public async Task<TransferOutcome> TransferAsync(Guid membershipId, string? password, CancellationToken cancellationToken = default)
    {
        Demand();
        var me = person.Account!;
        var owner = await db.Memberships.SingleOrDefaultAsync(m => m.AccountId == me.Id && m.Role == MemberRole.Owner, cancellationToken).ConfigureAwait(false);
        if (owner is null)
        {
            return TransferOutcome.NotOwner;
        }

        var target = await db.Memberships.SingleOrDefaultAsync(
            m => m.Id == membershipId && m.Role == MemberRole.Admin && m.IsActive, cancellationToken).ConfigureAwait(false);
        if (target is null)
        {
            return TransferOutcome.TargetChanged;
        }

        switch (await passwords.CheckAsync(me.Id, password, cancellationToken).ConfigureAwait(false))
        {
            case PasswordCheck.LockedOut:
                return TransferOutcome.LockedOut;
            case PasswordCheck.Wrong:
                return TransferOutcome.WrongPassword;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        var saved = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                owner.Role = MemberRole.Admin;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                target.Role = MemberRole.Owner;
                target.AllZones = true;
                target.ZoneIds = [];
                journal.Add(JournalAction.OwnershipTransferred, target.AccountId);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
                db.ChangeTracker.Clear();
                return false;
            }
        }).ConfigureAwait(false);
        if (!saved)
        {
            return TransferOutcome.TargetChanged;
        }

        await mailer.SendAsync(new OwnershipMail(target.AccountId, person.Organization!.OrganizationName, me.DisplayName), cancellationToken).ConfigureAwait(false);
        return TransferOutcome.Done;
    }

    private void Demand()
    {
        if (!IsOwner)
        {
            throw new UnauthorizedAccessException("Only the owner transfers the ownership.");
        }
    }
}
