using Linkivi.Screens.Remote;

namespace Linkivi.Screens.Pages.Remote;

/// <summary>
/// What a button asks, in the value it posts (ecrans.md, rule 52): the action, the screen or the zone, and whether it was pressed in the
/// « À distance » tab, to come back there.
/// </summary>
public sealed record RemoteAsk(RemoteAction Action, RemoteTarget Target, bool FromTab = false)
{
    public string Value => $"{Action}:{(Target.IsZone ? "zone" : "screen")}:{Target.Id}{(FromTab ? ":tab" : "")}";

    public static RemoteAsk? Read(string? posted) =>
        posted?.Split(':') is [var action, ("zone" or "screen") and var kind, var id, .. var rest]
        && Enum.TryParse<RemoteAction>(action, out var asked) && Enum.IsDefined(asked) && asked != RemoteAction.Update && Guid.TryParse(id, out var target)
            ? new(asked, new(target, kind == "zone"), rest is ["tab"])
            : null;

    /// <summary>The window that asks how long to sleep.</summary>
    public string SleepUrl => $"/screens?{(Target.IsZone ? "sleepzone" : "sleep")}={Target.Id}{(FromTab ? "&back=tab" : "")}";

    /// <summary>Where the page goes on after the action.</summary>
    public string Back => FromTab ? $"/screens?open={Target.Id}&tab=remote" : "/screens";
}
