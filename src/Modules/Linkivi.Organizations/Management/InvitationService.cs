using System.Net.Mail;
using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Journal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Linkivi.Organizations.Management;

internal enum InviteOutcome
{
    Sent,
    EmailInvalid,
    AlreadyMember,

    /// <summary>The address already has a Linkivi account, which belongs to another organization (ADR 0015).</summary>
    HasAccount,
    AlreadyInvited,
    NoZone,
    NotFound,
    TooManyEmails,
}

public sealed record InvitationRow(
    Guid Id, string Email, MemberRole Role, bool AllZones, IReadOnlyList<Guid> ZoneIds, IReadOnlyList<string> ZoneNames,
    DateTimeOffset ExpiresAt, bool IsExpired);

/// <summary>Inviting people into the current organization (rules 5, 6, 8 and 9).</summary>
internal sealed class InvitationService(
    OrganizationsDbContext db, OrganizationAccess access, MemberService members, IAccountDirectory accounts,
    IInvitationMailer mailer, ISignedInPerson person, TimeProvider clock, JournalWriter journal)
{
    public const int EmailMaxLength = 256;

    /// <summary>Pending invitations, expired ones included, the soonest to expire first.</summary>
    public async Task<IReadOnlyList<InvitationRow>> ListPendingAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var now = clock.GetUtcNow();
        var zones = await db.Zones.ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        var pending = await db.Invitations.Where(i => i.Status == InvitationStatus.Pending)
            .OrderBy(i => i.ExpiresAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        return pending.Select(i => new InvitationRow(
            i.Id, i.Email, i.Role, i.AllZones, i.ZoneIds, MemberService.ZoneNames(i.ZoneIds, zones), i.ExpiresAt, i.ExpiresAt <= now)).ToList();
    }

    /// <summary>
    /// An expired invitation to the same address is replaced; a valid one is refused (rule 8). The
    /// owner role is never given by invitation (rule 9).
    /// </summary>
    public async Task<InviteOutcome> InviteAsync(
        string? email, MemberRole role, bool allZones, IReadOnlyCollection<Guid> zoneIds, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (Normalize(email) is not { } address || role == MemberRole.Owner)
        {
            return InviteOutcome.EmailInvalid;
        }

        if (await accounts.FindByEmailAsync(address, cancellationToken).ConfigureAwait(false) is { } account)
        {
            return await db.Memberships.AnyAsync(m => m.AccountId == account.Id, cancellationToken).ConfigureAwait(false)
                ? InviteOutcome.AlreadyMember
                : InviteOutcome.HasAccount;
        }

        var now = clock.GetUtcNow();
        var existing = await db.Invitations
            .SingleOrDefaultAsync(i => i.Email == address && i.Status == InvitationStatus.Pending, cancellationToken).ConfigureAwait(false);
        if (existing is not null && existing.ExpiresAt > now)
        {
            return InviteOutcome.AlreadyInvited;
        }

        if (await members.ScopeAsync(role, allZones, zoneIds, cancellationToken).ConfigureAwait(false) is not { } scope)
        {
            return InviteOutcome.NoZone;
        }

        var invitation = existing ?? db.Invitations.Add(new Invitation { Id = Guid.CreateVersion7(), Email = address, CodeHash = "" }).Entity;
        invitation.Role = role;
        invitation.AllZones = scope.AllZones;
        invitation.ZoneIds = scope.ZoneIds;
        invitation.InvitedBy = person.Account!.Id;
        invitation.CreatedAt = now;
        var zones = await db.Zones.ToDictionaryAsync(z => z.Id, z => z.Name, cancellationToken).ConfigureAwait(false);
        journal.Add(JournalAction.Invited, details: new JournalDetails
        {
            Email = address,
            Role = role,
            Scope = JournalWriter.Scope(scope.AllZones, scope.ZoneIds, zones),
        });
        return await SendAsync(invitation, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A new link and seven new days (rule 6).</summary>
    public async Task<InviteOutcome> ResendAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await PendingAsync(id, cancellationToken).ConfigureAwait(false) is not { } invitation)
        {
            return InviteOutcome.NotFound;
        }

        invitation.InvitedBy = person.Account!.Id;
        return await SendAsync(invitation, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await PendingAsync(id, cancellationToken).ConfigureAwait(false) is not { } invitation)
        {
            return false;
        }

        invitation.Status = InvitationStatus.Cancelled;
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    internal static string? Normalize(string? email)
    {
        var trimmed = email?.Trim() ?? "";
        return trimmed.Length is > 0 and <= EmailMaxLength && MailAddress.TryCreate(trimmed, out var parsed) && parsed.Address == trimmed
            ? trimmed.ToLowerInvariant()
            : null;
    }

    private Task<Invitation?> PendingAsync(Guid id, CancellationToken cancellationToken) =>
        db.Invitations.SingleOrDefaultAsync(i => i.Id == id && i.Status == InvitationStatus.Pending, cancellationToken);

    /// <summary>
    /// A new code and seven new days, kept only once the e-mail is on its way: when the address
    /// already got too many e-mails, the link it received last keeps working.
    /// </summary>
    private async Task<InviteOutcome> SendAsync(Invitation invitation, CancellationToken cancellationToken)
    {
        var code = InvitationCodes.New();
        invitation.CodeHash = InvitationCodes.Hash(code);
        invitation.ExpiresAt = clock.GetUtcNow().AddDays(Invitation.ValidDays);
        var sent = await mailer.SendAsync(new InvitationMail(
            invitation.Email, person.Organization!.OrganizationName, person.Account!.DisplayName, invitation.Role,
            invitation.Id, code, invitation.ExpiresAt), cancellationToken).ConfigureAwait(false);
        if (!sent)
        {
            db.ChangeTracker.Clear();
            return InviteOutcome.TooManyEmails;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return InviteOutcome.Sent;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return InviteOutcome.NotFound;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return InviteOutcome.AlreadyInvited;
        }
    }
}
