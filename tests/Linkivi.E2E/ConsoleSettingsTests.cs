using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The Linkivi team sets the e-mails, changes the console's language and deletes a client (administration.md, rules 21 to 23).</summary>
[Trait("Category", "E2E")]
public class ConsoleSettingsTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_sets_the_emails_switches_the_language_and_deletes_a_client()
    {
        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("/console$"));

        await team.GetByRole(AriaRole.Link, new() { Name = "E-mails" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("E-mails");
        await team.GetByLabel("Serveur", new() { Exact = true }).FillAsync("smtp.gmail.com");
        await team.GetByLabel("Nom d'utilisateur").FillAsync("linkivi@example.com");
        await team.GetByLabel("Mot de passe").FillAsync("mot-de-passe-application");
        await team.GetByLabel("Expéditeur").FillAsync("Linkivi <linkivi@example.com>");
        await team.GetByRole(AriaRole.Button, new() { Name = "Envoyer un e-mail de test" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToContainTextAsync("E-mail de test gardé sur le serveur");
        await team.GetByLabel("Mot de passe").FillAsync("mot-de-passe-application");
        await team.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Réglages des e-mails enregistrés.");
        await Assertions.Expect(team.GetByLabel("Mot de passe")).ToHaveValueAsync("");
        await RunningLinkivi.CaptureAsync(team, "console-emails");

        await AccountJourneys.ChooseAsync(team.Locator(".side-nav"), "Langue", "English");
        await Assertions.Expect(team.Locator("html")).ToHaveAttributeAsync("lang", "en");
        await Assertions.Expect(team.GetByRole(AriaRole.Heading, new() { Level = 2, Name = "Sending server (SMTP)" })).ToBeVisibleAsync();
        await AccountJourneys.ChooseAsync(team.Locator(".side-nav"), "Language", "Français");
        await Assertions.Expect(team.Locator("html")).ToHaveAttributeAsync("lang", "fr");

        var name = $"Horizon SA {Guid.NewGuid().ToString("N")[..6]}";
        await team.GetByRole(AriaRole.Link, new() { Name = "Clients" }).ClickAsync();
        await team.GetByRole(AriaRole.Link, new() { Name = "Nouveau client" }).ClickAsync();
        var dialog = team.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom du client").FillAsync(name);
        await dialog.GetByLabel("E-mail du propriétaire").FillAsync($"claire.{Guid.NewGuid():N}@horizon-sa.test");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer et inviter" }).ClickAsync();
        await team.Locator($"[data-client='{name}']").ClickAsync();
        await team.GetByRole(AriaRole.Link, new() { Name = "Supprimer le client" }).ClickAsync();
        await dialog.GetByLabel($"Tapez « {name} » pour confirmer").FillAsync(name);
        await RunningLinkivi.CaptureAsync(team, "console-supprimer-client");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Supprimer le client" }).ClickAsync();
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("/console/clients\\?deleted="));
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync($"Client « {name} » supprimé.");
        await Assertions.Expect(team.Locator($"[data-client='{name}']")).ToHaveCountAsync(0);
    }
}
