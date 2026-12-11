using Linkivi.Playlists.Compositions;
using Linkivi.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Linkivi.Playlists.Pages;

/// <summary>The page « Compositions » (compositions.md, rules 1 to 1 quater; maquettes/compositions-bibliotheque.html): cards, ⋯ menu and its windows.</summary>
public partial class CompositionsPage
{
    private IReadOnlyList<CompositionCard> cards = [];
    private IReadOnlyList<CompositionCard> shown = [];
    private IReadOnlyList<PlaylistCard> lists = [];
    private FilterQuery query = null!;
    private DateTimeOffset now;
    private string? error;
    private string? dialogError;

    [CascadingParameter]
    private HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "preview")]
    private Guid? Preview { get; set; }

    [SupplyParameterFromQuery(Name = "delete")]
    private Guid? Delete { get; set; }

    /// <summary>« Déplacer vers… »: the composition to put in a folder (interface.md, rule 22).</summary>
    [SupplyParameterFromQuery(Name = "move")]
    private Guid? Move { get; set; }

    [SupplyParameterFromQuery(Name = "addto")]
    private Guid? AddTo { get; set; }

    /// <summary>« Saved », « Deleted », « Duplicated » or « Added »: the message at the top after a change.</summary>
    [SupplyParameterFromQuery(Name = "done")]
    private string? Done { get; set; }

    /// <summary>With « Added »: the list it joined.</summary>
    [SupplyParameterFromQuery(Name = "to")]
    private Guid? To { get; set; }

    private string Back => query.Query.Length == 0 ? "/compositions" : $"/compositions?{query.Query[1..]}";

    private string CountText => AtRoot && folderCards.Count > 0
        ? F[folderCards.Count == 1 ? "FolderOne" : "FolderMany", folderCards.Count] + " · " + CountOf(cards.Count)
        : query.Filtered || query.Search is not null
        ? T["CountOf", shown.Count, cards.Count].Value
        : T[cards.Count == 1 ? "CountOne" : "CountMany", cards.Count].Value;

    private string? DoneText => Done switch
    {
        "Saved" => T["Saved"].Value,
        "Deleted" => T["Deleted"].Value,
        "Duplicated" => T["Duplicated"].Value,
        "Added" when lists.FirstOrDefault(l => l.Id == To) is { } list => T["AddedTo", list.Name].Value,
        _ => null,
    };

    protected override async Task OnInitializedAsync()
    {
        if (!Access.CanView)
        {
            Navigation.NavigateTo("/organizations");
            return;
        }

        now = Clock.GetUtcNow();
        query = CompositionWords.Query(Navigation.Uri);
        MakeDesk();
        cards = await Library.ListAsync();
        await LoadFoldersAsync();
        shown = desk.Scope(CompositionWords.Filter(cards, query), c => c.Id, query.Search is not null || query.Filtered);
        if (Done == "Added" || (AddTo is not null && Access.CanEdit))
        {
            lists = await Playlists.ListAsync();
            await FolderLabels.ReadAsync();
        }

        if ((Preview ?? Delete ?? AddTo ?? Move) is { } asked && Find(asked) is null)
        {
            error = T["Gone"].Value;
        }

        if (Delete is { } doomed && Access.CanEdit)
        {
            deleteScenes = await Library.ScenesAsync(doomed);
        }
    }

    /// <summary>The scenes whose fixed part shows the composition asked for deletion: it stays (scenes.md, rule 7 bis).</summary>
    private IReadOnlyList<string> deleteScenes = [];

    private CompositionCard? Find(Guid? id) => id is null ? null : cards.FirstOrDefault(c => c.Id == id);

    /// <summary>The page with one more parameter, the filters kept.</summary>
    private string Link(string parameter) => $"/compositions?{parameter}{query.Query}";

    /// <summary>A click on a card opens the tool; a reader sees the preview.</summary>
    private string OpenHref(CompositionCard card) => Access.CanEdit ? $"/compositions/{card.Id}" : Link($"preview={card.Id}");

    private string? Form(string key) => Http?.Request.HasFormContentType == true && Http.Request.Form.TryGetValue(key, out var value) ? value.ToString() : null;

    private async Task DuplicateAsync()
    {
        var (outcome, copy) = Guid.TryParse(Form("duplicate"), out var id) ? await Library.DuplicateAsync(id, name => T["CopyOf", name].Value) : (PlaylistOutcome.NotFound, null);
        if (outcome != PlaylistOutcome.Done)
        {
            error = outcome == PlaylistOutcome.PlanLimit ? T["PlanCompositions"].Value : T["Gone"].Value;
            return;
        }

        if (copy is { } made)
        {
            await desk.FollowAsync(id, made);
        }

        Navigation.NavigateTo(Here(folder?.Id, "done=Duplicated"));
    }

    private async Task DeleteAsync(CompositionCard card)
    {
        if (await Library.DeleteAsync(card.Id) != PlaylistOutcome.Done)
        {
            error = T["Gone"].Value;
            return;
        }

        Navigation.NavigateTo(Here(folder?.Id, "done=Deleted"));
    }

    private async Task AddAsync(CompositionCard card)
    {
        if (!Guid.TryParse(Form("List"), out var list))
        {
            dialogError = T["ChooseList"].Value;
            return;
        }

        if (await Library.AddToPlaylistAsync(card.Id, list, null) != PlaylistOutcome.Done)
        {
            error = T["Gone"].Value;
            AddTo = null;
            return;
        }

        Navigation.NavigateTo(Here(folder?.Id, $"done=Added&to={list}"));
    }
}
