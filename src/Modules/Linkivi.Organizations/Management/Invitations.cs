using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Linkivi.Organizations.Management;

/// <summary>
/// Invitation links opened from an e-mail, or invitations accepted by signing in with a provider that vouches for the address. The
/// person may be signed in and working in another organization, so the invitation is read and accepted outside the current one.
/// </summary>
internal sealed class Invitations(IServiceScopeFactory scopes, TimeProvider clock) : IInvitations
{
    public async Task<InvitationDetails?> FindAsync(Guid id, string code, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        return await FindInvitationAsync(db, id, code, cancellationToken).ConfigureAwait(false) is { } invitation
            ? await DetailsAsync(db, invitation, cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <summary>
    /// Once only: a second click, or a cancellation or a resend at the same moment, makes the
    /// other attempt fail (row version, and one membership per account). The caller has checked
    /// that the account has the invited address. An account of another organization stays there (ADR 0015).
    /// </summary>
    public async Task<InvitationAcceptance> AcceptAsync(Guid id, string code, Guid accountId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        return await FindInvitationAsync(db, id, code, cancellationToken).ConfigureAwait(false) is { } invitation
            ? await AcceptAsync(scope, db, invitation, accountId, cancellationToken).ConfigureAwait(false)
            : InvitationAcceptance.Invalid;
    }

    public async Task<InvitationDetails?> PendingForAsync(string email, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        return await PendingAsync(db, email, cancellationToken).ConfigureAwait(false) is { } invitation
            ? await DetailsAsync(db, invitation, cancellationToken).ConfigureAwait(false)
            : null;
    }

    public async Task<InvitationAcceptance> AcceptPendingAsync(string email, Guid accountId, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();
        return await PendingAsync(db, email, cancellationToken).ConfigureAwait(false) is { } invitation
            ? await AcceptAsync(scope, db, invitation, accountId, cancellationToken).ConfigureAwait(false)
            : InvitationAcceptance.Invalid;
    }

    private async Task<InvitationAcceptance> AcceptAsync(
        AsyncServiceScope scope, OrganizationsDbContext db, Invitation invitation, Guid accountId, CancellationToken cancellationToken)
    {
        if (State(invitation) != InvitationState.Valid)
        {
            return InvitationAcceptance.Invalid;
        }

        var current = await db.Memberships.IgnoreQueryFilters().Where(m => m.AccountId == accountId)
            .Select(m => (Guid?)m.OrganizationId).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (current is { } other && other != invitation.OrganizationId)
        {
            return InvitationAcceptance.OtherOrganization;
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
        if (current is null)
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
            return InvitationAcceptance.Accepted;
        }
        catch (DbUpdateException)
        {
            return InvitationAcceptance.Invalid;
        }
    }

    private async Task<InvitationDetails> DetailsAsync(OrganizationsDbContext db, Invitation invitation, CancellationToken cancellationToken)
    {
        var organization = await db.Organizations.IgnoreQueryFilters()
            .SingleAsync(o => o.Id == invitation.OrganizationId, cancellationToken).ConfigureAwait(false);
        var zones = await db.Zones.IgnoreQueryFilters().Where(z => z.OrganizationId == invitation.OrganizationId)
            .ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        return new InvitationDetails(
            invitation.Id, invitation.OrganizationId, organization.Name, invitation.Email, invitation.Role,
            invitation.AllZones ? [] : MemberService.ZoneNames(invitation.ZoneIds, zones), invitation.InvitedBy, State(invitation));
    }

    private static async Task<Invitation?> FindInvitationAsync(OrganizationsDbContext db, Guid id, string code, CancellationToken cancellationToken)
    {
        var invitation = await db.Invitations.IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == id, cancellationToken).ConfigureAwait(false);
        return invitation is not null && InvitationCodes.Matches(code, invitation.CodeHash) ? invitation : null;
    }

    private Task<Invitation?> PendingAsync(OrganizationsDbContext db, string email, CancellationToken cancellationToken)
    {
        var address = email.Trim().ToLowerInvariant();
        var now = clock.GetUtcNow();
        return db.Invitations.IgnoreQueryFilters()
            .Where(i => i.Email == address && i.Status == InvitationStatus.Pending && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(cancellationToken);
    }

    private InvitationState State(Invitation invitation) => invitation.Status switch
    {
        InvitationStatus.Cancelled => InvitationState.Cancelled,
        InvitationStatus.Accepted => InvitationState.Accepted,
        _ when invitation.ExpiresAt <= clock.GetUtcNow() => InvitationState.Expired,
        _ => InvitationState.Valid,
    };
}
