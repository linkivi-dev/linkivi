using System.Text.Json.Nodes;
using Linkivi.Media.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>A page of « Mes modèles », as the composer offers it.</summary>
public sealed record TemplateView(Guid Id, string Name, CompositionDocument Doc);

/// <summary>
/// What the composer opens with (compositions.md, rules 1 sexies, 2 and 5): the composition and its version (none for a new one), the
/// name it takes, the list it was opened from and where « ← » goes, the lists that use it, the format proposed from the screens of
/// that list, the library and « Mes modèles ».
/// </summary>
public sealed record ComposerView(
    Guid? Id, uint Version, string Name, CompositionDocument? Doc, bool Portrait, Guid? PlaylistId, string Back, string BackLabel,
    IReadOnlyList<string> UsedIn, IReadOnlyList<MediaSummary> Media, IReadOnlyList<TemplateView> Templates);

/// <summary>Opens the composer and keeps pages as templates (compositions.md; ADR 0022).</summary>
internal sealed class CompositionService(
    PlaylistsDbContext db, CompositionLibrary compositions, PlaylistService playlists, PlaylistAccess access, IMediaLibrary library, TimeProvider clock)
{
    /// <summary>The most media the Médias tab lists; the search filters them.</summary>
    public const int LibraryCount = 300;

    /// <summary>
    /// The composer of a composition, or of a new one when <paramref name="id"/> is null, opened from <paramref name="playlistId"/>
    /// or from the Compositions page; null when the composition does not exist.
    /// </summary>
    public async Task<ComposerView?> OpenAsync(
        Guid? id, Guid? playlistId, Func<int, string> nameOf, string compositionsLabel, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var playlist = playlistId is { } from ? await playlists.FindAsync(from, cancellationToken).ConfigureAwait(false) : null;
        CompositionCard? card = null;
        if (id is { } known && (card = await compositions.FindAsync(known, cancellationToken).ConfigureAwait(false)) is null)
        {
            return null;
        }

        var name = card?.Name ?? nameOf(await db.Library.CountAsync(cancellationToken).ConfigureAwait(false) + 1);
        var portrait = playlist is not null && playlist.Screens.Count(s => s.IsPortrait) * 2 > playlist.Screens.Count;
        var media = (await library.ListAsync(null, LibraryCount, MediaType.Image, cancellationToken).ConfigureAwait(false))
            .Concat(await library.ListAsync(null, LibraryCount, MediaType.Video, cancellationToken).ConfigureAwait(false))
            .ToList();
        return new ComposerView(
            card?.Id, card?.Version ?? 0, name, card?.Doc, portrait, playlist?.Id,
            playlist is null ? "/compositions" : $"/playlists/{playlist.Id}", playlist?.Name ?? compositionsLabel,
            card?.Lists.Select(l => l.Name).ToList() ?? [], media, await TemplatesAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>« Enregistrer comme modèle… » (rule 21): the page joins « Mes modèles » of the company.</summary>
    public async Task<(PlaylistOutcome Outcome, TemplateView? Template)> SaveTemplateAsync(string? name, JsonNode? page, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (CompositionLibrary.Name(name) is not { } trimmed)
        {
            return (PlaylistOutcome.NameMissing, null);
        }

        if (await compositions.CleanAsync(page, cancellationToken).ConfigureAwait(false) is not { } doc)
        {
            return (PlaylistOutcome.NothingChosen, null);
        }

        var template = new CompositionTemplate
        {
            Id = Guid.CreateVersion7(),
            Name = trimmed,
            Document = Applications.Write(doc),
            CreatedAt = clock.GetUtcNow(),
            CreatedBy = access.AccountId,
        };
        db.Templates.Add(template);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (PlaylistOutcome.Done, new TemplateView(template.Id, template.Name, doc));
    }

    private async Task<IReadOnlyList<TemplateView>> TemplatesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Templates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(t => new TemplateView(t.Id, t.Name, Applications.ReadDocument(t.Document))).ToList();
    }
}
