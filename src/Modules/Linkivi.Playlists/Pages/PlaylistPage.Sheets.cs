using Linkivi.Google.Contracts;
using Microsoft.AspNetCore.Components;

namespace Linkivi.Playlists.Pages;

/// <summary>What the window of a Google Sheets content shows: the settings, the file and its table as Google last gave them.</summary>
public sealed record SheetWindow(GoogleSheetsSettings Settings, GoogleFile? File, SheetTable? Table);

/// <summary>The Google Sheets contents of the list (applications.md, rule 128; ADR 0044).</summary>
public partial class PlaylistPage
{
    /// <summary>The tables of the list whose values are not read any more, by key.</summary>
    private IReadOnlyDictionary<string, SheetProblem> sheetProblems = new Dictionary<string, SheetProblem>();

    /// <summary>The window open, with the settings saved or those posted when one was refused.</summary>
    private SheetWindow? sheet;

    [Inject]
    private IGoogleSheets GoogleTables { get; set; } = null!;

    [Inject]
    private GoogleSheetsEditor SheetContents { get; set; } = null!;

    private async Task ReadSheetsAsync()
    {
        var sheets = view?.Contents.Select(c => c.GoogleSheets).OfType<GoogleSheetsSettings>().ToList() ?? [];
        if (sheets.Count == 0)
        {
            return;
        }

        if (Opened?.GoogleSheets is { } open)
        {
            // The table first: reading it also brings the tabs of the file up to date.
            var table = await GoogleTables.ReadAsync(open.FileId, open.Tab, open.Range, recent: true);
            sheet = new SheetWindow(open, await GoogleTables.FindAsync(open.FileId), table);
        }

        sheetProblems = await GoogleTables.ProblemsAsync(sheets.Select(s => s.Key));
        await ReadZoneAsync();
    }

    /// <summary>« Ajouter à la liste » opens the window of the content, to choose its tab; « Utiliser cette feuille » too, for another file.</summary>
    private async Task AddSheetAsync(string fileId)
    {
        var changing = Content is { } contentId && view?.Contents.Any(c => c.Id == contentId && c.IsGoogleSheets) == true ? Content : null;
        var (outcome, added) = await SheetContents.AddAsync(Id, PostedVersion, fileId, Position - 1, changing);
        await AfterGoogleAsync(outcome, $"?content={added}", "", GoogleFileKind.Sheets);
    }

    /// <summary>« Retirer de la liste » or « Enregistrer »: a refused setting is told under its field and nothing is saved.</summary>
    private async Task SaveSheetAsync(ContentView content)
    {
        if (!Access.CanEdit)
        {
            return;
        }

        if (Form("act") == "remove")
        {
            await AfterAsync(await Editor.RemoveAsync(Id, content.Id, PostedVersion), "?done=Removed");
            return;
        }

        var saved = content.GoogleSheets!;
        var read = GoogleSheetsForm.Read(Form, saved, sheet?.File?.Tabs ?? []);
        var errors = read.Errors.ToDictionary();
        var settings = read.Settings;
        if (!errors.ContainsKey("Range"))
        {
            settings = settings with { Filled = await SheetContents.FilledAsync(settings) ?? (settings.Key == saved.Key ? saved.Filled : 0) };
            if (settings.TotalSeconds > Applications.MaxSeconds)
            {
                errors["Total"] = ContentError.TableTooLong;
            }
        }

        if (errors.Count > 0)
        {
            contentErrors = errors;
            var table = errors.ContainsKey("Range") ? sheet!.Table : await GoogleTables.ReadAsync(settings.FileId, settings.Tab, settings.Range, recent: true);
            sheet = sheet! with { Settings = settings, Table = table };
            return;
        }

        await AfterAsync(await SheetContents.SaveAsync(Id, content.Id, PostedVersion, settings), "?done=Saved");
    }
}
