using Linkivi.Google.Contracts;
using Linkivi.Playlists.Contracts;

namespace Linkivi.Screens.Player;

/// <summary>The values of a table a screen shows (applications.md, rule 128; ADR 0044): only for a Google Sheets content of its published playlists.</summary>
internal sealed class PlayerTableService(IGoogleSheets sheets, PlayerService player)
{
    public static string Url(string key) => $"{PlayerEndpoints.Prefix}/tables/{key}";

    public static string KeyOf(TableShow table) => IGoogleSheets.KeyOf(table.FileId, table.Tab, table.Range);

    /// <summary>The latest values, those read before when Google gives no newer ones; null when they were never read.</summary>
    public async Task<PlayerTable?> ReadAsync(Screen screen, string key, CancellationToken cancellationToken = default) =>
        await player.TableOfAsync(screen, key, cancellationToken).ConfigureAwait(false) is { } shown
        && await sheets.ReadAsync(shown.FileId, shown.Tab, shown.Range, cancellationToken: cancellationToken).ConfigureAwait(false) is { ReadAt: { } at } table
            ? new PlayerTable(at, table.Rows.Select(r => (IReadOnlyList<PlayerCell>)r.Select(c => new PlayerCell(c.Text, c.Back, c.Ink, c.Bold, c.Align)).ToList()).ToList())
            : null;
}
