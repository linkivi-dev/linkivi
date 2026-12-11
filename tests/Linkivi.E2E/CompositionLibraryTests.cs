using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Parcours P6 of compositions.md: the page « Compositions » of the menu, a composition made outside any list, then used by two lists.</summary>
[Trait("Category", "E2E")]
public class CompositionLibraryTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P6_an_editor_makes_a_composition_from_the_menu_adds_it_to_two_lists_duplicates_and_deletes_it()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await CompositionTests.NewPlaylistAsync(page, "Accueil");
        await CompositionTests.NewPlaylistAsync(page, "Siège");

        await page.Locator(".side-nav").GetByRole(AriaRole.Link, new() { Name = "Compositions" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Aucune composition pour l'instant")).ToBeVisibleAsync();
        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Nouvelle composition" }).ClickAsync();
        var start = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" });
        await start.Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        var composer = page.Locator(".ce");
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/compositions/[0-9a-f-]{36}$"));
        await Assertions.Expect(composer.Locator(".ce-used")).ToHaveCountAsync(0);
        await Assertions.Expect(composer.Locator(".ce-top a").First).ToHaveTextAsync("Compositions");
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Composition enregistrée.");
        var first = Card(page, "Composition 1");
        await Assertions.Expect(first).ToContainTextAsync("Dans aucune liste");
        await Assertions.Expect(first.Locator(".cx-page .cx-el.cx-text").First).ToHaveTextAsync("Bienvenue chez Horizon SA");
        await MenuAsync(first, "Ajouter à une liste…");
        var add = page.GetByRole(AriaRole.Dialog, new() { Name = "Ajouter « Composition 1 » à une liste" });
        await add.GetByRole(AriaRole.Combobox, new() { Name = "Liste" }).And(add.Locator(".select-button")).ClickAsync();
        await Assertions.Expect(add.GetByRole(AriaRole.Option, new() { Name = "Accueil" })).ToContainTextAsync("contenu");
        await RunningLinkivi.CaptureAsync(page, "composition-ajouter-liste-ouverte");
        await add.GetByRole(AriaRole.Option, new() { Name = "Accueil", Exact = true }).ClickAsync();
        await add.GetByRole(AriaRole.Button, new() { Name = "Ajouter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Composition ajoutée à « Accueil ».");
        await Assertions.Expect(Card(page, "Composition 1")).ToContainTextAsync("Dans 1 liste");

        await MenuAsync(Card(page, "Composition 1"), "Dupliquer");
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Composition dupliquée.");
        await Assertions.Expect(Card(page, "Copie de Composition 1")).ToContainTextAsync("Dans aucune liste");
        await Card(page, "Composition 1").Locator(".comp-more summary").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "compositions-page");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "compositions-page-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Siège" }).ClickAsync();
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        var picker = page.GetByRole(AriaRole.Dialog, new() { Name = "Ajouter une composition à « Siège »" });
        await Assertions.Expect(picker.GetByTestId("new-composition")).ToBeVisibleAsync();
        var tile = picker.Locator(".tile[data-name='Composition 1']");
        await tile.ClickAsync();
        await Assertions.Expect(picker.Locator("[data-picker-chosen]")).ToHaveTextAsync("Composition 1");
        await RunningLinkivi.CaptureAsync(page, "composition-choix");
        await tile.DblClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu ajouté.");
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("Composition 1");
        await Assertions.Expect(row).ToContainTextAsync("aussi dans Accueil");

        await row.GetByRole(AriaRole.Link, new() { Name = "Composition 1" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ce-used")).ToContainTextAsync("Dans 2 listes : Accueil, Siège");
        await Assertions.Expect(page.Locator(".ce-top a").First).ToHaveTextAsync("Siège");
        await RunningLinkivi.CaptureAsync(page, "composition-dans-2-listes");
        await page.Locator(".ce-top a").First.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Siège");

        await page.GotoAsync("/compositions");
        await MenuAsync(Card(page, "Composition 1"), "Supprimer");
        var delete = page.GetByRole(AriaRole.Dialog, new() { Name = "Supprimer « Composition 1 » ?" });
        await Assertions.Expect(delete).ToContainTextAsync("Elle est dans 2 listes : Accueil, Siège.");
        await RunningLinkivi.CaptureAsync(page, "composition-supprimer");
        await delete.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Composition supprimée.");
        await Assertions.Expect(page.Locator(".comp-card")).ToHaveCountAsync(1);
        await page.GotoAsync("/playlists");
        await page.GetByRole(AriaRole.Link, new() { Name = "Siège" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(0);
    }

    private static ILocator Card(IPage page, string name) =>
        page.Locator(".comp-card", new() { Has = page.Locator(".comp-name", new() { HasTextRegex = new Regex($"^{Regex.Escape(name)}$") }) });

    private static async Task MenuAsync(ILocator card, string action)
    {
        await card.Locator(".comp-more summary").ClickAsync();
        await card.Locator(".menu").GetByText(action, new() { Exact = true }).ClickAsync();
    }
}
