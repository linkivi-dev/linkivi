using Linkivi.Canva.Contracts;
using Linkivi.Google.Contracts;
using Linkivi.Immich.Contracts;
using Linkivi.Media.Contracts;
using Linkivi.Playlists.Picked;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The sources of the add window of Image, Vidéo and Diaporama (applications.md, rules 131 to 137; ADR 0048).</summary>
public partial class PlaylistPage
{
    /// <summary>Remembers the last tab chosen in this browser.</summary>
    private const string SourceCookie = "linkivi-source";

    private PickerSources sources = new();

    /// <summary>For the window of a content or of a slideshow whose media come from a source.</summary>
    private SourceLinks? links;

    [Inject]
    private IImmichAccount ImmichServer { get; set; } = null!;

    [Inject]
    private PickedFiles Picked { get; set; } = null!;

    [Inject]
    private PickedCopies PickedCopies { get; set; } = null!;

    [Inject]
    private IImportRules ImportRules { get; set; } = null!;

    [Inject]
    private IStringLocalizer<SourceText> SourceText { get; set; } = null!;

    /// <summary>In the add window of the base applications: the tab open.</summary>
    [SupplyParameterFromQuery(Name = "from")]
    private string? From { get; set; }

    /// <summary>In the tab « Immich »: the album open.</summary>
    [SupplyParameterFromQuery(Name = "album")]
    private string? Album { get; set; }

    /// <summary>In an album: how many items are shown.</summary>
    [SupplyParameterFromQuery(Name = "count")]
    private int? AlbumCount { get; set; }

    /// <summary>The media the window changes.</summary>
    private Guid? Replaced => Changed is { IsSlideshow: true } ? Slide : Changed?.MediaId;

    /// <summary>The address of the add window, without its tab.</summary>
    private string PickerSelf => $"{Back}?" + ((Changed ?? Appended) is { } content
            ? $"content={content.Id}&" + (Appended is not null ? "append=true" : "change=true" + (Slide is { } slide ? $"&slide={slide}" : ""))
            : $"add={AddApp}")
        + (Position is { } at ? $"&at={at}" : "");

    private async Task ReadLinksAsync()
    {
        if (Opened is { Origins: { Count: > 0 } origins })
        {
            await ReadZoneAsync();
            links = new SourceLinks(origins.Any(f => f.Source == Applications.Immich) ? (await ImmichServer.GetAsync())?.Address : null, canvaZone, Access.CanEdit);
        }
    }

    /// <summary>The tab open and what it shows (rule 131).</summary>
    private async Task ReadSourcesAsync()
    {
        var fresh = From is null && !HttpMethods.IsPost(Http?.Request.Method ?? "");
        var all = PickedFiles.Sources.Where(enabledApps.Contains).ToList();
        var origin = Replaced is { } media ? (await Picked.ViewsAsync([media])).GetValueOrDefault(media) : null;
        sources = new PickerSources { All = all, Fresh = fresh, Take = fresh || GoogleFileId is { Length: > 0 }, Ticked = origin is null ? [] : [PickedToken.Of(origin.Source, origin.FileId)], Page = origin?.Page ?? 1, Refused = GoogleRefused };
        if (all.Count == 0)
        {
            return;
        }

        bool Known(string? tab) => tab == PickerSources.Library || (tab is not null && all.Contains(tab));
        if (Known(From))
        {
            Http?.Response.Cookies.Append(SourceCookie, From!, new CookieOptions { MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Http.Request.IsHttps, IsEssential = true });
            await OpenAsync(From!);
        }
        else if (Replaced is not null)
        {
            await OpenAsync(origin is not null && all.Contains(origin.Source) ? origin.Source : PickerSources.Library);
        }
        else if (Http?.Request.Cookies[SourceCookie] is { } last && Known(last))
        {
            await OpenAsync(last);
        }
        else if (library.Count == 0 && string.IsNullOrWhiteSpace(Search))
        {
            await OpenFirstAsync(all);
        }
    }

    private Task<ImportNote?> FullAsync(string source) => ImportRules.ExplainAsync([new ImportedFile(PickerSources.NameOf(source), ImportRefusal.StorageFull)]);

    /// <summary>The library is empty: the first source that answers, otherwise the library.</summary>
    private async Task OpenFirstAsync(List<string> all)
    {
        foreach (var source in all)
        {
            await OpenAsync(source);
            if (sources is { Designs.Reach: CanvaReach.Ready, Albums.Reach: ImmichReach.Ready, Files.Reach: GoogleReach.Ready })
            {
                return;
            }

            sources = sources with { Current = PickerSources.Library, Designs = new(CanvaReach.Ready, []), Albums = new(ImmichReach.Ready, []), Files = new(GoogleReach.Ready, []) };
        }
    }

