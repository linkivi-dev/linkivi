using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P6 of ecrans.md: a list is programmed from its page, published, then shown by the screen in place of its own.</summary>
[Trait("Category", "E2E")]
public class ListSchedulingTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P6_a_list_programmed_on_a_screen_replaces_its_list_once_published()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Siège.jpg", SKColors.SeaGreen), ("Offre.jpg", SKColors.OrangeRed));
        await CreatePlaylistAsync(page, "Bienvenue", 0);
        await CreatePlaylistAsync(page, "Promo", 1);
        var promo = page.Url;

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        var layer = player.Locator(".layer.visible");
        await Assertions.Expect(layer).ToHaveJSPropertyAsync("naturalWidth", 1920);
        var own = await ColorAsync(player);
        var programmed = own == "red" ? "green" : "red";

        await page.GotoAsync(promo);
        await page.GetByRole(AriaRole.Link, new() { Name = "Programmer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/schedules\\?new=true&playlist="));
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Programmer");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste" })).ToContainTextAsync("Promo");
        await dialog.GetByRole(AriaRole.Combobox, new() { Name = "Liste" }).And(dialog.Locator(".select-button")).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Option, new() { Name = "Promo" }).Locator(".select-thumb img")).ToHaveJSPropertyAsync("complete", true);
        await RunningLinkivi.CaptureAsync(page, "programmation-liste-ouverte");
        await page.Keyboard.PressAsync("Escape");
        await dialog.GetByText("Des écrans", new() { Exact = true }).ClickAsync();
        var screens = dialog.Locator(".sched-sub[data-when=screens]");
        await screens.Locator("summary").ClickAsync();
        await screens.GetByRole(AriaRole.Checkbox, new() { Name = "Accueil 1" }).CheckAsync();
        await Assertions.Expect(screens.Locator(".multi-tag:visible")).ToHaveTextAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Heading).ClickAsync();
        await Assertions.Expect(screens.Locator(".multi-pop")).ToBeHiddenAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "programmation-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Programmer", Exact = true }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Programmation enregistrée. Publiez pour l’envoyer aux écrans.");
        var row = page.Locator(".sched-row");
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToContainTextAsync("Promo");
        await Assertions.Expect(row).ToContainTextAsync("Accueil 1");
        await Assertions.Expect(page.Locator(".wk .sched-block").First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".side-nav .nav-mark")).ToHaveCountAsync(1);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "programmation");
        Assert.Equal(own, await ColorAsync(player));
        await row.GetByLabel("Autres actions pour Promo").ClickAsync();
        await Assertions.Expect(row.GetByRole(AriaRole.Button, new() { Name = "Monter Promo" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "programmation-menu");
        await row.GetByRole(AriaRole.Link, new() { Name = "Modifier la programmation de Promo" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Modifier la programmation");
        await Assertions.Expect(dialog.Locator(".sched-block.is-focus").First).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".wk-key")).ToContainTextAsync("Celle-ci");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Lun–ven" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Checkbox, new() { Name = "samedi" })).Not.ToBeCheckedAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Checkbox, new() { Name = "lundi" })).ToBeCheckedAsync();
        await dialog.GetByText("Toute la journée", new() { Exact = true }).ClickAsync();
        await dialog.GetByLabel("Début", new() { Exact = true }).FillAsync("23:00");
        await dialog.GetByLabel("Fin", new() { Exact = true }).FillAsync("07:00");
        await Assertions.Expect(dialog.Locator(".next-day")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "programmation-modifier");
        await page.GotoAsync("/schedules");

        await page.GotoAsync("/screens");
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await WaitForColorAsync(player, programmed);
        await Assertions.Expect(page.Locator(".screen-playlist .sched-now.is-programmed")).ToHaveTextAsync("Promo");
        await RunningLinkivi.CaptureAsync(page, "ecrans-programmation");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("1 programmation touche cet écran.");
        await Assertions.Expect(dialog.Locator(".day-line")).ToBeVisibleAsync();

        await page.GotoAsync("/schedules");
        await page.GetByRole(AriaRole.Switch, new() { Name = "Promo active" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Programmation en pause. Publiez pour l’envoyer aux écrans.");
        await Assertions.Expect(row).ToHaveClassAsync(new Regex("is-off"));
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await WaitForColorAsync(player, own);

        await page.SetViewportSizeAsync(375, 760);
        await page.GotoAsync("/schedules");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "programmation-telephone");
    }

    /// <summary>The colour of the image the player shows: one list is green, the other red.</summary>
    internal static Task<string> ColorAsync(IPage player) =>
        player.EvaluateAsync<string>("""
            () => {
              const img = document.querySelector('.layer.visible');
              if (!img || !img.naturalWidth) return 'none';
              const canvas = document.createElement('canvas');
              canvas.width = canvas.height = 1;
              const context = canvas.getContext('2d');
              context.drawImage(img, 0, 0, 1, 1);
              const [r, g] = context.getImageData(0, 0, 1, 1).data;
              return r > g ? 'red' : 'green';
            }
            """);

    internal static async Task WaitForColorAsync(IPage player, string color)
    {
        for (var attempt = 0; attempt < 60 && await ColorAsync(player) != color; attempt++)
        {
            await player.WaitForTimeoutAsync(500);
        }

        Assert.Equal(color, await ColorAsync(player));
    }

    internal static async Task CreatePlaylistAsync(IPage page, string name, int image)
    {
        await page.GotoAsync("/playlists?new=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").Nth(image).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(1);
    }
}
