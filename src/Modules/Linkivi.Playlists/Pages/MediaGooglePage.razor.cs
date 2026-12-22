using System.Globalization;
using Linkivi.Google.Contracts;
using Linkivi.Organizations.Contracts;
using Linkivi.Playlists.Contracts;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>
/// The tab « Google » of the page Médias (medias.md, rule 25): the files chosen for the Google applications installed and on, narrowed by
/// « kind » and « q »; « open » shows the viewer, « addto » the window « Ajouter à une liste… ».
/// </summary>
public partial class MediaGooglePage
{
    private readonly List<GoogleFileKind> kinds = [];

    /// <summary>The kinds whose application is still in the Store; one installed and turned off is not proposed again.</summary>
    private List<GoogleFileKind> missing = [];
    private GoogleFileList files = new(GoogleReach.Ready, []);
    private List<GoogleFile> shown = [];
    private ILookup<string, ContentUser> uses = Array.Empty<ContentUser>().ToLookup(u => u.Key);
    private IReadOnlyList<PlaylistCard> lists = [];
    private TimeZoneInfo zone = TimeZoneInfo.Utc;
    private GoogleFile? opened;
    private GoogleFile? adding;
    private static readonly GoogleFileKind[] AllKinds = [GoogleFileKind.Slides, GoogleFileKind.Docs, GoogleFileKind.Sheets, GoogleFileKind.Drive];

    private string? error;
    private string? dialogError;

    /// <summary>Why the last « Copier dans la médiathèque » of the file open failed.</summary>
    private GoogleCopyProblem copyProblem;
    private bool canva;
    private bool immich;

    [Inject]
    private IGoogleFiles Files { get; set; } = null!;

    [Inject]
    private ContentUses Uses { get; set; } = null!;

    [Inject]
    private GooglePagesEditor PageContents { get; set; } = null!;

    [Inject]
    private GoogleSheetsEditor SheetContents { get; set; } = null!;

    [Inject]
    private GoogleDriveEditor DriveContents { get; set; } = null!;

    [Inject]
    private PlaylistService Playlists { get; set; } = null!;

    [Inject]
    private PlaylistAccess Access { get; set; } = null!;

    [Inject]
    private IOrganizationDirectory Organizations { get; set; } = null!;

    [Inject]
    private IInstalledApplications Installed { get; set; } = null!;

    [Inject]
    private ApplicationSettings Settings { get; set; } = null!;

