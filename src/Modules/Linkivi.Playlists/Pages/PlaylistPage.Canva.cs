using Linkivi.Canva.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>The add window of the Canva application and the Canva contents of the list (applications.md, rules 88 to 93; ADR 0036).</summary>
public partial class PlaylistPage
{
    private CanvaDesignList canvaDesigns = new(CanvaReach.Ready, []);

    /// <summary>The exports of the Canva contents of the list, for their progress and their problems.</summary>
    private IReadOnlyDictionary<Guid, CanvaExportView> canvaExports = new Dictionary<Guid, CanvaExportView>();

    private TimeZoneInfo canvaZone = TimeZoneInfo.Utc;

    [Inject]
    private ICanvaDesigns CanvaDesigns { get; set; } = null!;

    [Inject]
    private CanvaEditor CanvaContents { get; set; } = null!;

    /// <summary>In the add window of Canva: « presentation », « video » or « other ».</summary>
    [SupplyParameterFromQuery(Name = "type")]
    private string? CanvaType { get; set; }

    /// <summary>The exports of the list's Canva contents.</summary>
    private async Task ReadCanvaExportsAsync()
    {
        var ids = view?.Contents.Select(c => c.Canva?.ExportId).OfType<Guid>().ToList() ?? [];
        if (ids.Count > 0)
        {
            canvaExports = await CanvaDesigns.FindExportsAsync(ids);
            canvaZone = (await Organizations.CurrentAsync())?.TimeZone is { } zoneId && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var found) ? found : TimeZoneInfo.Utc;
        }
    }

    /// <summary>The designs of the account, when the add window of Canva is open.</summary>
    private async Task ReadCanvaDesignsAsync()
    {
        if (AddApp == Applications.Canva && Access.CanEdit && enabledApps.Contains(Applications.Canva))
        {
            canvaDesigns = await CanvaDesigns.ListAsync(Search);
        }
    }

    /// <summary>« Ajouter ce design »: refused under the window when nothing is chosen, the design is gone, too long or Canva does not answer.</summary>
    private async Task PickCanvaAsync()
    {
        var chosen = Form("DesignId");
        if (string.IsNullOrWhiteSpace(chosen))
        {
            dialogError = CanvaText["NothingChosen"].Value;
            return;
        }

        if (canvaDesigns.Designs.FirstOrDefault(d => d.Id == chosen) is { } listed && CanvaEditor.Refusal(new CanvaSettings
        {
            IsVideo = listed.Kind == CanvaDesignKind.Video,
            PageCount = listed.Pages,
            SecondsPerPage = defaultSeconds,
        }) is { } refused)
        {
            dialogError = CanvaText[refused.ToString()].Value;
            return;
        }

        var (outcome, _) = await CanvaContents.AddAsync(Id, PostedVersion, chosen, Position - 1);
        switch (outcome)
        {
            case CanvaAddOutcome.Done:
                Navigation.NavigateTo($"{Back}?done=Added");
                break;
            case CanvaAddOutcome.Unreachable or CanvaAddOutcome.Gone or CanvaAddOutcome.TooMany or CanvaAddOutcome.TooLong:
                dialogError = CanvaText[outcome.ToString()].Value;
                break;
            default:
                await AfterAsync(outcome == CanvaAddOutcome.NotFound ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed, "");
                break;
        }
    }
}
