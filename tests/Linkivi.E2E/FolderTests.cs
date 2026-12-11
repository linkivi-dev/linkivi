using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Folders of Médias (interface.md, parcours P3 à P5): drag to make one, put in, take out, search everywhere, delete and undo.</summary>
[Trait("Category", "E2E")]
public class FolderTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P3_an_editor_drags_a_media_on_another_names_the_folder_and_puts_a_third_in_it()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Neige.jpg", SKColors.SteelBlue), ("Sapin.jpg", SKColors.SeaGreen), ("Façade.jpg", SKColors.DarkOrange), ("Logo.jpg", SKColors.Navy));
        await page.GotoAsync("/media");

        await DragAsync(page, Card(page, "Neige"), Card(page, "Sapin"), dwell: true);
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Dossier « Nouveau dossier » créé avec 2 médias.");
        var name = page.GetByLabel("Nom du dossier");
        await Assertions.Expect(name).ToBeFocusedAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-medias-nommer");
        await name.FillAsync("Campagne hiver");
        await name.PressAsync("Enter");
        var folder = page.Locator(".folder-card", new() { HasText = "Campagne hiver" });
        await Assertions.Expect(folder).ToContainTextAsync("2 médias");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(2);

        await DragAsync(page, Card(page, "Façade"), folder, dwell: false);
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Last).ToContainTextAsync("Rangé dans « Campagne hiver » : 1 média.");
        await Assertions.Expect(folder).ToContainTextAsync("3 médias");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".folder-heading")).ToHaveTextAsync(["Dossiers 1", "Médias hors dossier 1"]);
        await RunningLinkivi.CaptureAsync(page, "dossiers-medias");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "dossiers-medias-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le dossier « Campagne hiver »" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Campagne hiver");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(3);
        await DragAsync(page, Card(page, "Façade"), page.Locator(".folder-root"), dwell: false);
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(2);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("folder="));

        await page.GotoAsync("/media?q=e");
        await Assertions.Expect(page.Locator(".folder-card")).ToHaveCountAsync(0);
        await Assertions.Expect(Card(page, "Neige").Locator(".folder-where")).ToHaveTextAsync("Campagne hiver");
        await RunningLinkivi.CaptureAsync(page, "dossiers-medias-recherche");
    }

    [Fact]
    public async Task P4_P5_an_editor_selects_two_media_puts_them_in_a_new_folder_then_deletes_it_and_undoes()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Accueil.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.SeaGreen), ("Atrium.jpg", SKColors.DarkOrange));
        await page.GotoAsync("/media");

        await page.Locator("summary[aria-label='Autres choix']").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nouveau dossier" }).ClickAsync();
        var name = page.GetByLabel("Nom du dossier");
        await Assertions.Expect(name).ToBeFocusedAsync();
        await name.FillAsync("Siège");
        await name.PressAsync("Enter");
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Siège" })).ToContainTextAsync("0 médias");

        await page.GetByRole(AriaRole.Button, new() { Name = "Sélectionner « Accueil »" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Sélectionner « Hall »" }).ClickAsync();
        await Assertions.Expect(page.Locator(".folder-bar")).ToContainTextAsync("2 sélectionnés");
        await page.Locator(".folder-bar").GetByRole(AriaRole.Button, new() { Name = "Ranger dans…" }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-selection");
        await page.Locator(".folder-bar").GetByRole(AriaRole.Button, new() { Name = "Siège" }).ClickAsync();
        var folder = page.Locator(".folder-card", new() { HasText = "Siège" });
        await Assertions.Expect(folder).ToContainTextAsync("2 médias");

        await folder.GetByRole(AriaRole.Link).ClickAsync();
        await page.Locator("summary[aria-label='Actions du dossier']").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Supprimer le dossier…" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToContainTextAsync("Son contenu (2 médias) n'est pas supprimé : il revient dans Médias.");
        await RunningLinkivi.CaptureAsync(page, "dossiers-supprimer");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer le dossier" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Dossier supprimé : 2 médias remis dans Médias.");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(3);

        await page.GetByRole(AriaRole.Status).GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Siège" })).ToContainTextAsync("2 médias");
        await Assertions.Expect(page.Locator(".media-card")).ToHaveCountAsync(1);
    }

    internal static ILocator Card(IPage page, string name) => page.Locator("[data-folder-item]", new() { HasText = name });

    /// <summary>Holds the mouse on <paramref name="item"/>, moves it on <paramref name="target"/>, waits there for a new folder, and lets go.</summary>
    internal static async Task DragAsync(IPage page, ILocator item, ILocator target, bool dwell)
    {
        await Assertions.Expect(item.Locator(".folder-check")).ToHaveCountAsync(1);
        var from = await item.BoundingBoxAsync() ?? throw new InvalidOperationException("No item.");
        var to = await target.BoundingBoxAsync() ?? throw new InvalidOperationException("No target.");
        await page.Mouse.MoveAsync(from.X + (from.Width / 2), from.Y + (from.Height / 3));
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + (from.Width / 2) + 20, from.Y + (from.Height / 3) + 20, new() { Steps = 4 });
        await page.Mouse.MoveAsync(to.X + (to.Width / 2), to.Y + (to.Height / 3), new() { Steps = 10 });
        if (dwell)
        {
            await page.WaitForTimeoutAsync(700);
            await Assertions.Expect(page.Locator(".folder-drop-pill")).ToBeVisibleAsync();
            await RunningLinkivi.CaptureAsync(page, "dossiers-glisser");
        }
        else
        {
            await Assertions.Expect(target).ToHaveClassAsync(new Regex("is-drop-target"));
        }

        await page.Mouse.UpAsync();
    }
}
