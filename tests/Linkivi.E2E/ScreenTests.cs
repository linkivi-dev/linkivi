using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P1 to P3 of ecrans.md, with the web player in a browser of its own.</summary>
[Trait("Category", "E2E")]
public class ScreenTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_to_P3_a_player_is_connected_shows_a_playlist_and_goes_back_to_a_code_when_deleted()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await PublishAsync(page, "Bienvenue");
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await Assertions.Expect(player.GetByText("Saisissez ce code dans Linkivi, Écrans, Connecter un écran.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(player, "player-code");

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Menu principal" }).GetByRole(AriaRole.Link, new() { Name = "Écrans" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Aucun écran pour l'instant")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" }).First.ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code affiché sur l'écran").FillAsync(await digits.InnerTextAsync());
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await RunningLinkivi.CaptureAsync(page, "ecrans-connecter");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Accueil 1 » est connecté.");
        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToContainTextAsync("Accueil 1");
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-neutre");
        await ReloadUntilAsync(page, "En ligne");

        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été enregistré.");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-diffusion");
        await ReloadUntilAsync(page, "En ligne");
        await Assertions.Expect(page.Locator(".screen-card").Last).ToContainTextAsync("Bienvenue");
        await RunningLinkivi.CaptureAsync(page, "ecrans");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".preview-stage img.fit")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(page, "ecrans-fenetre");

        await dialog.GetByText("Portrait", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".preview-stage")).ToHaveCSSAsync("aspect-ratio", "9 / 16");
        await dialog.GetByText("Tourner à gauche").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "ecrans-fenetre-portrait");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été enregistré.");
        await Assertions.Expect(player.Locator(".stage")).ToHaveClassAsync(new Regex(@"\bturn-270\b"));
        await Assertions.Expect(player.Locator(".stage")).ToHaveCSSAsync("width", "720px");
        await Assertions.Expect(player.Locator(".backdrop.visible")).ToHaveCountAsync(1);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-portrait");
        await ReloadUntilAsync(page, "En ligne");
        await Assertions.Expect(page.Locator(".screen-card.is-portrait .screen-format")).ToHaveTextAsync("Portrait");
        await RunningLinkivi.CaptureAsync(page, "ecrans-cartes");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();

        await dialog.GetByRole(AriaRole.Link, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Heading)).ToHaveTextAsync("Supprimer « Accueil 1 » ?");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été supprimé.");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await Assertions.Expect(player.Locator(".code-screen")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task On_a_phone_the_cards_stand_in_one_column_without_scrolling_sideways()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var player = await linkivi.NewPageAsync("en-GB");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await Assertions.Expect(player.GetByText("Enter this code in Linkivi, Screens, Connect a screen.")).ToBeVisibleAsync();

        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code affiché sur l'écran").FillAsync(await digits.InnerTextAsync());
        await dialog.GetByLabel("Nom").FillAsync("Salle de réunion du deuxième étage, côté nord");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté.");
        await ReloadUntilAsync(page, "En ligne");

        await Assertions.Expect(page.Locator(".screen-contact")).ToContainTextAsync("il y a");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "ecrans-telephone");
    }

    internal static async Task PublishAsync(IPage page, string name)
    {
        await page.GotoAsync("/playlists?new=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").First.ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Publier" }).ClickAsync();
        await Assertions.Expect(page.Locator(".playlist-title .tag")).ToHaveTextAsync("Publiée");
    }

    /// <summary>The Screens page shows the state when it is loaded (rule 8): load it again until the device has confirmed.</summary>
    internal static async Task ReloadUntilAsync(IPage page, string state)
    {
        var tag = page.Locator(".screen-card .tag");
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await page.GotoAsync("/screens");
            if (await tag.Last.InnerTextAsync() == state)
            {
                return;
            }

            await page.WaitForTimeoutAsync(500);
        }

        await Assertions.Expect(tag.Last).ToHaveTextAsync(state);
    }
}
