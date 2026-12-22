using Linkivi.Accounts.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Organizations.Management;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Linkivi.Organizations.Console;

/// <summary>
/// What the Linkivi team does to a client (administration.md, rules 3 to 6). Every change applies at once. It works outside
/// any current organization: the team may also be a member of one, and the rows it changes belong to the client.
/// </summary>
internal sealed class ClientActions(
    IServiceScopeFactory scopes, IAccountDirectory accounts, IInvitationMailer mailer, PlatformAccess access,
    IStringLocalizer<Pages.Console.ConsoleText> text, TimeProvider clock) : IAsyncDisposable
{
    private readonly AsyncServiceScope scope = scopes.CreateAsyncScope();

    private OrganizationsDbContext Db => scope.ServiceProvider.GetRequiredService<OrganizationsDbContext>();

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

        if (!Enum.IsDefined(client.Plan))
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

        var created = scope.ServiceProvider.GetRequiredService<OrganizationDirectory>().Add(name, TimeZone, null, client.Plan, freeEndsAt, now);
        var invitation = Db.Invitations.Add(new Invitation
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
            Db.ChangeTracker.Clear();
            return (CreateOutcome.TooManyEmails, Guid.Empty);
        }

        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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

        var invitation = await Db.Invitations.IgnoreQueryFilters()
            .Where(i => i.OrganizationId == id && i.Role == MemberRole.Owner && i.Status == InvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (invitation is null || await Db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.OrganizationId == id, cancellationToken).ConfigureAwait(false))
        {
            return ClientChange.NotAllowed;
        }

        if (await accounts.FindByEmailAsync(invitation.Email, cancellationToken).ConfigureAwait(false) is not null)
        {
            return ClientChange.HasAccount;
        }

        (invitation.InvitedBy, invitation.CreatedAt) = (team, clock.GetUtcNow());
        if (!await SendAsync(invitation, client.Name, cancellationToken).ConfigureAwait(false))
        {
            Db.ChangeTracker.Clear();
            return ClientChange.TooManyEmails;
        }

        try
        {
            await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ClientChange.NotAllowed;
        }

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
        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>At once (rule 5): a paid offer has no end and lifts the end of Free or of a subscription; Free again gets seven new days. Not while the team suspends it, nor for a client paying by card.</summary>
    public async Task<ClientChange> ChangePlanAsync(Guid id, Plan plan, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (!Enum.IsDefined(plan))
        {
            return ClientChange.NotAllowed;
        }

        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Suspension == Suspension.Team
            || await Db.Subscriptions.IgnoreQueryFilters()
                .AnyAsync(s => s.OrganizationId == id && s.State != Billing.SubscriptionState.Ended, cancellationToken).ConfigureAwait(false))
        {
            return ClientChange.NotAllowed;
        }

        if (client.Plan == plan && client.Suspension != Suspension.PaymentEnded)
        {
            return ClientChange.Done;
        }

        client.Plan = plan;
        client.FreeEndsAt = plan == Plan.Free ? clock.GetUtcNow().AddDays(OfferStatus.FreeDays) : null;
        Lift(client, Suspension.FreeEnded);
        Lift(client, Suspension.PaymentEnded);
        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>Storage in addition to the offer, without payment (rule 5 bis), at once; 0 takes it back. Not for On premise, which has no limit.</summary>
    public async Task<ClientChange> GiveStorageAsync(Guid id, int gigabytes, CancellationToken cancellationToken = default)
    {
        access.Demand();
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (client.Plan == Plan.OnPremise)
        {
            return ClientChange.NotAllowed;
        }

        if (gigabytes is < 0 or > Billing.PlanLimits.StorageGigabytesMax)
        {
            return ClientChange.StorageInvalid;
        }

        client.GivenStorageGigabytes = gigabytes;
        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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
        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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
        await Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ClientChange.Done;
    }

    /// <summary>
    /// Erases the client for good, with its accounts, screens, media and lists (rule 23), once its name has been typed again.
    /// Refused while a card subscription runs (it would go on being charged) and for the client the team's own account belongs to.
    /// </summary>
    public async Task<ClientChange> DeleteAsync(Guid id, string? typedName, CancellationToken cancellationToken = default)
    {
        var team = access.TeamMember;
        if (await ClientAsync(id, cancellationToken).ConfigureAwait(false) is not { } client)
        {
            return ClientChange.NotFound;
        }

        if (!string.Equals(typedName?.Trim(), client.Name, StringComparison.Ordinal))
        {
            return ClientChange.NameMismatch;
        }

        if (await Db.Subscriptions.IgnoreQueryFilters()
                .AnyAsync(s => s.OrganizationId == id && s.State != Billing.SubscriptionState.Ended, cancellationToken).ConfigureAwait(false)
            || await Db.Memberships.IgnoreQueryFilters().AnyAsync(m => m.OrganizationId == id && m.AccountId == team, cancellationToken).ConfigureAwait(false))
        {
            return ClientChange.NotAllowed;
        }

        await Offers.OfferLifecycle.EraseOneAsync(scope.ServiceProvider, id, cancellationToken).ConfigureAwait(false);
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

    public ValueTask DisposeAsync() => scope.DisposeAsync();

    private Task<Organization?> ClientAsync(Guid id, CancellationToken cancellationToken) =>
        Db.Organizations.IgnoreQueryFilters().SingleOrDefaultAsync(o => o.Id == id, cancellationToken);

    private Task<bool> SendAsync(Invitation invitation, string organizationName, CancellationToken cancellationToken)
    {
        var code = InvitationCodes.New();
        invitation.CodeHash = InvitationCodes.Hash(code);
        invitation.ExpiresAt = clock.GetUtcNow().AddDays(Invitation.ValidDays);
        return mailer.SendAsync(new InvitationMail(
            invitation.Email, organizationName, text["Team"], MemberRole.Owner, invitation.Id, code, invitation.ExpiresAt), cancellationToken);
    }
}
