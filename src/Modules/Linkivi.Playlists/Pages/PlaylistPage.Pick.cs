using Linkivi.Media.Contracts;

namespace Linkivi.Playlists.Pages;

/// <summary>The add window of a playlist: a media, several media, a composition, or files imported on the way (listes.md, rules 2 and 10).</summary>
public partial class PlaylistPage
{
    /// <summary>The media chosen is added as a new content, or becomes the media of the content being changed (rules 2 and 10).</summary>
    private async Task PickAsync()
    {
        if (Several)
        {
            await PickManyAsync();
            return;
        }

        chosen = Guid.TryParse(Form("MediaId"), out var mediaId) ? mediaId : null;
        if (Changed is { IsSlideshow: true } slideshow && Slide is { } slide)
        {
            await AfterAsync(await Slideshows.ReplaceAsync(Id, slideshow.Id, PostedVersion, slide, chosen), $"?content={slideshow.Id}");
            return;
        }

        if (Changed is { } content)
        {
            await AfterAsync(await Editor.ReplaceMediaAsync(Id, content.Id, PostedVersion, chosen), $"?content={content.Id}");
            return;
        }

        await AfterAsync(await Editor.AddMediaAsync(Id, PostedVersion, AddType, chosen, Position - 1), "?done=Added");
    }

    /// <summary>The media chosen, in the order of the clicks, make a new slideshow or join the one being set (applications.md, rule 34).</summary>
    private async Task PickManyAsync()
    {
        var ids = Many("MediaId").Select(text => Guid.TryParse(text, out var id) ? id : (Guid?)null).OfType<Guid>().ToList();
        if (Appended is { } slideshow)
        {
            await AfterAsync(await Slideshows.AppendAsync(Id, slideshow.Id, PostedVersion, ids), $"?content={slideshow.Id}");
            return;
        }

        var name = T["SlideshowDefaultName", T[AppNames.Name(AddApp!)].Value, ContentForm.DateText(DateOnly.FromDateTime(DateTime.UtcNow))].Value;
        await AfterAsync(await Slideshows.AddAsync(Id, PostedVersion, AddType, ids, name, Position - 1), "?done=Added");
    }

    /// <summary>The composition chosen joins the list, where the application was dropped or at the end (compositions.md, rule 1 quinquies).</summary>
    private async Task PickCompositionAsync()
    {
        if (!Guid.TryParse(Form("CompositionId"), out var composition))
        {
            dialogError = T["NothingChosenComposition"].Value;
            compositions = await Compositions.ListAsync();
            return;
        }

        await AfterAsync(await Compositions.AddToPlaylistAsync(composition, Id, Position - 1), "?done=Added");
    }

    /// <summary>The files the offer refused at the last import of the add window (medias.md, rule 10 bis).</summary>
    private IReadOnlyList<ImportedFile> importRefused = [];

    /// <summary>A file imported from the add window joins the library and becomes the choice.</summary>
    private async Task ImportAsync()
    {
        var files = Http?.Request.HasFormContentType == true ? Http.Request.Form.Files.Where(f => f.Name == "files" && f.Length > 0).ToList() : [];
        if (files.Count is 0 or > ImportLimits.MaxFiles)
        {
            dialogError = files.Count == 0 ? T["ChooseFiles"].Value : T["ImportTooMany", ImportLimits.MaxFiles].Value;
            return;
        }

        var results = await Library.ImportAsync(files.Select(f => new UploadedFile(f.FileName, f.Length, f.OpenReadStream)).ToList());
        var refused = results.Where(r => r.Refusal is not null).Select(r => r.FileName).ToList();
        importRefused = results.Where(r => r.Refusal is ImportRefusal.TooHeavyForOffer or ImportRefusal.TooLongForOffer or ImportRefusal.StorageFull).ToList();
        dialogError = refused.Count > importRefused.Count ? T["ImportRefused", string.Join(", ", refused)].Value : null;
        searchCleared = true;
        library = await Library.ListAsync(null, 120, AddType);
        var shown = library.Select(m => m.Id).ToHashSet();
        var taken = results.Where(r => r.Id is not null).ToList();
        chosen = taken.Select(r => r.Id!.Value).FirstOrDefault(shown.Contains) is var first && first != Guid.Empty ? first : chosen;
        var waiting = taken.Where(r => !shown.Contains(r.Id!.Value)).Select(r => r.FileName).ToList();
        notice = waiting.Count > 0 ? T["ImportConverting", string.Join(", ", waiting)].Value : null;
    }
}
