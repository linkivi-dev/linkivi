using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P1 to P6 of compositions.md: the composer, full screen, from a playlist or the Compositions page, and the player that shows its page.</summary>
[Trait("Category", "E2E")]
public class CompositionTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_and_P3_an_editor_composes_from_a_blank_page_arranges_and_comes_back_to_the_list()
    {
        var page = await NewComposerPageAsync();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await NewPlaylistAsync(page, "Accueil");

        await NewCompositionFromListAsync(page);
        var start = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" });
        await Assertions.Expect(start).ToBeVisibleAsync();
        await Assertions.Expect(start.Locator(".ce-choice.on")).ToContainTextAsync("Paysage");
        var blank = await start.GetByRole(AriaRole.Button, new() { Name = "Page vide" }).BoundingBoxAsync();
        var firstTemplate = await start.Locator(".ce-bigrid .ce-tthumb").Nth(1).BoundingBoxAsync();
        Assert.True(firstTemplate!.Y > blank!.Y + blank.Height - 1, "« Page vide » is alone on the first row.");
        await RunningLinkivi.CaptureAsync(page, "composition-nouvelle");
        await start.GetByRole(AriaRole.Button, new() { Name = "Page vide" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Votre page est vide")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-page-vide");

        var composer = page.Locator(".ce");
        await composer.Locator(".ce-ttile.title").ClickAsync();
        var title = composer.Locator(".cx-page .cx-el.cx-text").First;
        await Assertions.Expect(title).ToHaveTextAsync("Titre");
        await title.DblClickAsync();
        await page.Keyboard.TypeAsync("Bienvenue chez Horizon SA");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(title).ToHaveTextAsync("Bienvenue chez Horizon SA");
        await composer.Locator(".ce-side").GetByRole(AriaRole.Button, new() { Name = "#2F6FAD" }).First.ClickAsync();
        await Assertions.Expect(title.Locator(".cx-words")).ToHaveCSSAsync("color", "rgb(47, 111, 173)");
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/compositions/[0-9a-f-]{36}\\?playlist=[0-9a-f-]{36}$"));
        await RunningLinkivi.CaptureAsync(page, "composition-texte");

        await composer.Locator(".ce-ttile.subtitle").ClickAsync();
        await composer.Locator(".ce-ttile.body").ClickAsync();
        await Assertions.Expect(composer.Locator(".cx-page .cx-el.cx-text")).ToHaveCountAsync(3);
        await page.Locator(".ce-center").ClickAsync(new() { Position = new() { X = 20, Y = 20 } });
        await page.Keyboard.PressAsync("Control+a");
        var side = composer.Locator(".ce-side");
        await Assertions.Expect(side.Locator(".ce-kind")).ToHaveTextAsync("3 éléments choisis");
        await side.GetByRole(AriaRole.Button, new() { Name = "À gauche" }).ClickAsync();
        await side.GetByRole(AriaRole.Button, new() { Name = "Répartir à la verticale" }).ClickAsync();
        var lefts = await composer.Locator(".cx-page .cx-el.cx-text").EvaluateAllAsync<double[]>("els => els.map(e => e.offsetLeft)");
        Assert.Single(lefts.Distinct());
        await RunningLinkivi.CaptureAsync(page, "composition-plusieurs");

        await side.GetByRole(AriaRole.Tab, new() { Name = "Calques" }).ClickAsync();
        var layers = side.Locator(".ce-ly:not(.bg-row)");
        await Assertions.Expect(layers).ToHaveCountAsync(3);
        await layers.First.GetByRole(AriaRole.Button, new() { Name = "Masquer" }).ClickAsync();
        await Assertions.Expect(composer.Locator(".cx-page .cx-el.cx-text")).ToHaveCountAsync(2);
        await layers.Last.GetByRole(AriaRole.Button, new() { Name = "Verrouiller" }).ClickAsync();
        await Assertions.Expect(layers.Last.GetByRole(AriaRole.Button, new() { Name = "Déverrouiller" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-calques");

        await composer.GetByRole(AriaRole.Button, new() { Name = "Annuler (Ctrl+Z)" }).ClickAsync();
        await Assertions.Expect(layers.Last.GetByRole(AriaRole.Button, new() { Name = "Verrouiller" })).ToBeVisibleAsync();
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("Contenu enregistré.");
        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToContainTextAsync("Composition 1");
        await Assertions.Expect(row.Locator(".content-thumb .cx-page .cx-el.cx-text").First).ToHaveTextAsync("Bienvenue chez Horizon SA");
        await Assertions.Expect(row.Locator(".stepper-value")).ToHaveValueAsync("0:10");
        await RunningLinkivi.CaptureAsync(page, "composition-dans-la-liste");

        await row.GetByRole(AriaRole.Link, new() { Name = "Composition 1" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ce .cx-page .cx-el.cx-text")).ToHaveCountAsync(2);
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" })).ToHaveCountAsync(0);
        await page.SetViewportSizeAsync(1000, 800);
        await Assertions.Expect(page.GetByText("L'outil de composition s'utilise sur un ordinateur.")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task P2_and_P4_an_editor_starts_from_a_template_replaces_its_image_and_reuses_it_as_a_template()
    {
        var page = await NewComposerPageAsync();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await NewPlaylistAsync(page, "Siège");

        await NewCompositionFromListAsync(page);
        var start = page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" });
        await start.Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Bienvenue", Exact = true }).ClickAsync();
        var composer = page.Locator(".ce");
        await Assertions.Expect(composer.Locator(".cx-page .cx-el.cx-text").First).ToHaveTextAsync("Bienvenue chez Horizon SA");
        await Assertions.Expect(composer.Locator(".cx-page .cx-qr svg")).ToHaveCountAsync(1);

        await composer.Locator(".cx-page .cx-image").ClickAsync();
        await Assertions.Expect(composer.Locator(".ce-float")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-modele");
        await composer.Locator(".ce-side").GetByRole(AriaRole.Button, new() { Name = "Remplacer" }).ClickAsync();
        await Assertions.Expect(composer.Locator(".ce-replacing")).ToBeVisibleAsync();
        await composer.Locator(".ce-mthumb", new() { Has = page.Locator("img") }).First.ClickAsync();
        var image = composer.Locator(".cx-page .cx-image img");
        await Assertions.Expect(image).ToHaveAttributeAsync("src", new Regex("^/media/[0-9a-f-]{36}$"));
        await Assertions.Expect(composer.Locator(".ce-side")).ToContainTextAsync("Façade");
        await RunningLinkivi.CaptureAsync(page, "composition-image");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(page, "composition-image-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await page.Keyboard.PressAsync("Control+z");
        await Assertions.Expect(image).ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("Control+y");
        await Assertions.Expect(image).ToHaveCountAsync(1);

        await composer.GetByRole(AriaRole.Button, new() { Name = "Plus d'actions" }).ClickAsync();
        await composer.GetByRole(AriaRole.Menuitem, new() { Name = "Enregistrer comme modèle…" }).ClickAsync();
        var ask = page.GetByRole(AriaRole.Dialog, new() { Name = "Enregistrer comme modèle" });
        await ask.GetByLabel("Nom du modèle").FillAsync("Accueil Siège");
        await ask.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ce-toast")).ToHaveTextAsync("« Accueil Siège » est dans Mes modèles.");
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
        await composer.GetByRole(AriaRole.Button, new() { Name = "Aperçu" }).ClickAsync();
        await Assertions.Expect(page.Locator(".ce-pv .cx-page")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "composition-apercu");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.Locator(".ce-pv")).ToHaveCountAsync(0);
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("done=Saved"));

        await NewPlaylistAsync(page, "Hall");
        await NewCompositionFromListAsync(page);
        await start.GetByRole(AriaRole.Button, new() { Name = "Mes modèles · 1" }).ClickAsync();
        await start.GetByRole(AriaRole.Button, new() { Name = "Accueil Siège" }).ClickAsync();
        await Assertions.Expect(composer.Locator(".cx-page .cx-image img")).ToHaveAttributeAsync("src", new Regex("^/media/"));
        await Assertions.Expect(composer.Locator(".ce-saved")).ToHaveTextAsync("Enregistré", new() { Timeout = 10_000 });
    }

    [Fact]
    public async Task P5_the_player_shows_the_published_composition()
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        var page = await NewComposerPageAsync();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await NewPlaylistAsync(page, "Accueil");
        await NewCompositionFromListAsync(page);
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Nouvelle composition" }).Locator(".ce-bigrid").GetByRole(AriaRole.Button, new() { Name = "Information", Exact = true }).ClickAsync();
        var composer = page.Locator(".ce");
        await composer.Locator(".ce-rail").GetByRole(AriaRole.Button, new() { Name = "Éléments" }).ClickAsync();
        await composer.Locator(".ce-wrow").ClickAsync();
        await composer.Locator(".ce-side").GetByLabel("Lien").FillAsync("https://horizon-sa.test/plan");
        await composer.Locator(".ce-side").GetByLabel("Lien").PressAsync("Enter");
        await Assertions.Expect(composer.Locator(".ce-side .ce-error")).ToHaveCountAsync(0);
        await composer.GetByRole(AriaRole.Button, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToContainTextAsync("Composition 1");

        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" }).First.ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.Locator(".connected-modal").GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        var shown = player.Locator(".page-layer.visible");
        await Assertions.Expect(shown.Locator(".cx-el.cx-text").Nth(1)).ToHaveTextAsync("Fermeture exceptionnelle", new() { Timeout = 20_000 });
        await Assertions.Expect(shown.Locator(".cx-qr svg path")).ToHaveCountAsync(1);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-composition");
    }

    /// <summary>« Composition » in the column of applications, then « Nouvelle composition », first of the window.</summary>
    private static async Task NewCompositionFromListAsync(IPage page)
    {
        await page.Locator("#apps").GetByRole(AriaRole.Link, new() { Name = "Ajouter : Composition" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByTestId("new-composition").ClickAsync();
    }

    private async Task<IPage> NewComposerPageAsync()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        return page;
    }

    internal static async Task NewPlaylistAsync(IPage page, string name)
    {
        await page.GotoAsync("/playlists?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync(name);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(name);
    }
}
