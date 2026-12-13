using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// « Ajouter un fournisseur » (administration.md, rule 17) with the fake provider: the team adds a directory after a test sign-in, a new
/// person signs in with it, then the team deletes it. Set for the whole platform: with the other console tests, one at a time.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class AddedProviderTests(RunningLinkivi linkivi)
{
    private const string Name = "Annuaire Horizon SA";

    [Fact]
    public async Task P7_the_team_adds_a_provider_after_a_test_a_person_signs_in_with_it_then_it_is_deleted()
    {
        var team = await IntegrationJourneys.TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations");
        await Assertions.Expect(team.Locator("[data-added-empty]")).ToContainTextAsync("Aucun fournisseur ajouté");
        await team.GetByRole(AriaRole.Link, new() { Name = "Ajouter un fournisseur" }).First.ClickAsync();

        var dialog = team.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter" })).ToBeDisabledAsync();
        await dialog.GetByLabel("Nom sur le bouton", new() { Exact = true }).FillAsync(Name);
        await dialog.GetByLabel("Adresse de découverte", new() { Exact = true }).FillAsync("https://sso.horizon-sa.test/.well-known/openid-configuration");
        await dialog.GetByLabel("Identifiant client", new() { Exact = true }).FillAsync("linkivi-prod");
        await dialog.GetByLabel("Secret client", new() { Exact = true }).FillAsync("secret-de-test");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester", Exact = true }).ClickAsync();

        await team.Locator("#fake-email").FillAsync(RunningLinkivi.TeamEmail);
        await team.Locator("#fake-name").FillAsync("Équipe Linkivi");
        await team.Locator("#fake-continue").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-test-result]")).ToContainTextAsync("Connexion d'essai réussie");
        await Assertions.Expect(dialog.Locator("[data-identity]")).ToContainTextAsync(RunningLinkivi.TeamEmail);
        await RunningLinkivi.CaptureAsync(team, "integrations-ajouter-fournisseur");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Ajouter", Exact = true }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToContainTextAsync($"{Name} est ajouté.");
        await RunningLinkivi.CaptureAsync(team, "integrations-ajoutes");

        var person = await linkivi.NewPageAsync("fr-CH");
        await person.GotoAsync("/login");
        await person.GetByRole(AriaRole.Link, new() { Name = $"Se connecter avec {Name}" }).ClickAsync();
        await person.Locator("#fake-email").FillAsync(AccountJourneys.NewEmail());
        await person.Locator("#fake-name").FillAsync("Claire Martin");
        await person.Locator("#fake-continue").ClickAsync();
        await Assertions.Expect(person.Locator(".auth-via")).ToContainTextAsync($"Connecté avec {Name}");

        await team.GetByRole(AriaRole.Link, new() { Name = $"Régler {Name}" }).ClickAsync();
        await team.GetByRole(AriaRole.Link, new() { Name = "Supprimer le fournisseur" }).ClickAsync();
        var confirm = team.GetByRole(AriaRole.Dialog, new() { Name = $"Supprimer {Name} ?" });
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Supprimer le fournisseur" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Le fournisseur est supprimé.");
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("done=deleted"));
        await person.GotoAsync("/login");
        await Assertions.Expect(person.GetByRole(AriaRole.Link, new() { Name = $"Se connecter avec {Name}" })).ToHaveCountAsync(0);
    }
}
