using System.Text.Json.Nodes;
using Linkivi.Media.Contracts;
using Linkivi.Organizations.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists.Compositions;

/// <summary>A list that uses a composition.</summary>
public sealed record PlaylistRef(Guid Id, string Name);

/// <summary>A composition of the library (compositions.md, rule 1 bis): its page, its last change and the lists that use it.</summary>
public sealed record CompositionCard(Guid Id, string Name, CompositionDocument Doc, uint Version, DateTimeOffset UpdatedAt, IReadOnlyList<PlaylistRef> Lists)
{
    public bool IsPortrait => Doc.H > Doc.W;

    /// <summary>The scenes whose fixed part shows it, by name: it cannot be deleted meanwhile (scenes.md, rule 7 bis).</summary>
    public IReadOnlyList<string> Scenes { get; init; } = [];
}

/// <summary>The outcome of a save, with the composition (created by the first save of a new one) and its new version.</summary>
internal sealed record CompositionSaved(PlaylistOutcome Outcome, Guid? Id = null, uint Version = 0);

/// <summary>
/// The compositions of the company, outside the lists (compositions.md, rules 1 to 1 septies; ADR 0022, amendment): list, save,
/// duplicate, delete, add to a list. Changing a page raises the draft of every list that uses it.
/// </summary>
internal sealed class CompositionLibrary(
    PlaylistsDbContext db, CompositionUses uses, PlaylistChanges changes, PlaylistAccess access, IMediaLibrary library, IOrganizationDirectory organizations, TimeProvider clock,
    IEnumerable<Linkivi.Playlists.Contracts.ICompositionUsage> usages, IPlanLimits plans)
{
    public async Task<IReadOnlyList<CompositionCard>> ListAsync(CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var rows = await db.Library.AsNoTracking().OrderByDescending(c => c.UpdatedAt).ToListAsync(cancellationToken).ConfigureAwait(false);
        var used = await UsesAsync(cancellationToken).ConfigureAwait(false);
        return rows.Select(c => Card(c, used)).ToList();
    }

    public async Task<CompositionCard?> FindAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandView();
        var row = await db.Library.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false);
        return row is null ? null : Card(row, await UsesAsync(cancellationToken).ConfigureAwait(false)) with { Scenes = await ScenesAsync(id, cancellationToken).ConfigureAwait(false) };
    }

    /// <summary>Every composition used by a list, with the lists, by name.</summary>
    public Task<Dictionary<Guid, List<PlaylistRef>>> UsesAsync(CancellationToken cancellationToken = default) => uses.ListAsync(cancellationToken);

    /// <summary>
    /// Saves the page, cleaned (rule 25), and the name; refused when it changed since <paramref name="version"/> (rule 20). The first
    /// save of a new one opened from a list adds it there at <paramref name="at"/> (rule 1 quinquies).
    /// </summary>
    public async Task<CompositionSaved> SaveAsync(
        Guid? id, uint version, string? name, JsonNode? page, Guid? playlistId, int? at, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (Name(name) is not { } trimmed)
        {
            return new(PlaylistOutcome.NameMissing);
        }

        if (await CleanAsync(page, cancellationToken).ConfigureAwait(false) is not { } doc)
        {
            return new(PlaylistOutcome.NothingChosen);
        }

        var document = Applications.Write(doc);
        var now = clock.GetUtcNow();
        if (id is null)
        {
            if (await FullAsync(cancellationToken).ConfigureAwait(false))
            {
                return new(PlaylistOutcome.PlanLimit);
            }

            var created = new SavedComposition { Id = Guid.CreateVersion7(), Name = trimmed, Document = document, CreatedAt = now, CreatedBy = access.AccountId, UpdatedAt = now };
            db.Library.Add(created);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (playlistId is { } list)
            {
                await AddToPlaylistAsync(created.Id, list, at, cancellationToken).ConfigureAwait(false);
            }

            return new(PlaylistOutcome.Done, created.Id, created.Version);
        }

        if (await db.Library.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return new(PlaylistOutcome.NotFound);
        }

        if (found.Version != version)
        {
            return new(PlaylistOutcome.Changed);
        }

        var touches = found.Document != document;
        found.Name = trimmed;
        found.Document = document;
        found.UpdatedAt = now;
        if (touches)
        {
            await uses.TouchAsync([found.Id], cancellationToken).ConfigureAwait(false);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new(PlaylistOutcome.Changed);
        }

        return new(PlaylistOutcome.Done, found.Id, found.Version);
    }

    /// <summary>The company has as many compositions as its offer allows (facturation.md, rule 2).</summary>
    public async Task<bool> FullAsync(CancellationToken cancellationToken = default)
    {
        var limits = await plans.CurrentAsync(cancellationToken).ConfigureAwait(false);
        return limits.Compositions is not null && PlanLimits.Full(limits.Compositions, await db.Library.CountAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>« Dupliquer » (rule 1 ter): « Copie de … », in no list.</summary>
    public async Task<(PlaylistOutcome Outcome, Guid? Id)> DuplicateAsync(Guid id, Func<string, string> copyOf, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (await db.Library.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return (PlaylistOutcome.NotFound, null);
        }

        if (await FullAsync(cancellationToken).ConfigureAwait(false))
        {
            return (PlaylistOutcome.PlanLimit, null);
        }

        var now = clock.GetUtcNow();
        var copy = copyOf(found.Name);
        var name = copy.Length > CompositionTypes.NameMaxLength ? copy[..CompositionTypes.NameMaxLength] : copy;
        var created = new SavedComposition { Id = Guid.CreateVersion7(), Name = name, Document = found.Document, CreatedAt = now, CreatedBy = access.AccountId, UpdatedAt = now };
        db.Library.Add(created);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (PlaylistOutcome.Done, created.Id);
    }

    /// <summary>The scenes whose fixed part shows the composition, by name.</summary>
    public async Task<IReadOnlyList<string>> ScenesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var names = new List<string>();
        foreach (var usage in usages)
        {
            names.AddRange(await usage.ScenesAsync(id, cancellationToken).ConfigureAwait(false));
        }

        return names;
    }

    /// <summary>« Supprimer » (rule 1 quater): taken out of the lists that use it, which wait for « Publier »; refused while a fixed part of a scene shows it.</summary>
    public async Task<PlaylistOutcome> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if ((await ScenesAsync(id, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return PlaylistOutcome.InUse;
        }

        if (await db.Library.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false) is not { } found)
        {
            return PlaylistOutcome.NotFound;
        }

        var items = await db.Items.Where(i => i.Application == Applications.Composition).ToListAsync(cancellationToken).ConfigureAwait(false);
        var gone = items.Where(i => Applications.CompositionOf(i.Application, i.Settings) == id).ToList();
        var lists = gone.Select(i => i.PlaylistId).Distinct().ToList();
        db.Items.RemoveRange(gone);
        foreach (var playlist in await db.Playlists.Where(p => lists.Contains(p.Id)).ToListAsync(cancellationToken).ConfigureAwait(false))
        {
            var kept = await db.Items.Where(i => i.PlaylistId == playlist.Id).OrderBy(i => i.Position).ToListAsync(cancellationToken).ConfigureAwait(false);
            kept = kept.Except(gone).ToList();
            for (var position = 0; position < kept.Count; position++)
            {
                kept[position].Position = position;
            }

            playlist.DraftRevision++;
            playlist.UpdatedAt = clock.GetUtcNow();
            await changes.KeepMediaLinksAsync(playlist, kept, cancellationToken).ConfigureAwait(false);
        }

        db.Library.Remove(found);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PlaylistOutcome.Done;
    }

    /// <summary>The composition joins a list at <paramref name="at"/> (from 0; the end when null), with the company's default duration.</summary>
    public async Task<PlaylistOutcome> AddToPlaylistAsync(Guid id, Guid playlistId, int? at, CancellationToken cancellationToken = default)
    {
        access.DemandEdit();
        if (!await db.Library.AnyAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false)
            || await db.DisabledApplications.AnyAsync(d => d.Application == Applications.Composition, cancellationToken).ConfigureAwait(false))
        {
            return PlaylistOutcome.NotFound;
        }

        var version = await db.Playlists.AsNoTracking().Where(p => p.Id == playlistId).Select(p => (uint?)p.Version).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (version is null)
        {
            return PlaylistOutcome.NotFound;
        }

        var seconds = Math.Clamp(
            (await organizations.CurrentAsync(cancellationToken).ConfigureAwait(false))?.DefaultContentSeconds ?? 10, Applications.MinSeconds, Applications.MaxSeconds);
        return await changes.ApplyAsync(playlistId, version.Value, (playlist, items) =>
        {
            var item = new PlaylistItem
            {
                Id = Guid.CreateVersion7(),
                PlaylistId = playlist.Id,
                Application = Applications.Composition,
                DurationSeconds = seconds,
                Settings = Applications.Write(new CompositionSettings { CompositionId = id }),
            };
            db.Items.Add(item);
            items.Insert(Math.Clamp(at ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The page kept by the server (rule 25), or null when it cannot be read.</summary>
    public async Task<CompositionDocument?> CleanAsync(JsonNode? page, CancellationToken cancellationToken = default)
    {
        var named = CompositionCleaner.MediaNamed(page);
        var found = await library.FindAsync(named, cancellationToken).ConfigureAwait(false);
        return CompositionCleaner.Clean(page, found.Values.Where(m => m.Ready).ToDictionary(m => m.Id, m => m.Type));
    }

    public static string? Name(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        return trimmed.Length is 0 or > CompositionTypes.NameMaxLength ? null : trimmed;
    }

    private static CompositionCard Card(SavedComposition row, Dictionary<Guid, List<PlaylistRef>> uses) =>
        new(row.Id, row.Name, Applications.ReadDocument(row.Document), row.Version, row.UpdatedAt, uses.GetValueOrDefault(row.Id) ?? []);
}
