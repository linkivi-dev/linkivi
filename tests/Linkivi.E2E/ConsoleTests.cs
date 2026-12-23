using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The Linkivi team creates a client, its owner joins, the team suspends then reactivates it (administration.md, rules 1 to 6).</summary>
[Trait("Category", "E2E")]
public class ConsoleTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_creates_a_client_whose_owner_joins_then_suspends_and_reactivates_it()
    {
        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("/console$"));
        await Assertions.Expect(team.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Accueil");

        var email = $"julie.{Guid.NewGuid():N}@sirius.test";
        var name = $"Atelier Sirius {Guid.NewGuid().ToString("N")[..6]}";
        await team.GetByRole(AriaRole.Link, new() { Name = "Nouveau client" }).ClickAsync();
        var dialog = team.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom du client").FillAsync(name);
        await dialog.GetByLabel("E-mail du propriétaire").FillAsync(email);
        await Assertions.Expect(dialog.Locator("input[name='Input.Plan'][value='Free']")).ToBeCheckedAsync();
        await RunningLinkivi.CaptureAsync(team, "console-nouveau-client");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer et inviter" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync($"Invitation envoyée à {email}.");
        var row = team.Locator($"[data-client='{name}']");
        await Assertions.Expect(row).ToContainTextAsync("Invitation envoyée");
        await Assertions.Expect(row).ToContainTextAsync("7 j restants");
        await RunningLinkivi.CaptureAsync(team, "console-clients");

        var owner = await linkivi.NewPageAsync("fr-CH");
        await owner.GotoAsync(linkivi.LastLinkTo(email));
        await owner.GetByLabel("Votre nom").FillAsync("Julie Blanc");
        await owner.GetByLabel("Mot de passe").FillAsync(AccountJourneys.Password);
        await owner.GetByRole(AriaRole.Button, new() { Name = "Créer mon compte et rejoindre" }).ClickAsync();
        await Assertions.Expect(owner).ToHaveURLAsync(new Regex("/$"));
        await Assertions.Expect(owner.Locator("[data-offer-nav]")).ToContainTextAsync("Essai");

        await team.GotoAsync("/console");
        var latest = team.Locator($"[data-latest='{name}']");
        await Assertions.Expect(latest).ToContainTextAsync("Aucun écran");
        await Assertions.Expect(team.Locator("[data-card]")).ToHaveCountAsync(4);
        await RunningLinkivi.CaptureAsync(team, "console-accueil");
        await team.Locator("[data-card='Clients']").ClickAsync();
        await Assertions.Expect(row).ToContainTextAsync("Actif");
        await row.ClickAsync();
        await Assertions.Expect(team.Locator(".facts")).ToContainTextAsync("Julie Blanc");
        await RunningLinkivi.CaptureAsync(team, "console-fiche");
        await team.GetByRole(AriaRole.Link, new() { Name = "Suspendre" }).ClickAsync();
        await dialog.GetByLabel("Motif (facultatif)").FillAsync("Facture impayée");
        await RunningLinkivi.CaptureAsync(team, "console-suspendre");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Suspendre" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Client suspendu.");
        await Assertions.Expect(team.Locator("[data-client-state]")).ToHaveTextAsync("Suspendu par l'équipe");
        await Assertions.Expect(team.GetByText("Motif : Facture impayée.")).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(team, "console-fiche-suspendue");

        await owner.GotoAsync("/playlists");
        await Assertions.Expect(owner.Locator("[data-offer-banner]")).ToContainTextAsync("suspendu par l'équipe Linkivi");
        await Assertions.Expect(owner.GetByRole(AriaRole.Link, new() { Name = "Nouvelle liste" })).ToHaveCountAsync(0);

        await team.GetByRole(AriaRole.Button, new() { Name = "Réactiver" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Client réactivé.");
        await owner.ReloadAsync();
        await Assertions.Expect(owner.Locator("[data-offer-banner]")).Not.ToContainTextAsync("suspendu");
    }
}
