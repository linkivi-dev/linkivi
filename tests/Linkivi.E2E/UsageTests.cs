using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Where a playlist is shown and where a media is used: tags and bubbles (listes.md, rule 17; medias.md, rule 16).</summary>
[Trait("Category", "E2E")]
public class UsageTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_tags_say_where_a_playlist_is_shown_and_where_a_media_is_used()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        await PlaylistTests.ImportAsync(page, ("Neige.jpg", SKColors.LightGray));
        await ConnectAsync(page, "Accueil 1", "Bienvenue");

        await page.GotoAsync("/playlists");
        var tag = page.Locator(".playlist-card .usage-tag");
        await Assertions.Expect(tag).ToHaveTextAsync("Sur 1 écran");
        var bubble = page.Locator(".playlist-card .usage-pop");
        await Assertions.Expect(bubble).ToBeHiddenAsync();
        await tag.HoverAsync();
        await Assertions.Expect(bubble).ToBeVisibleAsync();
        await Assertions.Expect(bubble).ToContainTextAsync("Diffusée sur 1 écran");
        await Assertions.Expect(bubble.Locator(".usage-row")).ToContainTextAsync("Accueil 1");
        await RunningLinkivi.CaptureAsync(page, "listes-utilisation");
        await bubble.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("Accueil 1") }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/screens\?open="));
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog)).ToBeVisibleAsync();

        await page.GotoAsync("/media");
        var cards = page.Locator(".media-card");
        await Assertions.Expect(cards.Filter(new() { HasText = "Neige" }).Locator(".usage-tag")).ToHaveTextAsync("Dans aucune liste");
        var used = cards.Filter(new() { HasText = "Façade" });
        await Assertions.Expect(used.Locator(".usage-tag")).ToHaveTextAsync("Dans 1 liste");
        await used.Locator(".usage-tag").FocusAsync();
        await Assertions.Expect(used.Locator(".usage-pop")).ToBeVisibleAsync();
        await Assertions.Expect(used.Locator(".usage-row")).ToContainTextAsync("Bienvenue");
        await Assertions.Expect(used.Locator(".usage-row")).ToContainTextAsync("sur 1 écran");
        await RunningLinkivi.CaptureAsync(page, "medias-utilisation");
        await used.Locator(".usage-row").ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/playlists/"));
    }

    [Fact]
    public async Task On_a_phone_a_tap_on_the_tag_opens_the_bubble_without_scrolling_sideways()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(375, 760);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        await page.GetByRole(AriaRole.Button, new() { Name = "Fermer le message" }).ClickAsync();
        await page.Locator("a.back").ClickAsync();

        await page.GotoAsync("/media");
        var card = page.Locator(".media-card").First;
        await card.Locator(".usage-tag").ClickAsync();
        await Assertions.Expect(card.Locator(".usage-pop")).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator(".usage-row")).ToContainTextAsync("sur aucun écran");
        await RunningLinkivi.AssertFitsAPhoneAsync(page);
        await RunningLinkivi.CaptureAsync(page, "medias-utilisation-telephone");
    }

    /// <summary>A web player connected and showing the playlist, once « Publier » is pressed.</summary>
    private async Task ConnectAsync(IPage page, string name, string playlist)
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync(name);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", playlist);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        await ScreenTests.ReloadUntilAsync(page, "En ligne");
    }
}
