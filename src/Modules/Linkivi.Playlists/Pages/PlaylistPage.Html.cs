using Linkivi.Playlists.Contracts;
using Linkivi.Playlists.HtmlPages;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>The Page HTML contents of a playlist: add some, set one, and those a screen could not show (applications.md, rules 145, 146 and 149).</summary>
public partial class PlaylistPage
{
    private IReadOnlyList<HtmlPageCard> htmlCards = [];

    /// <summary>The fields as posted, after a refusal.</summary>
    private HtmlPageValues? htmlPosted;

    /// <summary>Whether the pages can be written now: the application is on and the offer has it.</summary>
    private bool htmlOn;

    private HashSet<Guid> blockedPages = [];

    /// <summary>The contents blocked, once each, with a screen the person sees.</summary>
    private IReadOnlyList<(ContentView Content, string Screen)> blockedContents = [];

    [Inject]
    private HtmlPageLibrary HtmlLibrary { get; set; } = null!;

    [Inject]
    private HtmlPageContents HtmlContents { get; set; } = null!;

    [Inject]
    private IEnumerable<IBlockedPages> BlockedBy { get; set; } = null!;

    private async Task ReadBlockedPagesAsync()
    {
        if (view?.Contents.Where(c => c.IsHtmlPage).ToList() is not { Count: > 0 } pages)
        {
            return;
        }

        htmlOn = await Apps.IsOnAsync(Applications.HtmlPage);
        var told = new List<BlockedPage>();
        foreach (var source in BlockedBy)
        {
            told.AddRange((await source.ListAsync()).Where(b => Access.Sees(b.ZoneId)));
        }

        // A page changed since then is not blocked any more, as far as anyone knows.
        blockedPages = told.Select(b => b.DocumentId).ToHashSet();
        blockedContents = pages.DistinctBy(c => c.HtmlDocumentId)
            .Select(c => (c, told.FirstOrDefault(b => b.DocumentId == c.HtmlDocumentId)?.Screen))
            .Where(c => c.Screen is not null).Select(c => (c.c, c.Screen!)).ToList();
    }

    private async Task PickPagesAsync()
    {
        if (!Access.CanEdit)
        {
            return;
        }

        var chosenPages = Many("PageIds").Select(id => Guid.TryParse(id, out var page) ? page : Guid.Empty).Where(id => id != Guid.Empty).Distinct().ToList();
        await AfterAsync(await HtmlContents.AddAsync(Id, PostedVersion, chosenPages, Position - 1), "?done=Added");
    }

    private async Task SaveHtmlAsync(ContentView content)
    {
        if (!Access.CanEdit)
        {
            return;
        }

        if (Form("act") == "remove")
        {
            await AfterAsync(await Editor.RemoveAsync(Id, content.Id, PostedVersion), "?done=Removed");
            return;
        }

        var read = HtmlPageForm.Read(Form, content.HtmlPage!, content.DurationSeconds, content.HtmlPageName ?? "");
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            htmlPosted = HtmlPageValues.Posted(Form);
            return;
        }

        await AfterAsync(await HtmlContents.SaveAsync(Id, content.Id, PostedVersion, read.Settings, read.DurationSeconds), "?done=Saved");
    }
}
