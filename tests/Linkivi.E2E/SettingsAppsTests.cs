using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Réglages > Applications and Widgets (applications.md, rules 15 to 19; comptes.md, rule 15).</summary>
[Trait("Category", "E2E")]
public class SettingsAppsTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_owner_turns_video_off_after_confirming_and_the_playlist_no_longer_offers_it()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var playlist = page.Url;

        await page.Locator(".account-button").ClickAsync();
        await page.Locator(".account-menu").GetByRole(AriaRole.Link, new() { Name = "Réglages" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/account$"));
        var tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Réglages" });
        await tabs.GetByRole(AriaRole.Link, new() { Name = "Applications" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/settings/apps$"));
        var rows = page.Locator(".app-row");
        await Assertions.Expect(rows.Filter(new() { Has = page.Locator("b", new() { HasTextRegex = new Regex("^Image$") }) })).ToContainTextAsync("Dans 1 contenu · 1 liste");
        await RunningLinkivi.CaptureAsync(page, "reglages-applications");

        await page.GetByRole(AriaRole.Switch, new() { NameRegex = new Regex("^Image ") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog).ToContainTextAsync("Désactiver « Image » ?");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "reglages-desactiver");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Switch, new() { NameRegex = new Regex("^Image ") })).ToHaveAttributeAsync("aria-checked", "true");

        await page.GetByRole(AriaRole.Switch, new() { NameRegex = new Regex("^Vidéo ") }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Vidéo » est désactivée.");
        await Assertions.Expect(page.GetByRole(AriaRole.Switch, new() { NameRegex = new Regex("^Vidéo ") })).ToHaveAttributeAsync("aria-checked", "false");

        await page.GotoAsync(playlist);
        var column = page.Locator(".app-panel");
        await Assertions.Expect(column.Locator(".app-item")).ToHaveCountAsync(6);
        await Assertions.Expect(column.Locator(".app-item")).ToContainTextAsync(["Image", "Diaporama d’images", "Diaporama de vidéos", "Composition", "Flux RSS", "Scène"]);
        await column.GetByRole(AriaRole.Link, new() { Name = "Gérer les applications" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/settings/apps$"));
    }

    [Fact]
    public async Task The_catalogue_shows_what_is_coming_and_the_widgets_tab_explains_itself()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());

        await page.GotoAsync("/settings/apps");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter une application" }).ClickAsync();
        var store = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(store.GetByRole(AriaRole.Heading, new() { Level = 2 })).ToContainTextAsync("Store");
        var tiles = page.Locator(".cat-tile");
        await Assertions.Expect(tiles.Filter(new() { HasText = "LinkedIn" })).ToContainTextAsync("Bientôt");
        await Assertions.Expect(tiles.Filter(new() { HasText = "Vidéo" }).First).ToContainTextAsync("Installée");
        await Assertions.Expect(page.Locator(".store-feature")).ToContainTextAsync("Page web");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "reglages-catalogue");

        await store.GetByRole(AriaRole.Link, new() { Name = "Web et infos" }).ClickAsync();
        await Assertions.Expect(tiles).ToHaveCountAsync(4);
        await store.Locator(".store-name", new() { HasText = "Flux RSS" }).ClickAsync();
        await Assertions.Expect(page.Locator(".store-sheet")).ToContainTextAsync("Installée");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await RunningLinkivi.CaptureAsync(page, "reglages-catalogue-fiche");

        await store.GetByRole(AriaRole.Link, new() { Name = "Toutes" }).ClickAsync();
        await Assertions.Expect(page.Locator(".store-feature")).ToBeVisibleAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.Locator("[data-app-filter]").FillAsync("google");
        await Assertions.Expect(tiles.Locator("visible=true")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator(".store-feature")).ToBeHiddenAsync();
        await page.Locator("[data-app-filter]").FillAsync("horloge murale");
        await Assertions.Expect(page.Locator("[data-store-empty]")).ToBeVisibleAsync();
        await Assertions.Expect(store.GetByRole(AriaRole.Link, new() { Name = "Widgets" })).ToHaveCountAsync(0);

        await page.GotoAsync("/settings/widgets");
        await Assertions.Expect(page.Locator("[data-group=on] .widget-rows-empty")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-group=off] .app-row")).ToHaveCountAsync(6);
        await RunningLinkivi.CaptureAsync(page, "reglages-widgets");

        await page.SetViewportSizeAsync(375, 760);
        await page.GotoAsync("/settings/apps");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "reglages-applications-telephone");
        await page.GotoAsync("/settings/apps?add=true");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "reglages-catalogue-telephone");
    }
}
