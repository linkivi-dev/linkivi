using System.Globalization;
using Linkivi.Immich.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The tab « Immich » of the page Médias (medias.md, rule 24): the albums, then « album » opens one (« kind » and « count » narrow and widen it),
/// « open » shows the viewer of an item of the album.
/// </summary>
public partial class MediaImmichPage
{
    private static readonly (string? Key, string Label)[] Kinds = [(null, "KindAll"), ("photos", "KindPhotos"), ("videos", "KindVideos")];

    private ImmichAlbumList albums = new(ImmichReach.Ready, []);
    private ImmichAlbumPage? page;
    private ImmichAccountView? server;
    private ImmichItem? opened;
    private string? error;
    private IReadOnlyList<Linkivi.Media.Contracts.ImportedFile> refused = [];
    private bool canva;
    private bool google;

    [Inject]
    private IImmichAlbums Albums { get; set; } = null!;

    [Inject]
    private IImmichAccount Account { get; set; } = null!;

    [Inject]
    private PlaylistAccess Access { get; set; } = null!;

    [Inject]
    private Linkivi.Playlists.Contracts.IInstalledApplications Installed { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [SupplyParameterFromQuery(Name = "q")]
    private string? Search { get; set; }

    [SupplyParameterFromQuery(Name = "album")]
    private string? Album { get; set; }

    /// <summary>« photos » or « videos »; null for both.</summary>
    [SupplyParameterFromQuery(Name = "kind")]
    private string? Kind { get; set; }

    [SupplyParameterFromQuery(Name = "count")]
    private int? Count { get; set; }

    [SupplyParameterFromQuery(Name = "open")]
    private string? Open { get; set; }

    /// <summary>« copied » after « Copier dans la médiathèque ».</summary>
    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    private ImmichReach Reach => page?.Reach ?? albums.Reach;

    private int Shown => Math.Clamp(Count ?? IImmichAlbums.Page, IImmichAlbums.Page, 1000);

    private ImmichItemKind? KindOf => Kind switch { "photos" => ImmichItemKind.Photo, "videos" => ImmichItemKind.Video, _ => null };

    private List<ImmichAlbum> ShownAlbums => string.IsNullOrWhiteSpace(Search)
        ? albums.Albums.ToList()
        : albums.Albums.Where(a => a.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();

    private string? DoneText => Done == "copied" && opened is not null ? T["Copied", opened.FileName].Value : null;

    /// <summary>The tab as it is: the album open with its kind and its count, or the search.</summary>
    private string Here => Album is null ? MediaSources.ImmichPath + (string.IsNullOrWhiteSpace(Search) ? "" : "?q=" + Uri.EscapeDataString(Search)) : AlbumQuery(Kind, Count);

    private string MoreLink => AlbumQuery(Kind, Shown + IImmichAlbums.Page);

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        if (!await Installed.IsOnAsync(Applications.Immich))
        {
            Navigation.NavigateTo(MediaSources.LibraryPath);
            return;
        }

        canva = await Installed.IsOnAsync(Applications.Canva);
        google = await Installed.AnyGoogleOnAsync(CancellationToken.None);
        server = await Account.GetAsync();
        if (Album is { Length: > 0 } album)
        {
            page = await Albums.OpenAsync(album, KindOf, Shown);
            opened = Open is null ? null : page.Items.FirstOrDefault(i => i.Id == Open);
        }
        else
        {
            albums = await Albums.ListAsync();
        }
    }

    /// <summary>« Copier dans la médiathèque »: the file is copied now, then the viewer says so.</summary>
    private async Task CopyAsync()
    {
        if (opened is null || !Access.CanEdit)
        {
            return;
        }

        var copy = await Albums.CopyAsync(opened.Id);
        if (copy.Media is not null)
        {
            Navigation.NavigateTo(OpenLink(opened.Id) + "&done=copied");
            return;
        }

        if (copy.OverOffer is { } over)
        {
            refused = [over];
            return;
        }

        error = copy.Reach == ImmichReach.Ready && copy.Refused ? T["CopyRefused"].Value : T["CopyDown"].Value;
    }

    private string ItemsText(int count) => count == 1 ? T["ItemsOne"] : T["ItemsMany", count];

    private static string Day(DateTimeOffset at) => at.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    private int Index(string id) => page?.Items.ToList().FindIndex(i => i.Id == id) ?? -1;

    /// <summary>The item before or after the one open, among those shown; null at an end.</summary>
    private string? Neighbour(int step) =>
        opened is not null && page is { } open && Index(opened.Id) is var at and >= 0 && at + step >= 0 && at + step < open.Items.Count
            ? OpenLink(open.Items[at + step].Id)
            : null;

    private static string AlbumLink(string id) => $"{MediaSources.ImmichPath}?album={Uri.EscapeDataString(id)}";

    private string KindLink(string? kind) => AlbumQuery(kind, null);

    private string OpenLink(string id) => AlbumQuery(Kind, Count) + "&open=" + Uri.EscapeDataString(id);

    private string AlbumQuery(string? kind, int? count) =>
        AlbumLink(Album ?? "") + (kind is null ? "" : "&kind=" + kind) + (count is { } shown && shown > IImmichAlbums.Page ? "&count=" + shown.ToString(CultureInfo.InvariantCulture) : "");
}
