using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Steps shared by the account journeys.</summary>
internal static class AccountJourneys
{
    public const string Password = "horizon-2026";

    public static string NewEmail() => $"claire.{Guid.NewGuid():N}@horizon-sa.test";

    /// <summary>P1 up to the inbox: fills the sign-up form in French.</summary>
    public static async Task SignUpAsync(IPage page, string email, string organization = "Horizon SA")
    {
        await page.GotoAsync("/signup");
        await page.GetByLabel("Nom de l'entreprise").FillAsync(organization);
        await page.GetByLabel("Votre nom").FillAsync("Claire Martin");
        await page.GetByLabel("Adresse e-mail").FillAsync(email);
        await page.GetByLabel("Mot de passe").FillAsync(Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer mon espace" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Vérifiez votre boîte");
    }

    public static async Task SignUpAndVerifyAsync(RunningLinkivi linkivi, IPage page, string email)
    {
        await SignUpAsync(page, email);
        await page.GotoAsync(linkivi.LastLinkTo(email));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");
    }

    public static async Task SignInAsync(IPage page, string email, string password, string button = "Se connecter")
    {
        await page.GotoAsync("/login");
        await page.Locator("#email").FillAsync(email);
        await page.Locator("#password").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync();
    }

    public static async Task SignOutAsync(IPage page)
    {
        await page.Locator(".account-button").ClickAsync();
        await page.Locator(".sign-out").ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/login$"));
    }

    /// <summary>Picks a choice in a drop-down list drawn by Linkivi, as a person does: open it, click the choice.</summary>
    public static async Task ChooseAsync(ILocator scope, string label, string choice)
    {
        await scope.GetByRole(AriaRole.Combobox, new() { Name = label }).And(scope.Locator(".select-button")).ClickAsync();
        await scope.GetByRole(AriaRole.Option, new() { Name = choice, Exact = true }).ClickAsync();
    }

    /// <summary>Closes the card that says why an action was refused, as a person does before going on.</summary>
    public static async Task CloseRefusalAsync(IPage page)
    {
        var refused = page.GetByRole(AriaRole.Alertdialog);
        await refused.GetByRole(AriaRole.Button, new() { Name = "Fermer" }).ClickAsync();
        await Assertions.Expect(refused).ToHaveCountAsync(0);
    }
}
