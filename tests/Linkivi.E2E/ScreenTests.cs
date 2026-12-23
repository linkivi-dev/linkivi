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
        await CreatePlaylistAsync(page, "Bienvenue");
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
        var code = dialog.GetByLabel("Code", new() { Exact = true });
        var connect = dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" });
        await Assertions.Expect(connect).ToBeDisabledAsync();
        await code.FillAsync("000000");
        await Assertions.Expect(dialog.Locator("[data-code-result]")).ToContainTextAsync("Ce code n’est pas valable");
        await Assertions.Expect(dialog.Locator(".code-field.is-bad")).ToBeVisibleAsync();
        await Assertions.Expect(connect).ToBeDisabledAsync();
        await RunningLinkivi.CaptureAsync(page, "ecrans-connecter-code-faux");
        await code.FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator("[data-code-result]")).ToContainTextAsync(new Regex(@"Écran trouvé\s*Navigateur · 1280 × 720"));
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.Locator(".auto-tag")).ToHaveTextAsync("détecté");
        await Assertions.Expect(dialog.Locator("input[data-orientation=landscape]")).ToBeCheckedAsync();
        await Assertions.Expect(dialog.Locator("[data-preview-caption]")).ToHaveTextAsync(new Regex("^Ce que « .+ » affichera$"));
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await RunningLinkivi.CaptureAsync(page, "ecrans-connecter");
        await connect.ClickAsync();
        var done = page.Locator(".connected-modal");
        await Assertions.Expect(done.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Accueil 1 » est connecté.");
        await Assertions.Expect(done).ToContainTextAsync("Il affiche le logo et son nom en attendant une liste.");
        await Assertions.Expect(done.GetByRole(AriaRole.Link, new() { Name = "Connecter un autre écran" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "ecrans-connecte");
        await done.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await Assertions.Expect(player.Locator(".neutral-screen.visible")).ToContainTextAsync("Accueil 1");
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-neutre");
        await Assertions.Expect(page.Locator(".toasts .alert")).ToHaveCountAsync(0, new() { Timeout = 10_000 });
        await Assertions.Expect(page.Locator(".screen-card .tag").Last).ToHaveTextAsync("En ligne", new() { Timeout = 20_000 });
        await Assertions.Expect(page.Locator("[data-live-summary]")).ToContainTextAsync("1 en ligne");

        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Bienvenue");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été enregistré. Cliquez sur « Publier » pour l'envoyer à l'écran.");
        await Assertions.Expect(page.Locator(".toasts .alert")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".screen-pending")).ToHaveTextAsync("À publier");
        await Assertions.Expect(page.Locator(".side-nav .nav-mark")).ToBeVisibleAsync();
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "ecrans-a-publier");
        await PublishScreensAsync(page, "Publié sur 1 écran.");
        await Assertions.Expect(player.Locator(".layer.visible")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await player.WaitForTimeoutAsync(1000);
        await RunningLinkivi.CaptureAsync(player, "player-diffusion");
        await ReloadUntilAsync(page, "En ligne");
        await Assertions.Expect(page.Locator(".screen-card").Last).ToContainTextAsync("Bienvenue");
        await RunningLinkivi.CaptureAsync(page, "ecrans");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".preview-stage img.fit")).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(page, "ecrans-fenetre");

        var landscapeWindow = await dialog.BoundingBoxAsync();
        await dialog.GetByText("Portrait", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".preview-stage:visible")).ToHaveCSSAsync("aspect-ratio", "9 / 16");
        var portraitWindow = await dialog.BoundingBoxAsync();
        Assert.Equal(landscapeWindow!.Width, portraitWindow!.Width, 0.5);
        Assert.Equal(landscapeWindow.Height, portraitWindow.Height, 0.5);
        var area = await dialog.Locator(".screen-stage-area:visible").BoundingBoxAsync();
        var stage = await dialog.Locator(".preview-stage:visible").BoundingBoxAsync();
        Assert.True(stage!.Y >= area!.Y - 0.5 && stage.Y + stage.Height <= area.Y + area.Height + 0.5, "The portrait preview fits in its area.");
        await Assertions.Expect(dialog.GetByText("Image à l'envers ? Changez le sens.")).ToBeVisibleAsync();
        await dialog.GetByTitle("Tourner à gauche").ClickAsync();
        await RunningLinkivi.CaptureAsync(page, "ecrans-fenetre-portrait");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("L'écran a été enregistré. Cliquez sur « Publier » pour l'envoyer à l'écran.");
        await PublishScreensAsync(page, "Publié sur 1 écran.");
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
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Salle de réunion du deuxième étage, côté nord");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await ReloadUntilAsync(page, "En ligne");

        await Assertions.Expect(page.Locator(".screen-contact")).ToContainTextAsync("il y a");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "ecrans-telephone");
    }

    /// <summary>A new playlist with the first image of the library: no publish step, it can be chosen at once.</summary>
    internal static async Task CreatePlaylistAsync(IPage page, string name)
    {
        await page.GotoAsync("/playlists?new=true");
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").First.ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(1);
    }

    /// <summary>
    /// The orange « Publier » of the Screens page, left of « Connecter un écran ». On a busy machine the page can be measured
    /// before its style sheets apply, when the buttons are still stacked: the order is read once the page is laid out.
    /// </summary>
    internal static async Task PublishScreensAsync(IPage page, string done)
    {
        var publish = page.Locator(".page-head").GetByRole(AriaRole.Button, new() { Name = "Publier", Exact = true });
        var connect = page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Connecter un écran" });
        await publish.WaitForAsync();
        await page.WaitForLoadStateAsync(LoadState.Load);
        await page.WaitForFunctionAsync("getComputedStyle(document.querySelector('.page-head')).display === 'flex'");
        Assert.True((await publish.BoundingBoxAsync())!.X < (await connect.BoundingBoxAsync())!.X);
        await publish.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync(done);
        await Assertions.Expect(page.Locator(".btn-publish")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(".side-nav .nav-mark")).ToHaveCountAsync(0);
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
