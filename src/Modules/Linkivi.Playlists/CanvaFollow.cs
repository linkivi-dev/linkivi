using Linkivi.Canva.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// « Mise à jour automatique » (applications.md, rule 101; ADR 0037): the contents whose design changed in Canva since their pages were made
/// are exported again, one export per design and per « Image fixe » / « Animé », joined to them by <see cref="CanvaJoin"/> like « Mettre à jour
/// depuis Canva »; their lists then wait for « Publier ». A content already updating, or whose update failed for another reason than Canva
/// not answering, is left alone: its window tells why.
/// </summary>
internal sealed class CanvaFollow(PlaylistsDbContext db, ICanvaDesigns designs) : ICanvaFollower
{
    public async Task FollowAsync(CancellationToken cancellationToken = default)
    {
        var contents = (await db.Items.Where(i => i.Application == Applications.Canva).ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(i => (Item: i, Settings: Applications.ReadCanva(i.Application, i.Settings)!))
            .Where(x => x.Settings is { ExportedAt: not null, DesignUpdatedAt: not null } && x.Settings.DesignId.Length > 0)
            .ToList();
        if (contents.Count == 0)
        {
            return;
        }

        var updates = await designs.FindExportsAsync(contents.Select(x => x.Settings.UpdateId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        var free = contents.Where(x => x.Settings.UpdateId is not { } update || !updates.TryGetValue(update, out var export)
            || export is { State: CanvaExportState.Failed, Problem: CanvaExportProblem.Down }).ToList();
        var checks = await designs.CheckAsync(free.Select(x => x.Settings.DesignId), cancellationToken).ConfigureAwait(false);
        if (checks.Reach != CanvaReach.Ready)
        {
            return;
        }

        var changed = free.Where(x => checks.Designs.TryGetValue(x.Settings.DesignId, out var check)
            && check is { Gone: false, UpdatedAt: { } updated } && updated > x.Settings.DesignUpdatedAt);
        foreach (var group in changed.GroupBy(x => (x.Settings.DesignId, x.Settings.AnimatedShown)).ToList())
        {
            if (!await UpdateAsync(group.Key.DesignId, group.Key.AnimatedShown, group.ToList(), cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    /// <summary>One export for these contents; false when Canva does not answer, so the others wait for the next time.</summary>
    private async Task<bool> UpdateAsync(string designId, bool animated, List<(PlaylistItem Item, CanvaSettings Settings)> contents, CancellationToken cancellationToken)
    {
        var start = await designs.ExportAsync(designId, animated, cancellationToken).ConfigureAwait(false);
        if (start.Reach != CanvaReach.Ready)
        {
            return false;
        }

        if (start.Design is null)
        {
            return true;
        }

        foreach (var (item, settings) in contents)
        {
            item.Settings = Applications.Write(settings with { UpdateId = start.ExportId, AutoExportId = start.ExportId });
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await designs.StartAsync(start.ExportId, keep: true, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
