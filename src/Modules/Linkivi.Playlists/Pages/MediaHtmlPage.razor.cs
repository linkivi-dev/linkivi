using System.Text.Json;
using Linkivi.Playlists.Contracts;
using Linkivi.Playlists.HtmlPages;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The tab « Pages HTML »: « new » starts a page (« model » once chosen), « edit » writes one, « delete » asks before deleting one. Opened from a list
/// (« playlist », with « at » or « content »), the window comes back to it.
/// </summary>
public partial class MediaHtmlPage
{
    private IReadOnlyList<HtmlPageCard> cards = [];
    private string? error;
    private bool canva;
    private bool immich;
    private bool google;

    [Inject]
    private HtmlPageLibrary Library { get; set; } = null!;

    [Inject]
    private PlaylistAccess Access { get; set; } = null!;

    [Inject]
    private ApplicationSettings Apps { get; set; } = null!;

    [Inject]
    private Contracts.IInstalledApplications Installed { get; set; } = null!;

    [Inject]
    private TimeProvider Clock { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "new")]
    private bool New { get; set; }

    [SupplyParameterFromQuery(Name = "model")]
    private string? Model { get; set; }

    [SupplyParameterFromQuery(Name = "edit")]
    private Guid? EditId { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private Guid? DeleteId { get; set; }

    [SupplyParameterFromQuery(Name = "playlist")]
    private Guid? PlaylistId { get; set; }

    [SupplyParameterFromQuery(Name = "content")]
    private Guid? ContentId { get; set; }

    [SupplyParameterFromQuery(Name = "at")]
    private int? At { get; set; }

    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    /// <summary>Where the window closes: the content or the list it was opened from, otherwise the tab.</summary>
    private string Back => PlaylistId is not { } list ? HtmlPageEndpoints.Path
        : ContentId is { } content ? $"/playlists/{list}?content={content}"
        : $"/playlists/{list}?add={Applications.HtmlPage}" + (At is { } at ? $"&at={at}" : "");

    private string Texts => JsonSerializer.Serialize(T.GetAllStrings(includeParentCultures: true).Where(s => s.Name.StartsWith("Js", StringComparison.Ordinal))
        .GroupBy(s => s.Name).ToDictionary(g => g.Key, g => T[g.Key].Value)).Replace("<", "\\u003c", StringComparison.Ordinal);

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        if (!await Apps.IsOnAsync(Applications.HtmlPage))
        {
            Navigation.NavigateTo(MediaSources.LibraryPath);
            return;
        }

        canva = await Installed.IsOnAsync(Applications.Canva);
        immich = await Installed.IsOnAsync(Applications.Immich);
        foreach (var application in IInstalledApplications.GoogleApplications)
        {
            google = google || await Installed.IsOnAsync(application);
        }

        cards = await Library.ListAsync();
    }

    private async Task DuplicateAsync()
    {
        if (!Access.CanEdit || !Guid.TryParse(Http?.Request.Form["duplicate"], out var id))
        {
            return;
        }

        var copied = await Library.DuplicateAsync(id, name => T["CopyOf", name]);
        if (copied.Outcome == HtmlPageOutcome.Done)
        {
            Navigation.NavigateTo($"{HtmlPageEndpoints.Path}?done=Duplicated");
            return;
        }

        error = T[copied.Outcome == HtmlPageOutcome.StorageFull ? "SaveFull" : "SaveGone"];
    }

    private async Task DeleteAsync(HtmlPageCard card)
    {
        if (Access.CanEdit && await Library.DeleteAsync(card.Id))
        {
            Navigation.NavigateTo($"{HtmlPageEndpoints.Path}?done=Deleted");
        }
    }

    private string After(string done) => PlaylistId is { } list ? $"/playlists/{list}?done={done}" : $"{HtmlPageEndpoints.Path}?done=Saved";

    private static string Edit(HtmlPageCard card) => $"{HtmlPageEndpoints.Path}?edit={card.Id}";

    private string Uses(HtmlPageCard card) => card.Lists.Count switch { 0 => T["UsedNone"], 1 => T["UsedOne"], var n => T["UsedMany", n] };
}
