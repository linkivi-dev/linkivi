using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations.Console;

/// <summary>What the Linkivi team does to a client (administration.md, rules 3 to 6). Every change applies at once.</summary>
internal sealed class ClientActions(
    OrganizationsDbContext db, OrganizationDirectory organizations, IAccountDirectory accounts, IInvitationMailer mailer, PlatformAccess access,
    IStringLocalizer<Pages.Console.ConsoleText> text, TimeProvider clock)
{
    /// <summary>The time zone of a client created here until its owner changes it in Réglages › Entreprise.</summary>
    public const string TimeZone = "Europe/Zurich";

    /// <summary>Creates the client and e-mails its owner a link to choose a password (rule 3); returns its id when created.</summary>
    public async Task<(CreateOutcome Outcome, Guid Id)> CreateAsync(NewClient client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        var team = access.TeamMember;
        var name = client.Name?.Trim() ?? "";
        if (name.Length is 0 or > IOrganizationDirectory.NameMaxLength)
        {
            return (CreateOutcome.NameInvalid, Guid.Empty);
        }

        if (InvitationService.Normalize(client.OwnerEmail) is not { } email)
        {
            return (CreateOutcome.EmailInvalid, Guid.Empty);
        }

        if (await accounts.FindByEmailAsync(email, cancellationToken).ConfigureAwait(false) is not null)
        {
            return (CreateOutcome.HasAccount, Guid.Empty);
        }

        var now = clock.GetUtcNow();
        var freeEndsAt = now.AddDays(OfferStatus.FreeDays);
        if (client.Plan == Plan.Free && client.FreeEndsOn is { } day)
        {
            if (EndOf(day, TimeZone) is not { } end || end <= now)
            {
                return (CreateOutcome.DateInvalid, Guid.Empty);
            }

            freeEndsAt = end;
        }

        var created = organizations.Add(name, TimeZone, null, client.Plan, freeEndsAt, now);
        var invitation = db.Invitations.Add(new Invitation
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = created.Id,
            Email = email,
            Role = MemberRole.Owner,
            CodeHash = "",
            InvitedBy = team,
            CreatedAt = now,
        }).Entity;
        if (!await SendAsync(invitation, name, cancellationToken).ConfigureAwait(false))
        {
            db.ChangeTracker.Clear();
            return (CreateOutcome.TooManyEmails, Guid.Empty);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (CreateOutcome.Created, created.Id);
    }

    /// <summary>A new link for seven days; the previous one stops working (rule 3).</summary>
    public async Task<ClientChange> ResendAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var team = access.TeamMember;
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        var invitation = await db.Invitations.IgnoreQueryFilters()
            .Where(i => i.OrganizationId == id && i.Role == MemberRole.Owner && i.Status == InvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (invitation is null || await db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.OrganizationId == id, cancellationToken).ConfigureAwait(false))
        {
            return ClientChange.NotAllowed;
        }

        (invitation.InvitedBy, invitation.CreatedAt) = (team, clock.GetUtcNow());
        if (!await SendAsync(invitation, client.Name, cancellationToken).ConfigureAwait(false))
        {
            db.ChangeTracker.Clear();
            return ClientChange.TooManyEmails;
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>Free until the end of <paramref name="lastDay"/>, in the client's time zone; an ended Free comes back (rule 4).</summary>
    public async Task<ClientChange> ExtendFreeAsync(Guid id, DateOnly lastDay, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Plan != Plan.Free || client.Suspension == Suspension.Team)
        {
            return ClientChange.NotAllowed;
        }

        if (EndOf(lastDay, client.TimeZone) is not { } end || end <= clock.GetUtcNow())
        {
            return ClientChange.DateInvalid;
        }

        client.FreeEndsAt = end;
        Lift(client, Suspension.FreeEnded);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>At once (rule 5): a paid offer has no end and lifts the end of Free; Free again gets seven new days.</summary>
    public async Task<ClientChange> ChangePlanAsync(Guid id, Plan plan, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Plan == plan)
        {
            return ClientChange.Done;
        }

        client.Plan = plan;
        client.FreeEndsAt = plan == Plan.Free ? clock.GetUtcNow().AddDays(OfferStatus.FreeDays) : null;
        Lift(client, Suspension.FreeEnded);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>Suspended by the team, with an optional reason only the team sees; nothing is erased (rule 6).</summary>
    public async Task<ClientChange> SuspendAsync(Guid id, string? reason, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Suspension != Suspension.None)
        {
            return ClientChange.NotAllowed;
        }

        var trimmed = reason?.Trim();
        (client.Suspension, client.SuspendedAt) = (Suspension.Team, clock.GetUtcNow());
        client.SuspensionReason = string.IsNullOrEmpty(trimmed) ? null : trimmed[..Math.Min(trimmed.Length, Organization.SuspensionReasonMaxLength)];
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>One click, nothing lost (rule 6).</summary>
    public async Task<ClientChange> ReactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Suspension != Suspension.Team)
        {
            return ClientChange.NotAllowed;
        }

        Lift(client, Suspension.Team);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>The first moment after <paramref name="day"/> in the time zone, or null for a day no one would mean.</summary>
    internal static DateTimeOffset? EndOf(DateOnly day, string timeZone)
    {
        if (day.Year > 9000)
        {
            return null;
        }

        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out var found) ? found : TimeZoneInfo.Utc;
        var midnight = day.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private static void Lift(Organization client, Suspension suspension)
    {
        if (client.Suspension != suspension)
        {
            return;
        }

        (client.Suspension, client.SuspendedAt, client.SuspensionReason, client.RemindersSent) = (Suspension.None, null, null, 0);
    }

    private Task<Organization?> ClientAsync(Guid id, CancellationToken cancellationToken) =>
        db.Organizations.IgnoreQueryFilters().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    private Task<bool> SendAsync(Invitation invitation, string organizationName, CancellationToken cancellationToken)
    {
        var code = InvitationCodes.New();
        invitation.CodeHash = InvitationCodes.Hash(code);
        invitation.ExpiresAt = clock.GetUtcNow().AddDays(Invitation.ValidDays);
        return mailer.SendAsync(new InvitationMail(
            invitation.Email, organizationName, text["Team"], MemberRole.Owner, invitation.Id, code, invitation.ExpiresAt), cancellationToken);
    }
}
