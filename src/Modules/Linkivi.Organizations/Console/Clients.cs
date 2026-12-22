using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations.Console;

/// <summary>Where a client stands (administration.md, rule 2).</summary>
public enum ClientState
{
    Active,

    /// <summary>The owner has not accepted the invitation yet: the client has no member.</summary>
    Invited,

    FreeEnded,

    SuspendedByTeam,

    /// <summary>The card subscription ended (facturation.md, rules 13 and 14).</summary>
    PaymentEnded,
}

/// <summary>A line of « Clients » (administration.md, rule 1). The owner is the invited address while the client has none.</summary>
public sealed record ClientRow(
    Guid Id, string Name, string? OwnerName, string? OwnerEmail, OfferStatus Offer, int Screens, int Offline, DateTimeOffset CreatedAt, ClientState State,
    string TimeZone, bool PaidByCard = false);

/// <summary>A screen on the page of a client.</summary>
public sealed record ClientScreen(string Name, string Zone, string? Device, DateTimeOffset PairedAt, bool Offline);

/// <summary>The page of a client.</summary>
public sealed record ClientDetails(ClientRow Row, int Members, int Zones, string? SuspensionReason, DateTimeOffset? InvitedAt, IReadOnlyList<ClientScreen> Screens,
    ClientStorage? Storage);

/// <summary>The storage of a client in GB: in its offer, given by the team, bought by card (rule 5 bis).</summary>
public sealed record ClientStorage(int Included, int Given, int Bought);

/// <summary>What « Nouveau client » asks (administration.md, rule 3); <see cref="FreeEndsOn"/> only for Free.</summary>
public sealed record NewClient(string? Name, string? OwnerEmail, Plan Plan, DateOnly? FreeEndsOn);

public enum CreateOutcome
{
    Created,
    NameInvalid,
    EmailInvalid,

    /// <summary>The address already has a Linkivi account.</summary>
    HasAccount,

    DateInvalid,

    /// <summary>The address got too many e-mails lately: nothing was created.</summary>
    TooManyEmails,
}

public enum ClientChange
{
    Done,
    NotFound,

    /// <summary>The change does not apply to the client as it stands (Free only, not suspended…).</summary>
    NotAllowed,

    DateInvalid,

    /// <summary>The invited address has made its own account since: it can no longer own this client.</summary>
    HasAccount,

    TooManyEmails,

    /// <summary>« Supprimer le client »: the name typed again is not the client's.</summary>
    NameMismatch,

    /// <summary>« Stockage offert » outside 0 to 100 000 GB.</summary>
    StorageInvalid,
}
