using System.Text.RegularExpressions;
using Linkivi.Feeds;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Parcours P4 of the Flux RSS application (applications.md, rules 46 to 55): check a feed, see its articles, add it, see it on a screen.</summary>
[Trait("Category", "E2E")]
public class RssTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P4_a_checked_feed_is_previewed_added_to_a_list_and_played_by_the_screen()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/playlists?new=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();

        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Flux RSS" }).ClickAsync();
        await Assertions.Expect(dialog).ToContainTextAsync("Collez l’adresse d’un flux RSS");
        await dialog.GetByLabel("Flux").FillAsync("https://demo.linkivi.test/page.html");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Vérifier" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Ce lien n’est pas un flux RSS.");

        await dialog.GetByLabel("Flux").FillAsync(FakeFeedSource.Demo);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Vérifier" }).ClickAsync();
        await Assertions.Expect(dialog.Locator(".feed-state.is-ok")).ToContainTextAsync("Horizon SA — Actualités");
        await Assertions.Expect(dialog.Locator("[data-feed-preview] .rss-title")).ToContainTextAsync("Nouveau site de Genève");
        await dialog.GetByLabel("Durée", new() { Exact = true }).FillAsync("0:06");
        await dialog.GetByText("Liste des titres").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-rss-total]")).ToContainTextAsync("5 × 6 s = 0:30");
        await Assertions.Expect(dialog.Locator("[data-feed-preview] .rss-list")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await SettingsColumn.ChoicesFillAsync(page);
        await RunningLinkivi.CaptureAsync(page, "flux-rss-fenetre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter à la liste" }).ClickAsync();

        var row = page.Locator(".content-row");
        await Assertions.Expect(row).ToContainTextAsync("Horizon SA — Actualités");
        await Assertions.Expect(row).ToContainTextAsync("Liste des titres");
        await Assertions.Expect(row).ToContainTextAsync("0:30");
        await RunningLinkivi.CaptureAsync(page, "flux-rss-liste");

        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Accueil");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await Assertions.Expect(player.Locator(".rss-list")).ToContainTextAsync("Nouveau site de Genève", new() { Timeout = 15_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "flux-rss-player");
    }

    [Fact]
    public async Task A_feed_widget_runs_the_titles_of_its_feed_in_a_band_of_the_screen()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.GotoAsync("/settings/widgets");
        await page.GetByRole(AriaRole.Switch, new() { Name = "« Flux RSS » pour l’entreprise" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("« Flux RSS » est activé.");
        await page.GotoAsync("/screens");
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        await dialog.Locator(".wg-item[data-kind=Rss] label.switch").ClickAsync();
        await dialog.GetByLabel("Adresse du flux").FillAsync(FakeFeedSource.Demo);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Accueil 1", Exact = true }).ClickAsync();
        await dialog.Locator("label[for=screen-tab-widgets]").ClickAsync();
        await Assertions.Expect(dialog.Locator(".wg-item[data-kind=Rss]")).ToContainTextAsync("Horizon SA — Actualités · 5 articles");
        await Assertions.Expect(dialog.Locator(".wd-layer > [data-wd=rss] .wd-run")).ToContainTextAsync("Nouveau site de Genève");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "widget-flux-rss");
        await page.GotoAsync("/screens");
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");

        await Assertions.Expect(player.Locator(".widgets [data-wd=rss] .wd-run")).ToContainTextAsync("Nouveau site de Genève", new() { Timeout = 15_000 });
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0, new() { Timeout = 15_000 });
        await RunningLinkivi.CaptureAsync(player, "widget-flux-rss-player");
    }
}