    [Inject]
    private Linkivi.Folders.Contracts.FolderLabels Labels { get; set; } = null!;

    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "q")]
    private string? Search { get; set; }

    /// <summary>« slides », « docs », « sheets » or « drive »; null for every file.</summary>
    [SupplyParameterFromQuery(Name = "kind")]
    private string? Kind { get; set; }

    [SupplyParameterFromQuery(Name = "open")]
    private string? Open { get; set; }

    [SupplyParameterFromQuery(Name = "addto")]
    private string? AddTo { get; set; }

    /// <summary>« Chosen », « Copying » or « Removed », once done.</summary>
    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    /// <summary>How many files picked in Google's window could not be read.</summary>
    [SupplyParameterFromQuery(Name = "refused")]
    private int Refused { get; set; }

    private GoogleFileKind? KindOf => kinds.Where(k => KeyOf(k) == Kind).Select(k => (GoogleFileKind?)k).FirstOrDefault();

    private string? DoneText => Done switch
    {
        "Copying" when opened is not null && copyProblem == GoogleCopyProblem.None => T["Copying", opened.Name].Value,
        "Chosen" => T["Chosen"].Value,
        "Removed" => T["Removed"].Value,
        _ => null,
    };

    /// <summary>A failure that has nothing to do with the offer, whose refusals are explained by <see cref="ImportNoteLine"/>.</summary>
    private bool CopyFailed => copyProblem != GoogleCopyProblem.None && ImportNoteLine.Of(copyProblem, "").Count == 0;

    /// <summary>The tab as it is: the search and the kind.</summary>
    private string Here => MediaSources.GooglePath + Query(Kind);

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        foreach (var kind in AllKinds)
        {
            if (await Installed.IsOnAsync(GoogleWords.ApplicationOf(kind)))
            {
                kinds.Add(kind);
            }
        }

        if (kinds.Count == 0)
        {
            Navigation.NavigateTo(MediaSources.LibraryPath);
            return;
        }

        var installed = await Settings.AllAsync();
        missing = AllKinds.Where(k => !installed.Contains(GoogleWords.ApplicationOf(k))).ToList();
        canva = await Installed.IsOnAsync(Applications.Canva);
        immich = await Installed.IsOnAsync(Applications.Immich);
        files = await Files.ListAsync(kinds);
        zone = (await Organizations.CurrentAsync())?.TimeZone is { } id && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found) ? found : TimeZoneInfo.Utc;
        shown = files.Files.Where(f => (KindOf is not { } kind || f.Kind == kind) && Matches(f)).ToList();
        uses = await Uses.OfGoogleAsync();
        await ReadAskedAsync();
    }

    /// <summary>The file « open » or « addto » names: every file chosen can be asked for, shown or not.</summary>
    private async Task ReadAskedAsync()
    {
        if ((AddTo ?? Open) is not { Length: > 0 } asked)
        {
            return;
        }

        if (files.Files.FirstOrDefault(f => f.Id == asked) is not { } file)
        {
            error = files.Reach == GoogleReach.Ready ? T["Gone"].Value : null;
            return;
        }

        if (AddTo is null)
        {
            opened = file;
            copyProblem = await Files.LastLibraryCopyAsync(file.Id);
        }
        else if (Access.CanEdit)
        {
            adding = file;
            lists = await Playlists.ListAsync();
            await Labels.ReadAsync();
        }
    }

    /// <summary>The files picked in Google's window join those of the company, whichever application they belong to.</summary>
    private async Task KeepAsync()
    {
        if (!Access.CanEdit)
        {
            return;
        }

        var chosen = await Files.KeepAsync(kinds, (Form("FileIds") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
        if (chosen.Reach != GoogleReach.Ready)
        {
            error = G["PickDown"].Value;
            return;
        }

        Navigation.NavigateTo(MediaSources.GooglePath + "?" + string.Join('&', new[]
        {
            chosen.Kept.Count > 0 ? "done=Chosen" : null,
            chosen.Refused > 0 ? string.Create(CultureInfo.InvariantCulture, $"refused={chosen.Refused}") : null,
        }.OfType<string>()));
    }

    /// <summary>« Copier dans la médiathèque »: in the background; the viewer says so.</summary>
    private async Task CopyAsync()
    {
        if (opened is null || !Access.CanEdit)
        {
            return;
        }

        var start = await Files.CopyToLibraryAsync(opened.Id);
        if (start is { Reach: not GoogleReach.Ready })
        {
            error = T["CopyDown"].Value;
        }
        else if (start?.File is null)
        {
            (error, opened) = (T["Gone"].Value, null);
        }
        else
        {
            Navigation.NavigateTo(Link("open", opened.Id) + "&done=Copying");
        }
    }

    /// <summary>« Retirer de Linkivi »: the lists that show the file keep it.</summary>
    private async Task RemoveAsync()
    {
        if (opened is not null && Access.CanEdit)
        {
            await Files.RemoveAsync(opened.Id);
            Navigation.NavigateTo(With(Here, "done=Removed"));
        }
    }

    /// <summary>« Ajouter »: at the end of the list chosen, as the add window of the application does; a table opens its window, to choose its tab.</summary>
    private async Task AddAsync()
    {
        if (adding is not { } file)
        {
            return;
        }

        var list = Guid.Empty;

        // A copy that ends at this moment changes the list too: the file goes at the end all the same.
        var (outcome, query) = (GoogleAddOutcome.Changed, "");
        for (var tries = 0; outcome == GoogleAddOutcome.Changed && tries < 3; tries++)
        {
            if (!Guid.TryParse(Form("List"), out list) || await Playlists.FindAsync(list) is not { } playlist)
            {
                dialogError = T["ChooseList"].Value;
                return;
            }

            (outcome, query) = file.Kind switch
            {
                GoogleFileKind.Sheets => await SheetContents.AddAsync(list, playlist.Version, file.Id) is var (sheet, content) ? (sheet, $"?content={content}") : default,
                GoogleFileKind.Drive => (await DriveContents.AddAsync(list, playlist.Version, [file.Id]), "?done=Added"),
                _ => (await PageContents.AddAsync(list, playlist.Version, GoogleWords.ApplicationOf(file.Kind), file.Id, portrait: PreviewFormat.Of(playlist.Screens) == PreviewFormats.Portrait), "?done=Added"),
            };
        }

        if (outcome == GoogleAddOutcome.Done)
        {
            Navigation.NavigateTo($"/playlists/{list}{query}");
            return;
        }

        dialogError = outcome switch
        {
            GoogleAddOutcome.Changed => T["ListChanged"].Value,
            GoogleAddOutcome.NotFound => T["ChooseList"].Value,
            _ => G.Of(file.Kind, outcome.ToString()).Value,
        };
    }

    /// <summary>The applications and the files each one shows: « Google Slides (présentations), Google Drive (images, vidéos et PDF) ».</summary>
    private string Holds(IEnumerable<GoogleFileKind> of) => string.Join(", ", of.Select(k => T["Holds" + k].Value));

    private bool Matches(GoogleFile file) => string.IsNullOrWhiteSpace(Search)
        || CultureInfo.CurrentCulture.CompareInfo.IndexOf(file.Name, Search.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    /// <summary>The file before or after the one open, among those shown; null at an end, or when the one open is not shown.</summary>
    private string? Neighbour(int step) =>
        opened is not null && shown.IndexOf(opened) is var at and >= 0 && at + step >= 0 && at + step < shown.Count ? Link("open", shown[at + step].Id) : null;

    private string Link(string what, string id) => With(Here, what + "=" + Uri.EscapeDataString(id));

    private static string With(string address, string query) => address + (address.Contains('?', StringComparison.Ordinal) ? "&" : "?") + query;

    private string KindLink(string? kind) => MediaSources.GooglePath + Query(kind);

    private static string KeyOf(GoogleFileKind kind) => kind.ToString().ToLowerInvariant();

    private static string Pair(string key, string value) => key + "=" + Uri.EscapeDataString(value);

    private string Query(string? kind)
    {
        var parts = new[] { string.IsNullOrWhiteSpace(Search) ? null : Pair("q", Search), kind is null ? null : Pair("kind", kind) }.OfType<string>().ToList();
        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }
}
