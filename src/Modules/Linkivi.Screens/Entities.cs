using Linkivi.Modularity;

namespace Linkivi.Screens;

/// <summary>
/// A screen of the organization: the device behind it proves who it is with its token, of which
/// only the SHA-256 hash is kept (spec ecrans.md, rules 4 to 7; ADR 0010).
/// </summary>
internal sealed class Screen : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public Guid ZoneId { get; set; }

    /// <summary>The playlist it shows; null for the neutral screen (rule 11).</summary>
    public Guid? PlaylistId { get; set; }

    /// <summary>Landscape or portrait (rule 15).</summary>
    public ScreenOrientation Orientation { get; set; }

    /// <summary>Which way a portrait picture is turned on a television laid on its side (rule 16).</summary>
    public ScreenRotation Rotation { get; set; }

    public ScreenShape Shape => new(Orientation, Rotation);

    public required string TokenHash { get; set; }

    public DateTimeOffset PairedAt { get; set; }

    public Guid PairedBy { get; set; }

    /// <summary>PostgreSQL's xmin: two people changing the same screen at once.</summary>
    public uint Version { get; set; }
}

/// <summary>
/// What the device says of itself at each heartbeat (rules 7 and 13). Kept apart from the screen so
/// that a heartbeat never changes the version of the screen a person is editing.
/// </summary>
internal sealed class ScreenContact : IOrganizationOwned
{
    public const int TextMaxLength = 32;

    public Guid ScreenId { get; set; }

    public Guid OrganizationId { get; set; }

    /// <summary>Null while the device never gave a sign of life.</summary>
    public DateTimeOffset? LastSeenAt { get; set; }

    public string? PlayerType { get; set; }

    public string? PlayerVersion { get; set; }

    /// <summary>The revision the device says it shows.</summary>
    public string? ConfirmedRevision { get; set; }
}

/// <summary>
/// A code shown by a device not yet paired. It belongs to no organization until someone types it
/// (ADR 0010, noted exception to the organization filter); expired ones are deleted.
/// </summary>
internal sealed class PairingRequest
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    /// <summary>Hash of the secret given with the code: it becomes the hash of the screen's token.</summary>
    public required string SecretHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}
