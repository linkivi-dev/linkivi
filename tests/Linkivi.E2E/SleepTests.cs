using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P7 of ecrans.md: screens put on standby, then one switched back on at once.</summary>
[Trait("Category", "E2E")]
public class SleepTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P7_a_published_standby_blacks_the_screen_and_Rallumer_brings_its_list_back()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Siège.jpg", SKColors.SeaGreen));
        await ListSchedulingTests.CreatePlaylistAsync(page, "Bienvenue", 0);

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await ListSchedulingTests.WaitForColorAsync(player, "green");

        await page.GotoAsync("/schedules?new=true");
        await dialog.GetByText("Mettre en veille", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste" })).ToBeHiddenAsync();
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Nuits" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Veille 56 h par semaine sur 1 écran.");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "veille-fenetre");
        await dialog.GetByText("Toute la journée", new() { Exact = true }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Programmer", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Programmation enregistrée. Publiez pour l’envoyer aux écrans.");
        await Assertions.Expect(page.Locator(".sched-row")).ToContainTextAsync("Veille");
        await Assertions.Expect(page.Locator(".wk .sched-block.is-sleep").First).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "veille-programmation");

        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".stage.asleep")).ToBeAttachedAsync();
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveCountAsync(0);
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".screen-card .tag-sleep")).ToHaveTextAsync("En veille", new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(page, "veille-ecrans");
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall", Exact = true }).ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "veille-ecran-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Rallumer jusqu’à") }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Hall » est rallumé pour 2 heures.");
        await ListSchedulingTests.WaitForColorAsync(player, "green");
        await Assertions.Expect(page.Locator(".screen-awake")).ToContainTextAsync("Rallumé jusqu’à");

        await page.GotoAsync("/");
        await Assertions.Expect(page.Locator("[data-stat=asleep]")).ToHaveTextAsync("0");
        await RunningLinkivi.CaptureAsync(page, "veille-accueil");
    }
}
