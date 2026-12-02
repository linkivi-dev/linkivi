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
/// its file is at <paramref name="Url"/>, with the token. A video is an MP4 (H.264). How it is shown (applications.md,
/// rules 4 to 8): <paramref name="Fit"/> « whole » or « fill »; <paramref name="Background"/> around a whole one, « blur »,
/// « black » or « #RRGGBB »; <paramref name="FocusX"/> and <paramref name="FocusY"/> the point kept when filling, in percent;
/// <paramref name="Motion"/> « none », « zoom-in » or « zoom-out » for an image; for a video, the extract from
/// <paramref name="Start"/> to <paramref name="End"/> seconds (null: its end), played again until the duration ends, and
/// <paramref name="Volume"/> (0: without sound, up to 100). Shown only from <paramref name="From"/> to <paramref name="To"/>,
/// both included, on the device's date. A player that does not know these shows it whole, without sound, every day.
/// </summary>
public sealed record PlayerImage(
    string Url, int DurationSeconds, bool Video = false, string Fit = "whole", string Background = "blur", int FocusX = 50, int FocusY = 50,
    string Motion = "none", int Start = 0, int? End = null, int Volume = 0, DateOnly? From = null, DateOnly? To = null);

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
