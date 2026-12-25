using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Folders of Listes, Compositions and Scènes (interface.md, parcours P6): the same folders as Médias, with « Déplacer vers… » in each item's window.</summary>
[Trait("Category", "E2E")]
public class FolderPagesTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P6_an_editor_files_lists_compositions_and_scenes_in_folders()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await CompositionTests.NewPlaylistAsync(page, "Accueil");
        await CompositionTests.NewPlaylistAsync(page, "Siège");

        await page.GotoAsync("/playlists");
        await NewFolderAsync(page, "Hall");
        await page.GotoAsync("/playlists");
        await page.Locator(".playlist-open", new() { HasText = "Accueil" }).ClickAsync();
        await page.Locator(".playlist-head summary").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Déplacer vers…" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Hall" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Last).ToContainTextAsync("Rangé dans « Hall » : 1 liste.");
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Hall" })).ToContainTextAsync("1 liste");
        await Assertions.Expect(page.Locator("[data-folder-item]")).ToHaveCountAsync(1);
        await RunningLinkivi.CaptureAsync(page, "dossiers-listes");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le dossier « Hall »" }).ClickAsync();
        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Atrium");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Atrium");
        await page.GotoAsync("/playlists");
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Hall" })).ToContainTextAsync("2 listes");

        await page.GotoAsync("/compositions");
        await NewFolderAsync(page, "Campagnes");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le dossier « Campagnes »" }).ClickAsync();
        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Nouvelle composition" }).ClickAsync();
        var start = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" });
        await start.Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        var composer = page.Locator(".ce");
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("folder="));
        await Assertions.Expect(page.Locator(".comp-card")).ToHaveCountAsync(1);
        await page.GotoAsync("/compositions");
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Campagnes" })).ToContainTextAsync("1 composition");
        await Assertions.Expect(page.Locator(".folder-card .composition-drawing")).ToHaveCountAsync(1);
        await RunningLinkivi.CaptureAsync(page, "dossiers-compositions");
        await page.GotoAsync("/playlists");
        await page.Locator(".playlist-open", new() { HasText = "Siège" }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("add=composition"));
        var picker = page.GetByRole(AriaRole.Dialog);
        var tile = picker.Locator(".tile[data-name='Composition 1']");
        await Assertions.Expect(tile).ToBeHiddenAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-fenetre-choix-racine");
        await picker.GetByRole(AriaRole.Button, new() { Name = "Ouvrir le dossier « Campagnes »" }).ClickAsync();
        await Assertions.Expect(tile).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-fenetre-choix");
        await picker.GetByRole(AriaRole.Button, new() { Name = "‹ Compositions" }).ClickAsync();
        await Assertions.Expect(tile).ToBeHiddenAsync();
        await page.GotoAsync("/compositions");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ouvrir le dossier « Campagnes »" }).ClickAsync();
        await page.Locator(".comp-more summary").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Déplacer vers…" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Aucun dossier" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Last).ToContainTextAsync("Sorti du dossier");
        await Assertions.Expect(page.Locator(".comp-card")).ToHaveCountAsync(0);
        await page.GotoAsync("/compositions");
        await Assertions.Expect(page.Locator(".comp-card")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Campagnes" })).ToContainTextAsync("0 composition");
        await page.Locator(".comp-more summary").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter à une liste…" }).ClickAsync();
        var add = page.GetByRole(AriaRole.Dialog);
        await add.Locator(".select-button").ClickAsync();
        var choices = add.Locator(".select-list li:visible");
        await Assertions.Expect(choices).ToHaveCountAsync(5);
        Assert.Equal(["Siège", "Hall", "Accueil", "Atrium"], (await choices.AllInnerTextsAsync()).Skip(1).Select(t => t.Split('\n')[0].Trim()));
        await Assertions.Expect(add.Locator(".select-list .select-folder")).ToHaveTextAsync("Hall");
        await RunningLinkivi.CaptureAsync(page, "dossiers-liste-deroulante");

        await page.GotoAsync("/scenes?new=true");
        dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil partagé");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer la scène" }).ClickAsync();
        await page.Locator(".scene-card", new() { HasText = "Accueil partagé" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Link, new() { Name = "Déplacer vers…" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Nouveau dossier" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Nom du dossier")).ToBeFocusedAsync();
        await page.GetByLabel("Nom du dossier").FillAsync("Siège");
        await page.GetByLabel("Nom du dossier").PressAsync("Enter");
        await Assertions.Expect(page.Locator(".folder-card", new() { HasText = "Siège" })).ToContainTextAsync("1 scène");
        await Assertions.Expect(page.Locator(".scene-card")).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "dossiers-scenes");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "dossiers-scenes-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await page.GotoAsync("/playlists");
        await page.Locator(".playlist-open", new() { HasText = "Siège" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Scène" }).ClickAsync();
        picker = page.GetByRole(AriaRole.Dialog);
        var scene = picker.Locator(".tile[data-name='Accueil partagé']");
        await Assertions.Expect(scene).ToBeHiddenAsync();
        await picker.GetByRole(AriaRole.Button, new() { Name = "Ouvrir le dossier « Siège »" }).ClickAsync();
        await Assertions.Expect(scene).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "dossiers-fenetre-scenes");
        await scene.ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row").First).ToContainTextAsync("Accueil partagé");
    }

    private static async Task NewFolderAsync(IPage page, string name)
    {
        await page.Locator("summary[aria-label='Autres choix']").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nouveau dossier" }).ClickAsync();
        var field = page.GetByLabel("Nom du dossier");
        await Assertions.Expect(field).ToBeFocusedAsync();
        await field.FillAsync(name);
        await field.PressAsync("Enter");
        await Assertions.Expect(page.Locator(".folder-card .folder-name", new() { HasText = name })).ToBeVisibleAsync();
    }
}
