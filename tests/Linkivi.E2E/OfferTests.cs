using System.Text.RegularExpressions;
using Microsoft.Playwright;
using SkiaSharp;

namespace Linkivi.E2E;

/// <summary>The trial counts its days, then the company is suspended: read only, its screens say so (facturation.md, rules 2 to 4 ter).</summary>
[Trait("Category", "E2E")]
public class OfferTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task A_company_on_trial_sees_its_days_left_then_once_suspended_reads_only_and_its_screen_says_so()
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
        await Assertions.Expect(page.Locator("[data-offer-banner]")).ToContainTextAsync("Essai : 3 jours restants.");
        await Assertions.Expect(page.Locator("[data-offer-nav]")).ToContainTextAsync("3 j restants");
        await RunningLinkivi.CaptureAsync(page, "offre-free-bandeau");
        await page.Locator("[data-offer-banner]").GetByRole(AriaRole.Link, new() { Name = "Choisir une offre" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/offer\\?choose=1$"));
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.Locator("[data-offer-card]")).ToHaveCountAsync(2);
        await Assertions.Expect(dialog.Locator("[data-plan='Essential'] [data-monthly].total")).ToContainTextAsync("12,00 CHF HT par mois");
        await RunningLinkivi.CaptureAsync(page, "offre-choisir");
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-offer]")).ToContainTextAsync("Toutes les fonctions de Pro");
        await page.Locator("[data-offer]").GetByRole(AriaRole.Link, new() { Name = "Choisir une offre" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organization/offer\\?choose=1$"));
        await Assertions.Expect(page.Locator("[data-buy-offer]")).ToBeVisibleAsync();
        await page.GotoAsync("/organization/offer");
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

    [Fact]
    public async Task The_owner_pays_Essential_by_card_and_the_team_changes_the_price_for_new_subscriptions()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);

        await page.GotoAsync("/organization/offer?choose=1");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.Locator(".billing-toggle").GetByText("Par an").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-plan='Essential'] [data-yearly].total")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "offre-acheter-annuel");
        await dialog.Locator(".billing-toggle").GetByText("Par mois").ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Continuer vers le paiement" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/billing/fake/"));
        await page.GetByRole(AriaRole.Button, new() { Name = "S'abonner" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-offer-done]")).ToContainTextAsync("Votre offre Essentiel est active.");
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync("Visa •••• 4242");
        await Assertions.Expect(page.Locator("[data-offer-banner]")).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(page, "offre-abonnement");
        await page.GotoAsync("/");
        await Assertions.Expect(page.Locator("[data-home-plan='Essential']")).ToContainTextAsync("Essentiel");
        await RunningLinkivi.CaptureAsync(page, "accueil-offre");

        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await team.GetByRole(AriaRole.Link, new() { Name = "Offres" }).ClickAsync();
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("/console/offers$"));
        await team.Locator("input[name='Input.Essential']").FillAsync("14,50");
        await RunningLinkivi.CaptureAsync(team, "console-offres");
        await team.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Prix et limites enregistrés.");

        await page.GotoAsync("/organization/offer");
        await Assertions.Expect(page.Locator("[data-amount]")).ToContainTextAsync("12,00");
        await team.Locator("input[name='Input.Essential']").FillAsync("12");
        await team.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Prix et limites enregistrés.");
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
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Accueil 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("est connecté");
        return player;
    }
}
