using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P1 to P3 of accueil.md: a new company starts, then follows its screens and publishes from the home page.</summary>
[Trait("Category", "E2E")]
public class HomeTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_to_P3_a_new_company_starts_then_watches_its_screens_and_publishes_from_home()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var start = page.Locator(".start");
        await Assertions.Expect(start.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToHaveTextAsync("Votre premier écran en trois étapes");
        await Assertions.Expect(start.Locator(".start-kicker b")).ToHaveTextAsync("0 sur 3");
        await Assertions.Expect(start.Locator(".start-step.is-current")).ToContainTextAsync("Importer des médias");
        await RunningLinkivi.CaptureAsync(page, "accueil-premier-acces");

        await PlaylistTests.ImportAsync(page, ("Façade du siège.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.DarkOrange));
        await Assertions.Expect(page.Locator(".toasts .next-step")).ToHaveTextAsync("Étape suivante : créer une liste");
        await ScreenTests.CreatePlaylistAsync(page, "Accueil");
        await page.GotoAsync("/");
        await Assertions.Expect(start.Locator(".start-kicker b")).ToHaveTextAsync("2 sur 3");
        await Assertions.Expect(start.Locator(".start-step.is-done")).ToHaveCountAsync(2);
        await Assertions.Expect(start.Locator(".start-stage img")).ToBeVisibleAsync();
        await Assertions.Expect(start.Locator(".start-screen figcaption")).ToContainTextAsync("Votre liste « Accueil »");
        await RunningLinkivi.CaptureAsync(page, "accueil-pour-commencer");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await start.GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall du siège");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { Name = "Accueil" }).ClickAsync();
        var online = page.Locator("[data-stat=online]");
        await Assertions.Expect(online).ToHaveTextAsync("1 sur 1", new() { Timeout = 30_000 });
        await Assertions.Expect(page.GetByText("Tout tourne")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".act-list")).ToContainTextAsync("a connecté l'écran « Hall du siège »");
        await Assertions.Expect(page.Locator(".act-list")).ToContainTextAsync("a importé 2 médias");
        await Assertions.Expect(page.Locator(".act-thumbs img")).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator("[data-updated]")).ToContainTextAsync(new Regex(@"mis à jour il y a \d+ s"));

        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall du siège", Exact = true }).ClickAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall d'entrée");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GotoAsync("/");
        var todo = page.Locator(".todo.is-warn");
        await Assertions.Expect(todo).ToContainTextAsync("1 écran attend « Publier »");
        await Assertions.Expect(page.Locator("[data-stat=pending]")).ToHaveTextAsync("1");
        await RunningLinkivi.CaptureAsync(page, "accueil");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await page.EvaluateAsync("Promise.all(document.getAnimations().map(a => a.finished))");
        await RunningLinkivi.CaptureAsync(page, "accueil-sombre");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });

        await todo.GetByRole(AriaRole.Button, new() { Name = "Publier" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/screens"));
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await page.GotoAsync("/");
        await Assertions.Expect(page.Locator(".act-list")).ToContainTextAsync("a publié l'écran « Hall d'entrée »");
        await Assertions.Expect(page.Locator("[data-stat=pending]")).ToHaveTextAsync("0");

        await page.SetViewportSizeAsync(375, 760);
        await page.ReloadAsync();
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "accueil-telephone");
    }
}
