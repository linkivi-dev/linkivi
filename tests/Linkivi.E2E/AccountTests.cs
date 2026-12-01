using Linkivi.Organizations.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Linkivi.E2E;

[Trait("Category", "E2E")]
public class AccountTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P1_a_person_creates_their_space_and_arrives_signed_in_as_owner()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();

        await AccountJourneys.SignUpAsync(page, email);
        await RunningLinkivi.CaptureAsync(page, "verifiez-votre-boite");
        await page.GotoAsync(linkivi.LastLinkTo(email));

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue dans Linkivi");
        await Assertions.Expect(page.Locator(".side-nav .org-switch")).ToContainTextAsync("Horizon SA");
        await Assertions.Expect(page.Locator(".account-button")).ToHaveTextAsync("Claire Martin");
        await RunningLinkivi.CaptureAsync(page, "accueil-proprietaire");
    }

    [Fact]
    public async Task P2_a_person_signs_out_then_back_in()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);

        await AccountJourneys.SignOutAsync(page);
        await page.GotoAsync("/account");
        await Assertions.Expect(page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/login\\?ReturnUrl=%2Faccount$"));

        await page.Locator("#email").FillAsync(email);
        await page.Locator("#password").FillAsync("mauvais-mot");
        await page.GetByRole(AriaRole.Button, new() { Name = "Se connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Adresse ou mot de passe incorrect.");
        await RunningLinkivi.CaptureAsync(page, "connexion-erreur");

        await page.Locator("#password").FillAsync(AccountJourneys.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Se connecter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Mon compte");
    }

    [Fact]
    public async Task P3_a_person_who_forgot_their_password_chooses_a_new_one()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await AccountJourneys.SignOutAsync(page);

        await page.GetByRole(AriaRole.Link, new() { Name = "Mot de passe oublié ?" }).ClickAsync();
        await page.GetByLabel("Adresse e-mail").FillAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Recevoir un lien" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("C'est envoyé");
        var link = linkivi.LastLinkTo(email);

        await page.GotoAsync(link);
        await page.GetByLabel("Nouveau mot de passe").FillAsync("nouveau-2026");
        await RunningLinkivi.CaptureAsync(page, "nouveau-mot-de-passe");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer et se connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Bienvenue dans Linkivi");

        await page.GotoAsync(link);
        await page.GetByLabel("Nouveau mot de passe").FillAsync("encore-2026");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer et se connecter" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Lien expiré");
    }

    [Fact]
    public async Task P4_a_person_changes_language_and_password_in_my_account()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);

        await page.GotoAsync("/account");
        await AccountJourneys.ChooseAsync(page.Locator("body"), "Langue", "English");
        await page.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("My account");
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Saved.");

        var signedInElsewhere = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignInAsync(signedInElsewhere, email, AccountJourneys.Password);
        await Assertions.Expect(signedInElsewhere.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Welcome to Linkivi");

        await page.Locator("#current-password").FillAsync(AccountJourneys.Password);
        await page.Locator("#new-password").FillAsync("nouveau-2026");
        await page.GetByRole(AriaRole.Button, new() { Name = "Change password" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Password changed.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(page, "mon-compte");

        await signedInElsewhere.GotoAsync("/account");
        await Assertions.Expect(signedInElsewhere).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/login"));

        var otherBrowser = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignInAsync(otherBrowser, email, "nouveau-2026");
        await Assertions.Expect(otherBrowser.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Welcome to Linkivi");
    }

    [Fact]
    public async Task A_member_of_two_organizations_chooses_one_then_switches_from_the_header()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        var email = AccountJourneys.NewEmail();
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, email);
        await AddOrganizationAsync(email, "Groupe Atlas");
        await AccountJourneys.SignOutAsync(page);

        await AccountJourneys.SignInAsync(page, email, AccountJourneys.Password);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Choisir une organisation");
        await RunningLinkivi.CaptureAsync(page, "choix-organisation");
        await page.GetByRole(AriaRole.Button, new() { Name = "Groupe Atlas" }).ClickAsync();
        await Assertions.Expect(page.Locator(".page .lead").First).ToHaveTextAsync("Groupe Atlas");

        await page.Locator(".side-nav .org-switch").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Horizon SA", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".page .lead").First).ToHaveTextAsync("Horizon SA");
        await RunningLinkivi.CaptureAsync(page, "en-tete-deux-organisations");
    }

    private async Task AddOrganizationAsync(string email, string name)
    {
        await using var scope = linkivi.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Linkivi.Accounts.Data.Account>>();
        var account = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException("No account.");
        await scope.ServiceProvider.GetRequiredService<IOrganizationDirectory>()
            .CreateWithOwnerAsync(new NewOrganization(name, "Europe/Zurich", account.Id, "fr"));
    }
}
