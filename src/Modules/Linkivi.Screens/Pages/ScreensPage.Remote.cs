using Linkivi.Screens.Pages.Remote;
using Linkivi.Screens.Remote;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Screens.Pages;

/// <summary>Driving the screens from a distance on the Screens page (ecrans.md, rules 52 to 61): the tab, the menus and their windows.</summary>
public sealed partial class ScreensPage
{
    private bool remoteOffered;
    private RemoteView? remoteView;

    /// <summary>When the schedules next wake each screen to put to sleep, while its window is open.</summary>
    private IReadOnlyList<DateTime?> wakes = [];
    private string? upgradeUrl;

    /// <summary>« Forcer publier » that waits to be confirmed, and what it would send.</summary>
    private (RemoteAsk Ask, PendingPublication Pending)? forcing;

    [SupplyParameterFromQuery(Name = "sleep")]
    private Guid? SleepScreen { get; set; }

    [SupplyParameterFromQuery(Name = "sleepzone")]
    private Guid? SleepZone { get; set; }

    [SupplyParameterFromQuery(Name = "back")]
    private string? BackTo { get; set; }

    /// <summary>Offline screens an action left out (rule 59).</summary>
    [SupplyParameterFromQuery(Name = "off")]
    private int? LeftOffline { get; set; }

    /// <summary>« Voir l'aperçu » of a card: the image is asked at once.</summary>
    [SupplyParameterFromQuery(Name = "see")]
    private bool See { get; set; }

    private bool RemoteTab => Tab == "remote";

    /// <summary>The screen or the zone to put to sleep, while its window is open.</summary>
    private RemoteAsk? Sleeping =>
        !remoteOffered || !Access.CanEdit ? null
        : SleepScreen is { } screen && listing.All.Any(s => s.Id == screen) ? new(RemoteAction.Sleep, RemoteTarget.Screen(screen), BackTo == "tab")
        : SleepZone is { } zoneId && listing.Groups.Any(g => g.Zone.Id == zoneId) ? new(RemoteAction.Sleep, RemoteTarget.Zone(zoneId))
        : null;

    private string TargetName(RemoteTarget target) => target.IsZone
        ? listing.Groups.FirstOrDefault(g => g.Zone.Id == target.Id)?.Zone.Name ?? ""
        : listing.All.FirstOrDefault(s => s.Id == target.Id)?.Name ?? "";

    private async Task ReadRemoteAsync()
    {
        remoteOffered = await RemoteViews.OfferedAsync();
        wakes = Sleeping is { } sleeping ? await Remote.NextWakesAsync(sleeping.Target) : [];
        if (selected is null || OpenId is null)
        {
            return;
        }

        remoteView = await RemoteViews.ReadAsync(selected.Id);
        upgradeUrl = remoteOffered ? null : (await Limits.BuyerAsync())?.UpgradeUrl;
    }

    private async Task RemoteAsync()
    {
        if (!Access.CanEdit || RemoteAsk.Read(Form("Do")) is not { } ask)
        {
            return;
        }

        var result = ask.Action switch
        {
            RemoteAction.Sleep => await Remote.SleepAsync(ask.Target, Form("Until") switch { "schedule" => SleepEnd.Schedule, "morning" => SleepEnd.Morning, _ => SleepEnd.Woken }),
            RemoteAction.Wake => await Remote.WakeAsync(ask.Target),
            RemoteAction.Restart => await Remote.RestartAsync(ask.Target),
            _ => await Remote.PublishAsync(ask.Target, confirmed: Form("Confirmed") == "true"),
        };
        if (result is { Outcome: ScreenOutcome.ToConfirm, Pending: { } pending })
        {
            forcing = (ask, pending);
            return;
        }

        if (result.Outcome == ScreenOutcome.Done)
        {
            var what = $"done=Remote{ask.Action}&count={result.Count}&screen={ask.Target.Id}" + (result.Offline > 0 ? $"&off={result.Offline}" : "");
            Navigation.NavigateTo(ask.FromTab ? $"{ask.Back}&{what}" : $"/screens?{what}");
            return;
        }

        var reason = result.Outcome switch
        {
            ScreenOutcome.NotOffered => R["NotOffered"],
            ScreenOutcome.Offline => ask.Target.IsZone ? R["AllOffline"] : R["ScreenOffline"],
            ScreenOutcome.NotAsleep => ask.Target.IsZone ? R["NoneAsleep"] : R["AlreadyAwake"],
            ScreenOutcome.OutOfScope => T["OutOfScope", result.Outside ?? ""],
            ScreenOutcome.NotFound => T["Gone"],
            _ => T["Changed"],
        };
        (error, OpenId) = (reason, null);
    }

    /// <summary>« Accueil 1 » is asleep, or « 3 écrans mis en veille. 1 écran hors ligne n'a rien reçu. ».</summary>
    private string? RemoteDone()
    {
        if (Done?.StartsWith("Remote", StringComparison.Ordinal) != true || !Enum.TryParse<RemoteAction>(Done["Remote".Length..], out var action))
        {
            return null;
        }

        var text = listing.All.FirstOrDefault(s => s.Id == DoneScreen) is { } screen ? R[$"Done{action}", screen.Name]
            : Count == 1 ? R[$"Done{action}One"]
            : R[$"Done{action}Many", Count ?? 0];
        return LeftOffline is > 0 and var off ? $"{text} {(off == 1 ? R["LeftOfflineOne"] : R["LeftOfflineMany", off])}" : text;
    }
}
