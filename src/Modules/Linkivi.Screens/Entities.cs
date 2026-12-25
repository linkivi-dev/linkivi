using Linkivi.Modularity;

namespace Linkivi.Screens;

/// <summary>
/// A screen of the organization: the device behind it proves who it is with its token, of which
/// only the SHA-256 hash is kept (spec ecrans.md, rules 4 to 7; ADR 0010). Name, playlist and format
/// are what the window sets; the « Published » ones are what the device shows, copied by « Publier » (rule 17).
/// </summary>
internal sealed class Screen : IOrganizationOwned
{
    public const int NameMaxLength = 60;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public required string Name { get; set; }

    public Guid ZoneId { get; set; }

    /// <summary>The playlist it shows; null for the neutral screen (rule 11) or a scene.</summary>
    public Guid? PlaylistId { get; set; }

    /// <summary>The scene it shows instead of a playlist (scenes.md, rule 10; ADR 0027).</summary>
    public Guid? SceneId { get; set; }

    /// <summary>Landscape or portrait (rule 15).</summary>
    public ScreenOrientation Orientation { get; set; }

    /// <summary>Which way a portrait picture is turned on a television laid on its side (rule 16).</summary>
    public ScreenRotation Rotation { get; set; }

    /// <summary>Whether the picture is flipped left to right, or top to bottom (rule 16 bis).</summary>
    public bool MirrorX { get; set; }

    public bool MirrorY { get; set; }

    public ScreenShape Shape => new(Orientation, Rotation, MirrorX, MirrorY);

    public required string PublishedName { get; set; }

    public Guid? PublishedPlaylistId { get; set; }

    public Guid? PublishedSceneId { get; set; }

    /// <summary>The scenes it shows or programs, as last published, in JSON (scenes.md, rule 14); empty without any.</summary>
    public string PublishedScenes { get; set; } = "";

    public ScreenOrientation PublishedOrientation { get; set; }

    public ScreenRotation PublishedRotation { get; set; }

    public bool PublishedMirrorX { get; set; }

    public bool PublishedMirrorY { get; set; }

    public ScreenShape PublishedShape => new(PublishedOrientation, PublishedRotation, PublishedMirrorX, PublishedMirrorY);

    /// <summary>
    /// The slots of the schedules as last published, in JSON (ecrans.md, rule 36; ADR 0020); empty without any.
    /// </summary>
    public string PublishedAgenda { get; set; } = "";

    /// <summary>Until when « Rallumer » keeps the screen awake through its sleep (rule 46; ADR 0021); counted in its revision.</summary>
    public DateTimeOffset? AwakeUntil { get; set; }

    /// <summary>Since when, until when (null: until someone wakes it) and by whom it sleeps at a person's request (rule 53; ADR 0051); counted in its revision.</summary>
    public DateTimeOffset? SleepSince { get; set; }

    public DateTimeOffset? SleepUntil { get; set; }

    public Guid? SleepBy { get; set; }

    /// <summary>Whether someone put it to sleep and nobody woke it since (rule 53).</summary>
    public bool SleepsByHand(DateTimeOffset now) => SleepSince is not null && !(SleepUntil <= now);

    /// <summary>When the published version was last sent (rule 57); null for a screen not published since this is kept.</summary>
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>The widgets as last published, in the player's JSON (ecrans.md, rule 50); empty without any.</summary>
    public string PublishedWidgets { get; set; } = "";

    /// <summary>Whether the screen plays in step with the others of its zone, as last published (players.md, rule 28; ADR 0026).</summary>
    public bool PublishedSync { get; set; }

    /// <summary>What the window set, and the screen's agenda, widgets, scenes and zone synchronization, become what the device shows.</summary>
    public void Publish(string agenda, string widgets, bool sync, string scenes = "")
    {
        (PublishedName, PublishedPlaylistId, PublishedSceneId, PublishedOrientation, PublishedRotation, PublishedMirrorX, PublishedMirrorY) =
            (Name, PlaylistId, SceneId, Orientation, Rotation, MirrorX, MirrorY);
        (PublishedAgenda, PublishedWidgets, PublishedSync, PublishedScenes) = (agenda, widgets, sync, scenes);
    }

    /// <summary>The scheduled publication the screen waits for, if any (rule 23).</summary>
    public Guid? ScheduledPublicationId { get; set; }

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

    /// <summary>The system of the device, such as « Android 14 »; null when it does not say it.</summary>
    public string? System { get; set; }

    /// <summary>How the device can update its player (<see cref="Updates.UpdateMode"/>); null for one older than this function.</summary>
    public string? UpdateMode { get; set; }

    /// <summary>The revision the device says it shows.</summary>
    public string? ConfirmedRevision { get; set; }

    /// <summary>The packages of the pages it could not show the last time they came (applications.md, rule 149); null when all went well.</summary>
    public Guid[]? BlockedPages { get; set; }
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

    /// <summary>What the device said it is when it asked for the code (rule 3 bis): « browser », or null when it said nothing.</summary>
    public string? Device { get; set; }

    /// <summary>The size of the device's picture in pixels, when it gave it.</summary>
    public int? Width { get; set; }

    public int? Height { get; set; }
}
