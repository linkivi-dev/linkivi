using System.Collections.Concurrent;
using System.Text.Json;
using Linkivi.Google.Contracts;
using Linkivi.Modularity;
using Linkivi.Playlists.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Linkivi.Google;

/// <summary>One reading at a time per table, so that ten screens that ask together make one call to Google.</summary>
internal sealed class GoogleSheetLocks
{
    private readonly ConcurrentDictionary<(Guid, string), SemaphoreSlim> locks = new();

    public SemaphoreSlim Of(Guid organization, string key) => locks.GetOrAdd((organization, key), _ => new SemaphoreSlim(1, 1));
}

/// <summary>
/// The tables of the spreadsheets (applications.md, rule 128; ADR 0044): read when a screen or a window asks for them, at most every 10 minutes
/// for the screens, and kept in the database: the last values stay when Google gives no newer ones.
/// </summary>
internal sealed class GoogleSheetReader(
    GoogleDbContext db, GoogleSession session, IGoogleFileSource source, GoogleSheetLocks locks, IInstalledApplications applications,
    ICurrentOrganization organization, TimeProvider clock) : IGoogleSheets
{
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    /// <summary>What a window accepts: a value just changed in Google shows when the window is opened again.</summary>
    public static readonly TimeSpan Recent = TimeSpan.FromMinutes(1);

    /// <summary>A table nobody asked for since this long is forgotten: a range tried in a window, a content removed.</summary>
    private static readonly TimeSpan Forgotten = TimeSpan.FromDays(30);

    private static readonly CellLimit Limit = new(IGoogleSheets.MaxRows, IGoogleSheets.MaxColumns);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault,
    };

    public async Task<SheetTable?> ReadAsync(string fileId, int tab, string? range, bool recent = false, CancellationToken cancellationToken = default)
    {
        if (organization.OrganizationId is not { } current
            || await db.Files.SingleOrDefaultAsync(f => f.FileId == fileId && f.Kind == GoogleFileKind.Sheets, cancellationToken).ConfigureAwait(false) is not { } file)
        {
            return null;
        }

        var key = IGoogleSheets.KeyOf(fileId, tab, range);
        var gate = locks.Of(current, key);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var table = await db.Tables.SingleOrDefaultAsync(t => t.Key == key, cancellationToken).ConfigureAwait(false);
            if (table is not null && clock.GetUtcNow() - table.AttemptedAt < (recent ? Recent : Fresh))
            {
                return View(table);
            }

            if (!await applications.IsOnAsync(IInstalledApplications.GoogleSheets, cancellationToken).ConfigureAwait(false))
            {
                return table is null ? null : View(table);
            }

            if (table is null)
            {
                if (!file.TabIds.Contains(tab))
                {
                    return null;
                }

                table = new ReadTable { Key = key, FileId = fileId };
                db.Tables.Add(table);
            }

            await AskAsync(file, table, tab, range is null ? null : CellRange.Parse(range), cancellationToken).ConfigureAwait(false);
            table.AttemptedAt = clock.GetUtcNow();
            try
            {
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Forgotten by another reading meanwhile: these values show, the next reading keeps them.
                return View(table);
            }

            // Values Google no longer gives are the last ones there are: they stay.
            var old = clock.GetUtcNow() - Forgotten;
            await db.Tables.Where(t => t.AttemptedAt < old && t.Problem == SheetProblem.None && t.AttemptedAt > DateTimeOffset.UnixEpoch).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            return View(table);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<IReadOnlyDictionary<string, SheetProblem>> ProblemsAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        var wanted = keys.Distinct().ToList();
        return wanted.Count == 0
            ? new Dictionary<string, SheetProblem>()
            : await db.Tables.AsNoTracking().Where(t => wanted.Contains(t.Key) && t.Problem != SheetProblem.None)
                .ToDictionaryAsync(t => t.Key, t => t.Problem, cancellationToken).ConfigureAwait(false);
    }

    public async Task<GoogleFile?> FindAsync(string fileId, CancellationToken cancellationToken = default) =>
        (await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.FileId == fileId && f.Kind == GoogleFileKind.Sheets, cancellationToken).ConfigureAwait(false))?.View();

    /// <summary>Asks Google for the cells: one more try with a new access token when Google refuses the one kept.</summary>
    private async Task AskAsync(ChosenFile file, ReadTable table, int tab, CellRange? range, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (reach, access) = await session.AccessAsync(cancellationToken).ConfigureAwait(false);
            if (access is null)
            {
                table.Problem = reach == GoogleReach.Down ? SheetProblem.Down : SheetProblem.Account;
                return;
            }

            try
            {
                if (await source.CellsAsync(access, table.FileId, tab, range, Limit, cancellationToken).ConfigureAwait(false) is not { } cells)
                {
                    (file.Gone, table.Problem) = (true, SheetProblem.Gone);
                    return;
                }

                file.Gone = false;
                file.Take(cells.Tabs);
                if (cells.GoneTab)
                {
                    table.Problem = SheetProblem.TabGone;
                }
                else
                {
                    (table.Cells, table.ReadAt, table.Problem) = (JsonSerializer.Serialize(Trim(cells.Rows), Json), clock.GetUtcNow(), SheetProblem.None);
                }

                return;
            }
            catch (GoogleAccessException) when (attempt == 1)
            {
                await session.ForgetAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or GoogleAccessException or JsonException && !cancellationToken.IsCancellationRequested)
            {
                table.Problem = SheetProblem.Down;
                return;
            }
        }
    }

    /// <summary>Without the empty rows and columns around the cells filled in, every row as long as the others.</summary>
    internal static List<List<GoogleCell>> Trim(IReadOnlyList<IReadOnlyList<GoogleCell>> rows)
    {
        static bool Filled(GoogleCell cell) => cell.Text.Length > 0;
        var used = rows.Select((cells, row) => (cells, row)).Where(r => r.cells.Any(Filled)).ToList();
        if (used.Count == 0)
        {
            return [];
        }

        var left = used.Min(r => r.cells.TakeWhile(c => !Filled(c)).Count());
        var right = used.Max(r => r.cells.Count - r.cells.Reverse().TakeWhile(c => !Filled(c)).Count());
        return rows.Skip(used[0].row).Take(used[^1].row - used[0].row + 1)
            .Select(cells => Enumerable.Range(left, right - left).Select(c => c < cells.Count ? cells[c] : new GoogleCell("")).ToList()).ToList();
    }

    private static SheetTable View(ReadTable table) =>
        new(JsonSerializer.Deserialize<List<List<GoogleCell>>>(table.Cells, Json) ?? [], table.ReadAt, table.Problem);
}
