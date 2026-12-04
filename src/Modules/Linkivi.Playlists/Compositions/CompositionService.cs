using System.Text.Json.Nodes;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>A page of « Mes modèles », as the composer offers it.</summary>
public sealed record TemplateView(Guid Id, string Name, CompositionDocument Doc);

/// <summary>
/// What the composer opens with (compositions.md, rules 1, 2 and 5): the playlist and its version, the composition (null for a new
/// one), the name it takes, the format proposed from the screens, the library and « Mes modèles ».
/// </summary>
public sealed record ComposerView(
    Guid PlaylistId, string PlaylistName, uint Version, Guid? ContentId, string Name, CompositionDocument? Doc, bool Portrait,
    IReadOnlyList<MediaSummary> Media, IReadOnlyList<TemplateView> Templates);

/// <summary>The outcome of a save, with the content (created by the first save of a new composition) and the new version of the playlist.</summary>
internal sealed record CompositionSaved(PlaylistOutcome Outcome, Guid? ContentId = null, uint Version = 0);

/// <summary>Opens, saves and keeps as templates the compositions of a playlist (compositions.md; ADR 0022).</summary>
internal sealed class CompositionService(
    PlaylistsDbContext db, PlaylistChanges changes, PlaylistService playlists, PlaylistAccess access, IMediaLibrary library,
    IOrganizationDirectory organizations, TimeProvider clock)
{
    /// <summary>The most media the Médias tab lists; the search filters them.</summary>
    public const int LibraryCount = 300;

    /// <summary>The composer of a composition, or of a new one when <paramref name="contentId"/> is null; null when there is nothing to open.</summary>
    public async Task<ComposerView?> OpenAsync(Guid playlistId, Guid? contentId, Func<int, string> nameOf, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await playlists.FindAsync(playlistId, cancellationToken).ConfigureAwait(false) is not { } view)
        {
            return null;
        }

        CompositionSettings? settings = null;
        if (contentId is { } id)
        {
            var item = await db.Items.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id && i.PlaylistId == playlistId, cancellationToken).ConfigureAwait(false);
            settings = item is null ? null : Applications.ReadComposition(item.Application, item.Settings);
            if (settings is null)
            {
                return null;
            }
        }

        var count = view.Contents.Count(c => c.Application == Applications.Composition);
        var portrait = view.Screens.Count(s => s.IsPortrait) * 2 > view.Screens.Count;
        var media = (await library.ListAsync(null, LibraryCount, MediaType.Image, cancellationToken).ConfigureAwait(false))
            .Concat(await library.ListAsync(null, LibraryCount, MediaType.Video, cancellationToken).ConfigureAwait(false))
            .ToList();
        return new ComposerView(
            playlistId, view.Name, view.Version, contentId, settings?.Name ?? nameOf(count + 1), settings?.Doc, portrait, media,
            await TemplatesAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Saves the page, cleaned (rule 25), and the name; the first save of a new composition adds it at <paramref name="position"/>
    /// (from 0; the end when null) with the company's default duration. Refused when the playlist changed since (rule 20).
    /// </summary>
    public async Task<CompositionSaved> SaveAsync(
        Guid playlistId, Guid? contentId, uint version, string? name, JsonNode? page, int? position, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0 || trimmed.Length > CompositionTypes.NameMaxLength)
        {
            return new(PlaylistOutcome.NameMissing);
        }

        if (await CleanAsync(page, cancellationToken).ConfigureAwait(false) is not { } doc)
        {
            return new(PlaylistOutcome.NothingChosen);
        }

        if (contentId is null
            && await db.DisabledApplications.AnyAsync(d => d.Application == Applications.Composition, cancellationToken).ConfigureAwait(false))
        {
            return new(PlaylistOutcome.NotFound);
        }

        var seconds = (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10;
        var saved = contentId;
        var outcome = await changes.ApplyAsync(playlistId, version, (playlist, items) =>
        {
            var settings = Applications.Write(new CompositionSettings { Name = trimmed, Doc = doc });
            if (contentId is null)
            {
                var item = new PlaylistItem
                {
                    Id = Guid.CreateVersion7(),
                    PlaylistId = playlist.Id,
                    Application = Applications.Composition,
                    DurationSeconds = Math.Clamp(seconds, Applications.MinSeconds, Applications.MaxSeconds),
                    Settings = settings,
                };
                db.Items.Add(item);
                items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
                saved = item.Id;
                return Task.FromResult(PlaylistOutcome.Done);
            }

            if (items.Find(i => i.Id == contentId) is not { Application: Applications.Composition } found)
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            found.Settings = settings;
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (outcome != PlaylistOutcome.Done)
        {
            return new(outcome);
        }

        var now = await db.Playlists.AsNoTracking().Where(p => p.Id == playlistId).Select(p => p.Version).SingleAsync(cancellationToken).ConfigureAwait(false);
        return new(PlaylistOutcome.Done, saved, now);
    }

    /// <summary>« Enregistrer comme modèle… » (rule 21): the page joins « Mes modèles » of the company.</summary>
    public async Task<(PlaylistOutcome Outcome, TemplateView? Template)> SaveTemplateAsync(string? name, JsonNode? page, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0 || trimmed.Length > CompositionTypes.NameMaxLength)
        {
            return (PlaylistOutcome.NameMissing, null);
        }

        if (await CleanAsync(page, cancellationToken).ConfigureAwait(false) is not { } doc)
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

    /// <summary>The page kept by the server (rule 25), or null when it cannot be read.</summary>
    public async Task<CompositionDocument?> CleanAsync(JsonNode? page, CancellationToken cancellationToken = default)
    {
        var named = CompositionCleaner.MediaNamed(page);
        var found = await library.FindAsync(named, cancellationToken).ConfigureAwait(false);
        return CompositionCleaner.Clean(page, found.Values.Where(m => m.Ready).ToDictionary(m => m.Id, m => m.Type));
    }

    private async Task<IReadOnlyList<TemplateView>> TemplatesAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Templates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(t => new TemplateView(t.Id, t.Name, Applications.ReadDocument(t.Document))).ToList();
    }
}
