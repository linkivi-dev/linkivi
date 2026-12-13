using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// « Se connecter avec … » (comptes.md, rules 19 to 24) with the fake provider: a new person gets a space; a person links then removes a
/// provider in Mon compte. GitHub is plugged for the platform, so these tests run with the other console tests, one at a time.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class ProviderSignInTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P5_a_new_person_signs_in_with_a_provider_and_names_their_company()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "github", "GitHub");
        try
        {
            var page = await linkivi.NewPageAsync("fr-CH");
            await page.SetViewportSizeAsync(1440, 900);
            await page.GotoAsync("/login");
            await Assertions.Expect(page.Locator(".auth-or")).ToHaveTextAsync("ou");
            await RunningLinkivi.CaptureAsync(page, "connexion-fournisseurs");
            await page.GetByRole(AriaRole.Link, new() { Name = "Se connecter avec GitHub" }).ClickAsync();

            var email = AccountJourneys.NewEmail();
            await FakeProviderAsync(page, email, verified: true);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Nom de votre entreprise");
            await Assertions.Expect(page.Locator(".auth-via")).ToContainTextAsync($"Connecté avec GitHub · {email}");
            await Assertions.Expect(page.GetByLabel("Votre nom")).ToHaveValueAsync("Claire Martin");
            await page.GetByLabel("Nom de l'entreprise").FillAsync("Horizon SA");
            await RunningLinkivi.CaptureAsync(page, "connexion-nom-entreprise");
            await page.GetByRole(AriaRole.Button, new() { Name = "Créer mon espace" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");

            var again = await linkivi.NewPageAsync("fr-CH");
            await again.GotoAsync("/login");
            await again.GetByRole(AriaRole.Link, new() { Name = "Se connecter avec GitHub" }).ClickAsync();
            await FakeProviderAsync(again, email, verified: true);
            await Assertions.Expect(again.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");
        }
        finally
        {
            await IntegrationJourneys.UnplugAsync(linkivi, "github", "GitHub");
        }
    }

    [Fact]
    public async Task P6_a_person_links_then_removes_a_provider_in_my_account()
    {
        await IntegrationJourneys.PlugAsync(linkivi, "github", "GitHub");
        try
        {
            var page = await linkivi.NewPageAsync("fr-CH");
            await page.SetViewportSizeAsync(1440, 900);
            await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
            await page.GotoAsync("/account");
            var github = page.Locator(".login-row[data-provider=github]");
            await Assertions.Expect(github).ToContainTextAsync("Non lié");
            await github.GetByRole(AriaRole.Link, new() { Name = "Lier" }).ClickAsync();

            await FakeProviderAsync(page, "claire.perso@example.test", verified: false);
            await Assertions.Expect(page).ToHaveURLAsync(new Regex("/account\\?provider=linked"));
            await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Compte GitHub lié. Vous pouvez vous connecter avec.");
            await Assertions.Expect(github).ToContainTextAsync("claire.perso@example.test");
            await RunningLinkivi.CaptureAsync(page, "mon-compte-connexion");

            await github.GetByRole(AriaRole.Button, new() { Name = "Retirer" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Compte GitHub retiré.");
            await Assertions.Expect(github).ToContainTextAsync("Non lié");
        }
        finally
        {
            await IntegrationJourneys.UnplugAsync(linkivi, "github", "GitHub");
        }
    }

    /// <summary>The page « Se connecter en tant que … » of the fake provider.</summary>
    private static async Task FakeProviderAsync(IPage page, string email, bool verified)
    {
        await page.Locator("#fake-email").FillAsync(email);
        await page.Locator("#fake-name").FillAsync("Claire Martin");
        await page.Locator("#fake-verified").SetCheckedAsync(verified);
        await page.Locator("#fake-continue").ClickAsync();
    }
}
