using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Organizations.Management;

/// <summary>
/// Invitation links opened from an e-mail. The person may be signed in and working in another
/// organization, so the invitation is read and accepted outside the current one.
/// </summary>
internal sealed class Invitations(IServiceScopeFactory scopes, TimeProvider clock) : IInvitations
{
    public async Task<InvitationDetails?> FindAsync(Guid id, string code, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        if (await FindInvitationAsync(db, id, code, cancellationToken).ConfigureAwait(false) is not { } invitation)
        {
            return null;
        }

        var organization = await db.Organizations.IgnoreQueryFilters()
            .SingleAsync(o => o.Id == invitation.OrganizationId, cancellationToken).ConfigureAwait(false);
        var zones = await db.Zones.IgnoreQueryFilters().Where(z => z.OrganizationId == invitation.OrganizationId)
            .ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        return new InvitationDetails(
            invitation.Id, invitation.OrganizationId, organization.Name, invitation.Email, invitation.Role,
            invitation.AllZones ? [] : MemberService.ZoneNames(invitation.ZoneIds, zones), invitation.InvitedBy, State(invitation));
    }

    /// <summary>
    /// Once only: a second click, or a cancellation or a resend at the same moment, makes the
    /// other attempt fail (row version, and one membership per account). The caller has checked
    /// that the account has the invited address.
    /// </summary>
    public async Task<bool> AcceptAsync(Guid id, string code, Guid accountId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        if (await FindInvitationAsync(db, id, code, cancellationToken).ConfigureAwait(false) is not { } invitation
            || State(invitation) != InvitationState.Valid)
        {
            return false;
        }

        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Enter(invitation.OrganizationId);
        invitation.Status = InvitationStatus.Accepted;
        var zones = await db.Zones.ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        db.JournalEntries.Add(new JournalEntry
        {
            Id = Guid.CreateVersion7(),
            At = clock.GetUtcNow(),
            ActorId = accountId,
            Action = JournalAction.InvitationAccepted,
            TargetId = accountId,
            Details = new JournalDetails { Role = invitation.Role, Scope = JournalWriter.Scope(invitation.AllZones, invitation.ZoneIds, zones) },
        });
        if (!await db.Memberships.AnyAsync(m => m.AccountId == accountId, cancellationToken).ConfigureAwait(false))
        {
            db.Memberships.Add(new Membership
            {
                Id = Guid.CreateVersion7(),
                AccountId = accountId,
                Role = invitation.Role,
                AllZones = invitation.AllZones,
                ZoneIds = invitation.ZoneIds,
                CreatedAt = clock.GetUtcNow(),
            });
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    private static async Task<Invitation?> FindInvitationAsync(OrganizationsDbContext db, Guid id, string code, CancellationToken cancellationToken)
    {
        var invitation = await db.Invitations.IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false);
        return invitation is not null && InvitationCodes.Matches(code, invitation.CodeHash) ? invitation : null;
    }

    private InvitationState State(Invitation invitation) => invitation.Status switch
    {
        InvitationStatus.Cancelled => InvitationState.Cancelled,
        InvitationStatus.Accepted => InvitationState.Accepted,
        _ when invitation.ExpiresAt <= clock.GetUtcNow() => InvitationState.Expired,
        _ => InvitationState.Valid,
    };
}
