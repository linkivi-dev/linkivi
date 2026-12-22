using System.Globalization;
using System.Security.Cryptography;
using Linkivi.Modularity;
using Linkivi.Organizations.Contracts;

namespace Linkivi.Organizations;

internal sealed class Organization
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string TimeZone { get; set; }

    /// <summary>The language of the screens (rule 4 ter): « fr » or « en ».</summary>
    public string Language { get; set; } = "fr";

    public const int ContentSecondsMin = 1;
    public const int ContentSecondsMax = 3600;

    public int DefaultContentSeconds { get; set; } = 10;

    /// <summary>The code of the screens' hidden settings (rule 4 bis): 4 digits drawn at random.</summary>
    public string ScreenSettingsCode { get; set; } = ScreenSettingsCodes.New();

    /// <summary>The offer (facturation.md, rule 1); the accounts made before the offers stayed in Essential.</summary>
    public Plan Plan { get; set; }

    /// <summary>Storage the Linkivi team gives in addition to the offer, without payment (administration.md, rule 5 bis).</summary>
    public int GivenStorageGigabytes { get; set; }

    /// <summary>The end of Free (facturation.md, rule 2); null for a paid offer.</summary>
    public DateTimeOffset? FreeEndsAt { get; set; }

    public Suspension Suspension { get; set; }

    public DateTimeOffset? SuspendedAt { get; set; }

    public const int SuspensionReasonMaxLength = 200;

    /// <summary>The optional reason of a suspension by the Linkivi team, seen by the team only (administration.md, rule 6).</summary>
    public string? SuspensionReason { get; set; }

    /// <summary>The days a reminder of the coming erasure was e-mailed, so that each is sent once (facturation.md, rule 4).</summary>
    public int RemindersSent { get; set; }

    /// <summary>When the welcome e-mail was sent to the owner (comptes.md, rule 27); null until the owner's address is verified.</summary>
    public DateTimeOffset? WelcomedAt { get; set; }

    /// <summary>The end of Free the trial reminders were sent for, and how many (facturation.md, rule 17): a new end starts again.</summary>
    public DateTimeOffset? TrialRemindedEnd { get; set; }

    public int TrialRemindersSent { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public OfferStatus Offer => new(Plan, FreeEndsAt, Suspension, SuspendedAt);
}

/// <summary>The code that opens the hidden settings of the screens' shells (rule 4 bis; players.md, rule 25).</summary>
internal static class ScreenSettingsCodes
{
    public const int Length = 4;

    public static string New() => RandomNumberGenerator.GetInt32(0, 10_000).ToString("D4", CultureInfo.InvariantCulture);
}

internal sealed class Zone : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    /// <summary>Upper-case name, for the « unique without case » rule.</summary>
    public required string NormalizedName { get; set; }

    public bool IsDefault { get; set; }

    /// <summary>The screens of the zone play their loop in step (rule 21 bis; players.md, rule 28).</summary>
    public bool SyncScreens { get; set; }
}

internal sealed class Membership : IOrganizationOwned
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid AccountId { get; set; }

    public MemberRole Role { get; set; }

    /// <summary>False once deactivated: no access until reactivated (rule 17).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>The whole organization, zones created later included (rule 11).</summary>
    public bool AllZones { get; set; } = true;

    /// <summary>The zones of an Editor or a Viewer limited to some of them.</summary>
    public List<Guid> ZoneIds { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>PostgreSQL row version: a second change based on an old read is refused.</summary>
    public uint Version { get; set; }
}

internal enum InvitationStatus
{
    Pending,
    Cancelled,
    Accepted,
}

/// <summary>An e-mail invitation to join the organization (rules 5 to 9).</summary>
internal sealed class Invitation : IOrganizationOwned
{
    public const int ValidDays = 7;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>Lower-case, trimmed address.</summary>
    public required string Email { get; set; }

    public MemberRole Role { get; set; }

    public bool AllZones { get; set; } = true;

    public List<Guid> ZoneIds { get; set; } = [];

    /// <summary>SHA-256 of the code sent by e-mail; the code itself is never stored.</summary>
    public required string CodeHash { get; set; }

    public InvitationStatus Status { get; set; }

    /// <summary>PostgreSQL row version: an invitation is accepted, cancelled or resent only once at a time.</summary>
    public uint Version { get; set; }

    public Guid InvitedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
