using System.Text.Json;
using Linkivi.Modularity;

namespace Linkivi.Screens.Remote;

/// <summary>What a person asks a screen from Linkivi (ecrans.md, rules 53 to 57).</summary>
public enum RemoteAction
{
    Sleep,
    Wake,
    Restart,
    Publish,

    /// <summary>The player installs a later version (rule 62), asked in Réglages and not in the menus of a screen.</summary>
    Update,
}

/// <summary>Where an action stands: sent, received by the screen, or dropped after a minute (rule 59).</summary>
public enum CommandState
{
    Sent,
    Received,
    Dropped,
}

/// <summary>An action asked on a screen, kept for its last actions (rule 52) and for the devices that listen (ADR 0051).</summary>
internal sealed class ScreenCommand : IOrganizationOwned
{
    /// <summary>How long an action waits for the screen (rule 59).</summary>
    public static readonly TimeSpan ValidFor = TimeSpan.FromMinutes(1);

    /// <summary>How many actions are kept per screen.</summary>
    public const int Kept = 10;

    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ScreenId { get; set; }

    public RemoteAction Action { get; set; }

    public CommandState State { get; set; }

    public DateTimeOffset AskedAt { get; set; }

    public Guid AskedBy { get; set; }

    /// <summary>For a sleep or a wake: the standby before it, put back when the screen did not receive it.</summary>
    public string? Undo { get; set; }

    /// <summary>For an update: the version to install.</summary>
    public string? Version { get; set; }

    /// <summary>A sleep and a wake are in the state of the screen; the others are orders sent on the stream.</summary>
    public bool IsOrder => Action is not (RemoteAction.Sleep or RemoteAction.Wake);
}

/// <summary>The standby of a screen at a moment: the one asked by hand, and « Rallumer ».</summary>
internal sealed record Standby(DateTimeOffset? Since, DateTimeOffset? Until, Guid? By, DateTimeOffset? AwakeUntil)
{
    public static Standby Of(Screen screen) => new(screen.SleepSince, screen.SleepUntil, screen.SleepBy, screen.AwakeUntil);

    public static Standby? Read(string? text) => text is null ? null : JsonSerializer.Deserialize<Standby>(text);

    public string Write() => JsonSerializer.Serialize(this);

    public void GiveTo(Screen screen) =>
        (screen.SleepSince, screen.SleepUntil, screen.SleepBy, screen.AwakeUntil) = (Since, Until, By, AwakeUntil);
}
