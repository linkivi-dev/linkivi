using Linkivi.Organizations.Contracts;

namespace Linkivi.Screens.Updates;

/// <summary>What a device says it can do to update itself (players.md, rule 48).</summary>
internal static class UpdateMode
{
    /// <summary>Alone, without anyone.</summary>
    public const string Auto = "auto";

    /// <summary>Android 9 to 11: someone must touch « Installer » on the device.</summary>
    public const string Confirm = "confirm";

    /// <summary>A permission is missing on the device.</summary>
    public const string Setup = "setup";

    /// <summary>Installed by Google Play, which updates it.</summary>
    public const string Store = "store";
}

/// <summary>What the line of a player says (ecrans.md, rule 65).</summary>
public enum PlayerLine
{
    Current,

    /// <summary>A browser: it takes the last version by itself.</summary>
    Browser,
    Store,
    NeverConnected,
    Available,

    /// <summary>An Android app or a Raspberry Pi package older than this function.</summary>
    TooOld,
    Setup,
    Offline,
    Waiting,
    Downloading,
    Installing,
    ToConfirm,
    Failed,
}

/// <summary>The player of a screen: what it is, its version, the one offered, and where its update stands.</summary>
public sealed record PlayerStatus(Guid ScreenId, string Name, ZoneSummary Zone, string? Type, string? System, string? Version, string? Offered)
{
    public PlayerLine Line { get; init; }

    public int Percent { get; init; }

    public UpdateFailure? Failure { get; init; }

    /// <summary>Updated a moment ago: still among those to update, so that the person sees the end of it.</summary>
    public bool JustDone { get; init; }

    /// <summary>Someone must confirm on the device (rule 67).</summary>
    public bool OnDevice { get; init; }

    /// <summary>The device knows how to update itself when asked.</summary>
    public bool Remote { get; init; }

    public bool Online { get; init; }

    /// <summary>A later version waits for it: counted by the marks.</summary>
    public bool IsLate => Line != PlayerLine.Store && OfferedPlayers.IsLater(Offered, Version);

    public bool Busy => Line is PlayerLine.Waiting or PlayerLine.Downloading or PlayerLine.Installing;

    /// <summary>It can be asked now.</summary>
    public bool Ready => IsLate && Online && Remote && Line is (PlayerLine.Available or PlayerLine.Failed);

    internal static PlayerStatus Of(Screen screen, ZoneSummary zone, ScreenContact? contact, PlayerUpdate? update, OfferedPlayers offered, bool online, DateTimeOffset now)
    {
        var status = new PlayerStatus(screen.Id, screen.Name, zone, contact?.PlayerType, contact?.System, contact?.PlayerVersion, offered.For(contact?.PlayerType))
        {
            Percent = update?.Percent ?? 0,
            Failure = update?.Failure,
            Online = online,
            OnDevice = contact?.UpdateMode == UpdateMode.Confirm,
            Remote = contact?.UpdateMode is UpdateMode.Auto or UpdateMode.Confirm,
            // Back in the new version, a few seconds may pass before the queue sees it.
            JustDone = update is not null && (PlayerUpdate.Open.Contains(update.State) || (update.State == UpdateState.Done && now - update.ChangedAt < TimeSpan.FromMinutes(15))),
        };
        return status with { Line = LineOf(status, contact, update) };
    }

    private static PlayerLine LineOf(PlayerStatus status, ScreenContact? contact, PlayerUpdate? update) =>
        contact?.PlayerType is null ? PlayerLine.NeverConnected
        : contact.PlayerType is not (OfferedPlayers.Android or OfferedPlayers.RaspberryPi) ? PlayerLine.Browser
        : contact.UpdateMode == UpdateMode.Store ? PlayerLine.Store
        : !OfferedPlayers.IsLater(status.Offered, status.Version) ? PlayerLine.Current
        : update?.State switch
        {
            UpdateState.Waiting => PlayerLine.Waiting,
            UpdateState.Sent or UpdateState.Downloading => PlayerLine.Downloading,
            UpdateState.Installing => PlayerLine.Installing,
            UpdateState.ToConfirm => PlayerLine.ToConfirm,
            UpdateState.Failed when update.Failure != UpdateFailure.Offline && (status.Online || update.Failure == UpdateFailure.Lost) => PlayerLine.Failed,
            _ => !status.Online ? PlayerLine.Offline
                : contact.UpdateMode == UpdateMode.Setup ? PlayerLine.Setup
                : status.Remote ? PlayerLine.Available
                : PlayerLine.TooOld,
        };
}
