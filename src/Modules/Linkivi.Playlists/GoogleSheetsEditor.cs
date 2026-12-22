using Linkivi.Google.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Playlists;

/// <summary>
/// The Google Sheets contents of a playlist's draft (applications.md, rule 128; ADR 0044): a file added shows its first tab until its window
/// says otherwise. Google not answering refuses nothing: the values come once it answers.
/// </summary>
internal sealed class GoogleSheetsEditor(PlaylistsDbContext db, ApplicationSettings applications, PlaylistChanges changes, IGoogleSheets sheets)
{
    /// <summary>
    /// A spreadsheet joins the list, or takes the place of the one of <paramref name="contentId"/>, whose look, pace and period stay; also
    /// gives the content.
    /// </summary>
    public async Task<(GoogleAddOutcome Outcome, Guid ContentId)> AddAsync(
        Guid id, uint version, string fileId, int? position = null, Guid? contentId = null, CancellationToken cancellationToken = default)
    {
        if (!await applications.IsOnAsync(Applications.GoogleSheets, cancellationToken).ConfigureAwait(false))
        {
            return (GoogleAddOutcome.NotFound, Guid.Empty);
        }

        if (await sheets.FindAsync(fileId, cancellationToken).ConfigureAwait(false) is not { } file)
        {
            return (GoogleAddOutcome.Gone, Guid.Empty);
        }

        if (file.Tabs is not [var tab, ..])
        {
            return (GoogleAddOutcome.NoTab, Guid.Empty);
        }

        GoogleSheetsSettings Of(GoogleSheetsSettings settings) => settings with { FileId = file.Id, Title = file.Name, Tab = tab.Id, TabName = tab.Name, Range = null };
        var filled = await FilledAsync(Of(new GoogleSheetsSettings()), cancellationToken).ConfigureAwait(false);
        var tooLong = false;
        var added = contentId ?? Guid.CreateVersion7();
        var outcome = await changes.ApplyAsync(id, version, (playlist, items) =>
        {
            if (contentId is not null)
            {
                if (Find(items, contentId.Value) is not var (kept, settings))
                {
                    return Task.FromResult(PlaylistOutcome.NotFound);
                }

                var changed = Of(settings) with { Filled = filled ?? 0 };
                if (changed.TotalSeconds > Applications.MaxSeconds)
                {
                    tooLong = true;
                    return Task.FromResult(PlaylistOutcome.NotFound);
                }

                Keep(kept, changed);
                return Task.FromResult(PlaylistOutcome.Done);
            }

            var item = new PlaylistItem { Id = added, PlaylistId = playlist.Id, Application = Applications.GoogleSheets, Settings = "" };
            Keep(item, Of(new GoogleSheetsSettings()) with { Filled = filled ?? 0 });
            db.Items.Add(item);
            items.Insert(Math.Clamp(position ?? items.Count, 0, items.Count), item);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        return (outcome switch { _ when tooLong => GoogleAddOutcome.TooLong, PlaylistOutcome.Done => GoogleAddOutcome.Done, PlaylistOutcome.NotFound => GoogleAddOutcome.NotFound, _ => GoogleAddOutcome.Changed }, added);
    }

    public Task<PlaylistOutcome> SaveAsync(Guid id, Guid contentId, uint version, GoogleSheetsSettings settings, CancellationToken cancellationToken = default) =>
        changes.ApplyAsync(id, version, (_, items) =>
        {
            if (Find(items, contentId) is not var (item, _))
            {
                return Task.FromResult(PlaylistOutcome.NotFound);
            }

            Keep(item, settings);
            return Task.FromResult(PlaylistOutcome.Done);
        }, cancellationToken: cancellationToken);

    /// <summary>How many rows are filled in now, titles included; null when Google never gave them.</summary>
    public async Task<int?> FilledAsync(GoogleSheetsSettings settings, CancellationToken cancellationToken = default) =>
        await sheets.ReadAsync(settings.FileId, settings.Tab, settings.Range, recent: true, cancellationToken).ConfigureAwait(false) is { ReadAt: not null } table
            ? table.Rows.Count
            : null;

    /// <summary>In how many lists each spreadsheet is, for the window that chooses one.</summary>
    public async Task<IReadOnlyDictionary<string, int>> UsesAsync(CancellationToken cancellationToken = default) =>
        (await db.Items.AsNoTracking().Where(i => i.Application == Applications.GoogleSheets).Select(i => new { i.PlaylistId, i.Application, i.Settings })
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .GroupBy(i => Applications.ReadGoogleSheets(i.Application, i.Settings)!.FileId)
            .ToDictionary(g => g.Key, g => g.Select(i => i.PlaylistId).Distinct().Count());

    private static (PlaylistItem Item, GoogleSheetsSettings Settings)? Find(List<PlaylistItem> items, Guid contentId) =>
        items.Find(i => i.Id == contentId) is { } item && Applications.ReadGoogleSheets(item.Application, item.Settings) is { } settings ? (item, settings) : null;

    private static void Keep(PlaylistItem item, GoogleSheetsSettings settings)
    {
        item.Settings = Applications.Write(settings);
        item.DurationSeconds = settings.TotalSeconds;
    }
}
