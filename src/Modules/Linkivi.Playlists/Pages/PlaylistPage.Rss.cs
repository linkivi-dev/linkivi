using Linkivi.Feeds.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>The window of a Flux RSS content in a playlist: « Vérifier », add, save, remove (applications.md, rules 48 to 54).</summary>
public partial class PlaylistPage
{
    /// <summary>What the last reading of the address gave, shown under it and drawn in the preview.</summary>
    private FeedCheck? rssCheck;

    /// <summary>The fields as posted, after « Vérifier » or a refusal.</summary>
    private RssValues? rssPosted;

    /// <summary>
    /// « Vérifier » reads the feed; saving reads it too and refuses an address that is not a feed, but keeps one that does not answer:
    /// it will be read again (rule 48). <paramref name="content"/> is null for a new content.
    /// </summary>
    private async Task SaveRssAsync(ContentView? content)
    {
        if (!Access.CanEdit)
        {
            return;
        }

        if (Form("act") == "remove" && content is not null)
        {
            await AfterAsync(await Editor.RemoveAsync(Id, content.Id, PostedVersion), "?done=Removed");
            return;
        }

        var current = content?.Rss ?? new RssSettings();
        var read = RssForm.Read(Form, current);
        var errors = read.Errors.ToDictionary();
        rssPosted = RssValues.Posted(Form);
        if (!errors.ContainsKey("Address"))
        {
            rssCheck = await Feeds.CheckAsync(read.Settings.Address);
            if (rssCheck.Status is FeedStatus.NotAFeed or FeedStatus.Invalid)
            {
                errors["Address"] = rssCheck.Status == FeedStatus.NotAFeed ? ContentError.NotAFeed : ContentError.AddressInvalid;
            }
        }

        if (Form("act") == "check")
        {
            contentErrors = errors.Where(e => e.Key == "Address").ToDictionary();
            return;
        }

        if (errors.Count > 0)
        {
            contentErrors = errors;
            return;
        }

        var title = rssCheck?.News?.Title ?? (read.Settings.Address == current.Address ? current.FeedTitle : null);
        var settings = read.Settings with { FeedTitle = title };
        var outcome = content is null
            ? await RssContents.AddAsync(Id, PostedVersion, settings, Position - 1)
            : await RssContents.SaveAsync(Id, content.Id, PostedVersion, settings);
        await AfterAsync(outcome, content is null ? "?done=Added" : "?done=Saved");
    }
}
