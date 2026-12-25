using Linkivi.Canva.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The tab « Canva » of the page Médias (medias.md, rules 17 to 23): browsed by folder like the add window (applications.md, rule 100), every
/// design for a search or a type; « open » shows the viewer, « addto » the window « Ajouter à une liste… ».
/// </summary>
public partial class MediaCanvaPage
{
    private static readonly (string? Key, string Label)[] Types =
        [(null, "TypeAll"), ("presentation", "TypePresentations"), ("video", "TypeVideos"), ("other", "TypeOthers")];

    private CanvaDesignList designs = new(CanvaReach.Ready, []);
    private ILookup<string, ContentUser> uses = Array.Empty<ContentUser>().ToLookup(u => u.Key);
    private IReadOnlyList<PlaylistCard> lists = [];
    private CanvaDesign? opened;
    private CanvaDesign? adding;
    private string? error;
    private string? dialogError;
    private bool html;
    private bool immich;
    private bool google;

    /// <summary>The last copy into the library of each file shown (rule 26).</summary>
    private IReadOnlyDictionary<string, Linkivi.Media.Contracts.LibraryCopyView> copies = new Dictionary<string, Linkivi.Media.Contracts.LibraryCopyView>();

    [Inject]
    private ICanvaDesigns Canva { get; set; } = null!;

    [Inject]
    private ContentUses Uses { get; set; } = null!;

    [Inject]
    private CanvaEditor Contents { get; set; } = null!;

    [Inject]
    private PlaylistService Playlists { get; set; } = null!;

    [Inject]
    private PlaylistAccess Access { get; set; } = null!;

    [Inject]
    private Linkivi.Playlists.Contracts.IInstalledApplications Installed { get; set; } = null!;

    [Inject]
    private Linkivi.Folders.Contracts.FolderLabels Labels { get; set; } = null!;

    [Inject]
    private Linkivi.Media.Contracts.ILibraryCopies Copies { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "q")]
    private string? Search { get; set; }

    /// <summary>« presentation », « video » or « other »; null for every type.</summary>
    [SupplyParameterFromQuery(Name = "type")]
    private string? Type { get; set; }

    /// <summary>The folder open: its ids from the top with « / » between them, « root » for the top; null for the one open last time.</summary>
    [SupplyParameterFromQuery(Name = "folder")]
    private string? Folder { get; set; }

    [SupplyParameterFromQuery(Name = "open")]
    private string? Open { get; set; }

    [SupplyParameterFromQuery(Name = "addto")]
    private string? AddTo { get; set; }

    private bool CanManage => Access.CanManage;

    private List<CanvaDesign> shown = [];

    private List<CanvaDesign> Shown => shown;

    /// <summary>The tab as it is: the folder open, or the search and the type.</summary>
    private string Here => MediaSources.CanvaPath + Query(Type);

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        if (!await Installed.IsOnAsync(Applications.Canva))
        {
            Navigation.NavigateTo(MediaSources.LibraryPath);
            return;
        }

        html = await Installed.IsOnAsync(Applications.HtmlPage);
        immich = await Installed.IsOnAsync(Applications.Immich);
        google = await Installed.AnyGoogleOnAsync(CancellationToken.None);
        designs = string.IsNullOrWhiteSpace(Search) && Type is null ? await Canva.BrowseAsync(Folder) : await Canva.ListAsync(Search);
        shown = designs.Designs.Where(d => Type is null || CanvaShapes.KindKey(d.Kind) == Type).ToList();
        uses = await Uses.OfCanvaAsync();
        if ((AddTo ?? Open) is { Length: > 0 } asked)
        {
            var found = Shown.FirstOrDefault(d => d.Id == asked) ?? (await Canva.FindAsync(asked)).Design;
            if (found is null)
            {
                error = designs.Reach == CanvaReach.Ready ? C["Gone"].Value : null;
                return;
            }

            opened = AddTo is null ? found : null;
            adding = AddTo is not null && Access.CanEdit ? found : null;
            if (adding is not null)
            {
                lists = await Playlists.ListAsync();
                await Labels.ReadAsync();
            }
        }

        copies = await Copies.LastAsync(
            Linkivi.Media.Contracts.LibraryCopyOrigin.Canva, shown.Select(d => d.Id).Concat(opened is null ? [] : [opened.Id]).Distinct().ToList());
    }

    /// <summary>« Copier dans la médiathèque » (rule 22): the export runs in the background; the viewer follows it (rule 26).</summary>
    private async Task CopyAsync()
    {
        if (opened is null || !Access.CanEdit)
        {
            return;
        }

        var start = await Canva.CopyAsync(opened.Id);
        if (start.Reach != CanvaReach.Ready)
        {
            error = C["Unreachable"].Value;
            return;
        }

        if (start.Design is null)
        {
            error = C["Gone"].Value;
            opened = null;
            return;
        }

        Navigation.NavigateTo(OpenLink(opened.Id));
    }

    /// <summary>« Ajouter » (rule 20): at the end of the list chosen, then the list opens on « Préparation » (applications.md, rule 102).</summary>
    private async Task AddAsync()
    {
        if (adding is null)
        {
            return;
        }

        var animated = CanvaForm.AnimatedOf(Form(CanvaForm.ModeField));
        if (!Guid.TryParse(Form("List"), out var list) || await Playlists.FindAsync(list) is not { } playlist)
        {
            dialogError = T["ChooseList"].Value;
            return;
        }

        if (animated is null && adding.Kind != CanvaDesignKind.Video)
        {
            dialogError = C["NoMode"].Value;
            return;
        }

        var (outcome, _, placed) = await Contents.AddAsync(list, playlist.Version, adding.Id, animated: animated ?? true);
        switch (outcome)
        {
            case CanvaAddOutcome.Done:
                Navigation.NavigateTo($"/playlists/{list}?prepare={placed}");
                break;
            case CanvaAddOutcome.Changed:
                dialogError = T["ListChanged"].Value;
                break;
            case CanvaAddOutcome.NotFound:
                dialogError = T["ChooseList"].Value;
                break;
            default:
                dialogError = C[outcome.ToString()].Value;
                break;
        }
    }

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private int Index(string id) => shown.FindIndex(d => d.Id == id);

    /// <summary>The design before or after the one open, among those shown; null at an end, or when the one open is not shown.</summary>
    private string? Neighbour(int step) =>
        opened is not null && Index(opened.Id) is var at and >= 0 && at + step >= 0 && at + step < Shown.Count ? OpenLink(Shown[at + step].Id) : null;

    private string OpenLink(string id) => Here + (Here.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "open=" + Uri.EscapeDataString(id);

    private string AddLink(string id) => Here + (Here.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "addto=" + Uri.EscapeDataString(id);

    private string TypeLink(string? type) => MediaSources.CanvaPath + Query(type, keepFolder: false);

    private string FolderLink(int? depth, string? next) => $"{MediaSources.CanvaPath}?folder={CanvaFolderTrail.Path(designs.Path, depth, next)}";

    /// <summary>The search, the type, or the folder open when neither is set.</summary>
    private string Query(string? type, bool keepFolder = true)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            parts.Add("q=" + Uri.EscapeDataString(Search));
        }

        if (type is not null)
        {
            parts.Add("type=" + type);
        }

        if (parts.Count == 0 && keepFolder && designs.ByFolder)
        {
            parts.Add("folder=" + CanvaFolderTrail.Path(designs.Path, designs.Path.Count == 0 ? null : designs.Path.Count - 1, null));
        }

        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }
}
