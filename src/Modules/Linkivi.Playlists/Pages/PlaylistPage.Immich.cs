using Linkivi.Immich.Contracts;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Linkivi.Playlists.Pages;

/// <summary>The add window of the Immich application and the « Album Immich » contents of the list (applications.md, rules 108 to 115; ADR 0039).</summary>
public partial class PlaylistPage
{
    private ImmichAlbumList immichAlbums = new(ImmichReach.Ready, []);

    /// <summary>The copies of the « Album Immich » contents of the list, for their progress and their problems.</summary>
    private IReadOnlyDictionary<Guid, ImmichCopyView> immichCopies = new Dictionary<Guid, ImmichCopyView>();

    /// <summary>The settings posted in the window of an « Album Immich » content, when one was refused.</summary>
    private ImmichSettings? postedImmich;

    [Inject]
    private IImmichAlbums ImmichAlbums { get; set; } = null!;

    [Inject]
    private IImmichCopies ImmichCopies { get; set; } = null!;

    [Inject]
    private ImmichEditor ImmichContents { get; set; } = null!;

    [Inject]
    private IStringLocalizer<ImmichListText> ImmichText { get; set; } = null!;

    private ImmichCopyView? ImmichCopyOf(ImmichSettings settings) => ImmichRowWords.CopyOf(settings, immichCopies);

    /// <summary>The copies of the list's « Album Immich » contents, first ones and updates.</summary>
    private async Task ReadImmichCopiesAsync()
    {
        var albums = view?.Contents.Select(c => c.Immich).OfType<ImmichSettings>().ToList() ?? [];
        if (albums.Count > 0)
        {
            immichCopies = await ImmichCopies.FindAsync(albums.Select(a => a.CopyId).Concat(albums.Select(a => a.UpdateId).OfType<Guid>()));
            canvaZone = (await Organizations.CurrentAsync())?.TimeZone is { } zoneId && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var found) ? found : TimeZoneInfo.Utc;
        }
    }

    /// <summary>The albums of the server, when the add window of Immich is open.</summary>
    private async Task ReadImmichAlbumsAsync()
    {
        if (AddApp == Applications.Immich && Access.CanEdit && enabledApps.Contains(Applications.Immich))
        {
            immichAlbums = await ImmichAlbums.ListAsync();
        }
    }

    /// <summary>« Ajouter l'album » (rule 108), or « Changer d'album… » for the content open: refused under the window when no album is chosen.</summary>
    private async Task PickImmichAsync()
    {
        if (Form("AlbumId") is not { Length: > 0 } chosen)
        {
            dialogError = ImmichText["NothingChosen"].Value;
            return;
        }

        int? count = Form("Choice") == "all" ? null : int.TryParse(Form("Count"), out var some) ? Math.Clamp(some, 1, IImmichCopies.MaxItems) : ImmichSettings.DefaultCount;
        var changing = Content is { } contentId && view?.Contents.Any(c => c.Id == contentId && c.IsImmich) == true ? Content : null;
        var (outcome, placed) = await ImmichContents.AddAsync(Id, PostedVersion, chosen, count, Position - 1, changing);
        switch (outcome)
        {
            case ImmichAddOutcome.Done:
                Navigation.NavigateTo($"{Back}?content={placed}");
                break;
            case ImmichAddOutcome.Unreachable or ImmichAddOutcome.Lost or ImmichAddOutcome.Gone:
                dialogError = ImmichText[outcome.ToString()].Value;
                break;
            default:
                await AfterAsync(outcome == ImmichAddOutcome.NotFound ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed, "");
                break;
        }
    }

    /// <summary>
    /// The window of an « Album Immich » content (rules 109 to 113): « Retirer de la liste », « Enregistrer », or « Mettre à jour depuis Immich »,
    /// which keeps the settings first. A refused setting is told under its field and nothing is saved.
    /// </summary>
    private async Task SaveImmichAsync(ContentView content)
    {
        var act = Form("act");
        if (act == "remove")
        {
            var removed = await Editor.RemoveAsync(Id, content.Id, PostedVersion);
            if (removed == PlaylistOutcome.Done)
            {
                await ImmichContents.TidyAsync();
            }

            await AfterAsync(removed, "?done=Removed");
            return;
        }

        var read = ImmichForm.Read(Form, Many, content.Immich!);
        if (read.Errors.Count > 0)
        {
            contentErrors = read.Errors;
            postedImmich = read.Settings;
            return;
        }

        if (act != "update" && read.Settings.Asked == content.Immich!.Asked)
        {
            await AfterAsync(await ImmichContents.SaveAsync(Id, content.Id, PostedVersion, read.Settings), "?done=Saved");
            return;
        }

        var outcome = await ImmichContents.UpdateAsync(Id, content.Id, PostedVersion, read.Settings);
        switch (outcome)
        {
            case ImmichAddOutcome.Done:
                Navigation.NavigateTo($"{Back}?content={content.Id}");
                break;
            case ImmichAddOutcome.Unreachable or ImmichAddOutcome.Lost or ImmichAddOutcome.Gone or ImmichAddOutcome.TooLong:
                postedImmich = read.Settings;
                dialogError = ImmichText[outcome.ToString()].Value;
                break;
            default:
                await AfterAsync(outcome == ImmichAddOutcome.NotFound ? PlaylistOutcome.NotFound : PlaylistOutcome.Changed, "");
                break;
        }
    }
}
