using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Parcours P2 of players.md: the player keeps playing without network, even after a restart, every file of its list kept as soon as it arrives.</summary>
[Trait("Category", "E2E")]
public class OfflineTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P2_a_player_without_network_keeps_playing_shows_the_badge_and_starts_again_from_its_cache()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await PlaylistTests.ImportAsync(page, ("Siège.jpg", SKColors.SeaGreen), ("Plan.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Siège");
        await page.GetByRole(AriaRole.Link, new() { Name = "Ajouter : Image" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).Locator(".tile").Nth(1).ClickAsync();
        await page.Locator("[data-picker-add]").ClickAsync();
        await Assertions.Expect(page.Locator(".content-row")).ToHaveCountAsync(2);
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));

        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("« Hall » est connecté.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Hall", Exact = true }).ClickAsync();
        await AccountJourneys.ChooseAsync(dialog, "Liste diffusée", "Siège");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await ScreenTests.PublishScreensAsync(page, "Publié sur 1 écran.");
        var image = player.Locator(".layer.visible");
        await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await player.RouteAsync("**/api/player/v1/media/**", route => route.AbortAsync());
        await player.WaitForTimeoutAsync(11_000);
        Assert.Equal(2, await player.EvaluateAsync<int>("caches.open('linkivi-media').then(c => c.keys()).then(k => k.length)"));
        await player.UnrouteAllAsync();
        await player.WaitForFunctionAsync("navigator.serviceWorker.controller !== null");

        var badge = player.Locator(".offline-badge");
        await Assertions.Expect(badge).ToBeHiddenAsync();
        await player.Context.SetOfflineAsync(true);
        await Assertions.Expect(badge).ToBeVisibleAsync(new() { Timeout = 15_000 });
        await Assertions.Expect(badge).ToHaveTextAsync("Hors ligne");
        await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await RunningLinkivi.CaptureAsync(player, "player-hors-ligne");

        await player.ReloadAsync();
        await Assertions.Expect(image).ToHaveJSPropertyAsync("naturalWidth", 1920);
        await Assertions.Expect(badge).ToBeVisibleAsync(new() { Timeout = 15_000 });

        await player.Context.SetOfflineAsync(false);
        await Assertions.Expect(badge).ToBeHiddenAsync(new() { Timeout = 15_000 });
        await ScreenTests.ReloadUntilAsync(page, "En ligne");
    }
}
