using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>
/// The waiting screen when the server does not answer (interface.md, rules 1 to 5), the start screen of the player
/// (players.md, rule 18), the logo, and the duration changed in the row of a content (listes.md, rule 2).
/// </summary>
[Trait("Category", "E2E")]
public class InterfaceTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task Without_server_the_page_waits_behind_the_logo_and_comes_back_by_itself()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/screens");
        await page.WaitForFunctionAsync("navigator.serviceWorker.controller !== null");
        await Assertions.Expect(page.Locator(".side-nav .wordmark .wm-dot.wm-last")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".side-nav .wordmark .wm-l")).ToHaveCountAsync(7);
        Assert.True((await page.APIRequest.GetAsync("/app-icons/favicon.svg")).Ok);
        await Assertions.Expect(page.Locator("link[rel=icon][type='image/svg+xml']")).ToHaveAttributeAsync("href", "/app-icons/favicon.svg");

        await page.Context.SetOfflineAsync(true);
        var waiting = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Connexion au serveur perdue" });
        await Assertions.Expect(waiting).ToBeVisibleAsync();
        await Assertions.Expect(waiting.Locator("#wait-text")).ToHaveTextAsync(new Regex(@"^(Nouvelle tentative dans \d+ s\.|Nouvelle tentative…)$"));
        await Assertions.Expect(page.Locator("main")).ToBeHiddenAsync();
        await RunningLinkivi.CaptureAsync(page, "attente-connexion-perdue");

        await page.ReloadAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Connexion au serveur perdue" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "attente-page-du-service-worker");

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Réessayer maintenant" })).ToBeVisibleAsync();
        await page.Context.SetOfflineAsync(false);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Écrans", Exact = true })).ToBeVisibleAsync(new() { Timeout = 10000 });
        await Assertions.Expect(page.Locator(".wait-veil")).ToHaveCountAsync(0);
    }

    /// <summary>
    /// On the server, a proxy answers 502 while the application restarts, for the pages and for their style sheets: the waiting page keeps
    /// the style the service worker kept, instead of a giant logo on a page without style (interface.md, rule 4).
    /// </summary>
    [Fact]
    public async Task Behind_a_proxy_answering_502_the_waiting_page_keeps_its_style()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/screens");
        await page.WaitForFunctionAsync("navigator.serviceWorker.controller !== null");

        await page.Context.RouteAsync("**/*", route => route.FulfillAsync(new() { Status = 502, ContentType = "text/html", Body = "<h1>502 Bad Gateway</h1>" }));
        await page.ReloadAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Connexion au serveur perdue" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".wait-box")).ToHaveCSSAsync("border-radius", "14px");
        var logo = await page.Locator(".wait-box .wordmark").BoundingBoxAsync();
        Assert.True(logo!.Height < 120, $"The logo is {logo.Height} px high: the waiting page lost its style.");
        await RunningLinkivi.CaptureAsync(page, "attente-proxy-502");
        await page.Context.UnrouteAllAsync();
    }

    [Fact]
    public async Task The_player_starts_behind_the_logo_then_shows_its_code()
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");

        var boot = player.Locator(".boot-screen");
        await Assertions.Expect(boot).ToContainTextAsync("Démarrage…");
        await Assertions.Expect(boot.GetByRole(AriaRole.Img, new() { Name = "Linkivi" })).ToBeVisibleAsync();
        await player.WaitForTimeoutAsync(1200);
        await RunningLinkivi.CaptureAsync(player, "player-demarrage");
        await Assertions.Expect(boot).ToHaveCountAsync(0, new() { Timeout = 10000 });
        await Assertions.Expect(player.Locator(".code-screen .digits")).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
    }

    [Fact]
    public async Task The_duration_of_an_image_is_changed_in_its_row()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue), ("Hall.jpg", SKColors.SeaGreen));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var row = page.Locator(".content-row").First;
        await Assertions.Expect(row.Locator(".content-time")).Not.ToContainTextAsync("dès");

        await row.GetByRole(AriaRole.Button, new() { Name = "5 secondes de plus" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Contenu enregistré.", new() { Timeout = 10000 });
        await Assertions.Expect(page.Locator(".content-row").First.GetByRole(AriaRole.Textbox, new() { Name = "Durée de" })).ToHaveValueAsync("0:15");
        await RunningLinkivi.CaptureAsync(page, "listes-duree-dans-la-ligne");
    }

    [Fact]
    public async Task The_three_pages_share_the_same_search_and_filters()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        await ScreenTests.CreatePlaylistAsync(page, "Accueil");

        await page.GotoAsync("/playlists");
        await page.GetByText("Filtres", new() { Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Trier par" }).GetByRole(AriaRole.Button, new() { Name = "Nom" }).ClickAsync();
        await Assertions.Expect(page.Locator(".playlist-name")).ToHaveTextAsync(["Accueil", "Bienvenue"]);
        await Assertions.Expect(page.Locator(".filter-pop")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Group, new() { Name = "Diffusion" }).GetByRole(AriaRole.Button, new() { Name = "Sur au moins un écran" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Aucune liste ne correspond à ces filtres.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "listes-filtres");
        await page.GetByRole(AriaRole.Link, new() { Name = "Retirer le filtre Sur au moins un écran" }).ClickAsync();
        await Assertions.Expect(page.Locator(".playlist-card")).ToHaveCountAsync(2);

        foreach (var (path, label) in new[] { ("/media", "Rechercher"), ("/playlists", "Rechercher une liste") })
        {
            await page.GotoAsync(path);
            var bar = page.Locator(".toolbar");
            await Assertions.Expect(bar.GetByRole(AriaRole.Searchbox, new() { Name = label })).ToBeVisibleAsync();
            await Assertions.Expect(bar.Locator("summary.btn-filter")).ToHaveTextAsync("Filtres");
        }

        await page.SetViewportSizeAsync(375, 800);
        await page.GotoAsync("/media");
        await page.GetByText("Filtres", new() { Exact = true }).ClickAsync();
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "medias-filtres-telephone");
    }
}