    private async Task OpenAsync(string source)
    {
        var full = source != PickerSources.Library && await ImportRules.RefusedAsync(AddType == MediaType.Video, 0, 0) == ImportRefusal.StorageFull;
        sources = sources with { Current = source, Full = full ? await FullAsync(source) : null };
        var video = AddType == MediaType.Video;
        switch (source)
        {
            case Applications.Canva:
                var designs = string.IsNullOrWhiteSpace(Search) ? await CanvaDesigns.BrowseAsync(CanvaFolderPath) : await CanvaDesigns.ListAsync(Search);
                sources = sources with { Designs = video ? designs : designs with { Designs = designs.Designs.Where(d => d.Kind != CanvaDesignKind.Video).ToList() } };
                break;
            case Applications.Immich when string.IsNullOrEmpty(Album):
                sources = sources with { Albums = await ImmichAlbums.ListAsync() };
                break;
            case Applications.Immich:
                var count = Math.Clamp(AlbumCount ?? IImmichAlbums.Page, IImmichAlbums.Page, 1000);
                var album = await ImmichAlbums.OpenAsync(Album, video ? ImmichItemKind.Video : ImmichItemKind.Photo, count);
                sources = sources with { Album = album, Count = count, Albums = new(album.Reach, []) };
                break;
            case Applications.GoogleDrive:
                var files = await GoogleFiles.ListAsync(GoogleFileKind.Drive);
                sources = sources with
                {
                    Files = files with { Files = files.Files.Where(f => f.Form == (video ? DriveForm.Video : DriveForm.Image)).ToList() },
                    Ticked = GoogleFileId is { Length: > 0 } just ? just.Split(',').Select(id => PickedToken.Of(source, id)).ToList() : sources.Ticked,
                };
                await ReadZoneAsync();
                break;
        }
    }

    /// <summary>The files picked in Google's window from this one: they join those of the company, ticked.</summary>
    private async Task KeepDriveAsync()
    {
        var kept = await GoogleFiles.KeepAsync(GoogleFileKind.Drive, (Form("FileIds") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
        if (kept.Reach == GoogleReach.Down)
        {
            dialogError = GoogleText["PickDown"].Value;
            return;
        }

        Navigation.NavigateTo($"{PickerSelf}&from={Applications.GoogleDrive}" + (kept.Kept.Count > 0 ? $"&file={Uri.EscapeDataString(string.Join(',', Several ? kept.Kept : kept.Kept.Take(1)))}" : "")
            + (kept.Refused > 0 ? $"&refused={kept.Refused}" : ""));
    }

    /// <summary>What the window chose, as the contents keep it; null when a source or the offer refuses, the reason in the window.</summary>
    private async Task<IReadOnlyList<Guid>?> ResolveAsync(bool several)
    {
        var choice = await Picked.ResolveAsync(Many("MediaId"), AddType, several, int.TryParse(Form("Page"), out var page) ? page : 1);
        if (choice.Problem is not { } problem)
        {
            return choice.Ids;
        }

        sources = sources with { Full = problem == PickProblem.StorageFull ? await FullAsync(sources.Current) : null };
        dialogError = problem == PickProblem.StorageFull ? null : PickRefused(problem, choice.Source);
        return null;
    }

    private string PickRefused(PickProblem problem, string? source) =>
        problem == PickProblem.TooMany ? SourceText["PickTooMany", SlideshowSettings.MaxMedia].Value : SourceText["Pick" + problem, PickerSources.NameOf(source!)].Value;

    /// <summary>The copies start once the contents that wait for them are saved; the message says that Linkivi copies.</summary>
    private async Task PlacedAsync(PlaylistOutcome outcome, IReadOnlyCollection<Guid> ids, string query)
    {
        if (outcome == PlaylistOutcome.Done)
        {
            await PickedCopies.StartAsync(ids);
            if (query == "?done=Added" && (await Picked.ViewsAsync(ids)).Values.Any(v => v.State is PickedState.Copying or PickedState.Converting))
            {
                query = "?done=Copying";
            }
        }

        await AfterAsync(outcome, query);
    }

    /// <summary>A content or a slide was removed: the copies no list shows any more leave the storage (rule 134).</summary>
    private async Task TidySourcesAsync(PlaylistOutcome outcome, ContentView? content)
    {
        if (outcome == PlaylistOutcome.Done && content is { Origins.Count: > 0 })
        {
            await PickedCopies.TidyAsync();
        }
    }

    /// <summary>« Réessayer » and the page of a Canva design, in the window of a content or of a slide (rules 133 and 135), once its settings are saved.</summary>
    private async Task<bool> ActOnSourceAsync(ContentView content, string act)
    {
        if (act == "retry")
        {
            foreach (var missing in content.Origins.Where(f => f is { Waiting: true, State: PickedState.Failed }))
            {
                if (await PickedCopies.RetryAsync(missing.Id, Access.AccountId) is { } off)
                {
                    await RefuseAsync(SourceText["RetryOff", PickerSources.NameOf(off)].Value);
                    return true;
                }
            }

            Navigation.NavigateTo(Back);
            return true;
        }

        if (act.StartsWith("retry:", StringComparison.Ordinal) && Guid.TryParse(act["retry:".Length..], out var file))
        {
            if (await PickedCopies.RetryAsync(file, Access.AccountId) is { } off)
            {
                await RefuseAsync(SourceText["RetryOff", PickerSources.NameOf(off)].Value);
                return true;
            }

            Navigation.NavigateTo($"{Back}?content={content.Id}");
            return true;
        }

        if (!act.StartsWith("page:", StringComparison.Ordinal) || !int.TryParse(act["page:".Length..], out var page) || content.Picked is not { Pages: > 1 } picked)
        {
            return false;
        }

        var choice = await Picked.ResolveAsync([PickedToken.Of(picked.Source, picked.FileId)], MediaType.Image, several: false, page);
        if (choice.Problem is { } problem)
        {
            await RefuseAsync(PickRefused(problem, picked.Source));
            return true;
        }

        var version = (await Playlists.FindAsync(Id))?.Version ?? 0;
        await PlacedAsync(await Editor.ReplaceMediaAsync(Id, content.Id, version, choice.Ids[0]), choice.Ids, $"?content={content.Id}");
        return true;
    }
}
