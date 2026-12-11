using Linkivi.Organizations.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Screens.Pages;

/// <summary>The zones of Écrans (interface.md, rule 29): a screen dropped on the title of a zone moves there, « Annuler » brings it back.</summary>
public sealed partial class ScreensPage
{
    [SupplyParameterFromForm(Name = "Drop", FormName = "zone-drop")]
    private FolderDrop? ZoneDrop { get; set; }

    [SupplyParameterFromForm(Name = "Undo", FormName = "zone-undo")]
    private FolderUndo? ZoneUndo { get; set; }

    [SupplyParameterFromQuery(Name = "from")]
    private Guid? MovedFrom { get; set; }

    [SupplyParameterFromQuery(Name = "lost")]
    private int Lost { get; set; }

    /// <summary>The screen moved, its zone now and the one it left, for the message.</summary>
    private (ScreenRow Screen, ZoneSummary Zone, ZoneSummary From)? ZoneMoved =>
        Done == "ZoneMoved" && listing.All.FirstOrDefault(s => s.Id == DoneScreen) is { } screen
        && listing.Groups.FirstOrDefault(g => g.Screens.Any(s => s.Id == screen.Id))?.Zone is { } zoneNow
        && choices.Zones.FirstOrDefault(z => z.Id == MovedFrom) is { } left
            ? (screen, zoneNow, left)
            : null;

    /// <summary>Without search nor filter, a person who can move screens sees every zone, empty ones too: a screen can be dropped there.</summary>
    private IReadOnlyList<ZoneGroup> WithEmptyZones(IReadOnlyList<ZoneGroup> groups) =>
        !Access.CanEdit || choices.Zones.Count < 2 || query.Filtered || query.Search is not null || ScreenFilters.Flat(query)
            ? groups
            : [.. choices.Zones.Select(z => groups.FirstOrDefault(g => g.Zone.Id == z.Id) ?? new ZoneGroup(z, []))];

    private async Task ZoneDropAsync()
    {
        if (ZoneDrop?.ItemIds is not [var screen] || !Guid.TryParse(ZoneDrop.Target, out var to) || !Access.CanEdit)
        {
            return;
        }

        var (outcome, from) = await Screens.MoveZoneAsync(screen, to);
        if (outcome != ScreenOutcome.Done || from is not { } left)
        {
            error = T["Gone"];
            return;
        }

        Navigation.NavigateTo(left == to ? "/screens" : $"/screens?done=ZoneMoved&screen={screen}&from={left}&lost={await Organizations.LosingAsync(left, to)}");
    }

    private async Task ZoneUndoAsync()
    {
        if (ZoneUndo is null || !Guid.TryParse(ZoneUndo.Action, out var back) || !Access.CanEdit)
        {
            return;
        }

        var (outcome, _) = await Screens.MoveZoneAsync(ZoneUndo.Id, back);
        Navigation.NavigateTo(outcome == ScreenOutcome.Done ? "/screens?done=Saved" : "/screens");
    }
}
