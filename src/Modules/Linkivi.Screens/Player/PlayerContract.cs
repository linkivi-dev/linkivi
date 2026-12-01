namespace Linkivi.Screens.Player;

/// <summary>A new pairing code, with the secret that becomes the screen's token once the code is typed.</summary>
public sealed record PairingCode(string Code, DateTimeOffset ExpiresAt, string Secret);

/// <summary>Whether someone typed the code: the secret is then the screen's token.</summary>
public sealed record PairingStatus(bool Paired);

/// <summary>
/// What the screen shows: its name (neutral screen), its revision and its images and videos, in order.
/// <paramref name="Orientation"/> is « landscape » or « portrait »; <paramref name="Rotation"/> is how many
/// degrees, clockwise (0, 90 or 270), the player turns its picture when its device sends a landscape one
/// (players.md, rule 15). A player that does not know them shows everything in landscape.
/// </summary>
public sealed record PlayerState(string Name, string Revision, IReadOnlyList<PlayerImage> Images, string Orientation, int Rotation)
{
    public const string Landscape = "landscape";

    public const string Portrait = "portrait";
}

/// <summary>
/// An image, or a video when <paramref name="Video"/> is true, to show for <paramref name="DurationSeconds"/>;
/// its file is at <paramref name="Url"/>, with the token. A video is an MP4 (H.264), played without sound from its start.
/// </summary>
public sealed record PlayerImage(string Url, int DurationSeconds, bool Video = false);

/// <summary>Sign of life: the player's type (web, Android TV…) and version, and the revision it shows.</summary>
public sealed record PlayerHeartbeat(string? Type, string? Version, string? Revision);

/// <summary>The delays of the player, in seconds; shorter in the tests.</summary>
public sealed class PlayerOptions
{
    public int PairingPollSeconds { get; set; } = 3;

    public int HeartbeatSeconds { get; set; } = 30;

    public int StatePollSeconds { get; set; } = 60;

    public int OfflineAfterSeconds { get; set; } = 60;

    public int KeepAliveSeconds { get; set; } = 25;
}
