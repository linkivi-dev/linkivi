using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>Free counts its days, then the company is suspended: read only, its screens say so (facturation.md, rules 2 to 4 ter).</summary>
[Trait("Category", "E2E")]
public class OfferTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_company_in_Free_sees_its_days_left_then_once_suspended_reads_only_and_its_screen_says_so()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await PlaylistTests.ImportAsync(page, ("Façade.jpg", SKColors.SteelBlue));
        await ScreenTests.CreatePlaylistAsync(page, "Bienvenue");
        var player = await ConnectedPlayerAsync(page);
        await linkivi.GiveFreeAsync(email, TimeSpan.FromDays(2.5));

        await page.GotoAsync("/playlists");
        await Assertions.Expect(page.Locator("[data-offer-banner]")).ToContainTextAsync("Free : 3 jours restants.");
        await Assertions.Expect(page.Locator("[data-offer-nav]")).ToContainTextAsync("3 j restants");
        await RunningLinkivi.CaptureAsync(page, "offre-free-bandeau");
        await page.Locator("[data-offer-banner]").GetByRole(AriaRole.Link, new() { Name = "Choisir une offre" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/offer\\?choose=1$"));
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.Locator(".plan-option")).ToHaveCountAsync(3);
        await Assertions.Expect(dialog.GetByRole(AriaRole.Link, new() { Name = "Contacter Linkivi" })).ToHaveAttributeAsync("href", new Regex("^mailto:"));
        await RunningLinkivi.CaptureAsync(page, "offre-choisir");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-offer]")).ToContainTextAsync("Toutes les fonctions de Pro");
        await RunningLinkivi.CaptureAsync(page, "offre-free");

        await linkivi.GiveFreeAsync(email, TimeSpan.Zero);
        await page.GotoAsync("/playlists");
        await Assertions.Expect(page.Locator("[data-offer-banner]")).ToContainTextAsync("Votre essai est terminé.");
        await Assertions.Expect(page.Locator("[data-offer-nav]")).ToContainTextAsync("Suspendu");
        await Assertions.Expect(page.GetByText("Bienvenue")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" })).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "offre-suspendue-listes");
        await page.GotoAsync("/organization/offer");
        await Assertions.Expect(page.Locator("[data-offer-state]")).ToHaveAttributeAsync("data-offer-state", "suspended");
        await RunningLinkivi.CaptureAsync(page, "offre-suspendue");

        await player.ReloadAsync();
        await Assertions.Expect(player.Locator(".boot-screen")).ToHaveCountAsync(0);
        await Assertions.Expect(player.Locator(".neutral-screen.suspended.visible")).ToHaveCSSAsync("opacity", "1");
        await Assertions.Expect(player.GetByText("Compte suspendu")).ToBeVisibleAsync();
        await Assertions.Expect(player.GetByText("Contactez le responsable de cet écran.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(player, "player-compte-suspendu");
    }

    private async Task<IPage> ConnectedPlayerAsync(IPage page)
    {
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.SetViewportSizeAsync(1280, 720);
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        return player;
    }
}
