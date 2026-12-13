using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// Console › Intégrations and the locked application (administration.md, rules 10 to 16; applications.md, rule 98): the team plugs Canva
/// with the fake provider and Canva can be installed; the team unplugs it and Canva is locked where it is installed.
/// </summary>
[Trait("Category", "E2E")]
[Collection(IntegrationJourneys.Collection)]
public class IntegrationTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_plugs_Canva_and_a_company_can_install_it()
    {
        await IntegrationJourneys.UnplugCanvaAsync(linkivi);
        var owner = await linkivi.NewPageAsync("fr-CH");
        await owner.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, owner, AccountJourneys.NewEmail());
        await owner.GotoAsync("/settings/apps?add=true&cat=GroupDocuments");
        var canva = owner.Locator(".store-card", new() { HasText = "Canva" });
        await Assertions.Expect(canva).ToContainTextAsync("Pas encore disponible");
        await Assertions.Expect(canva).ToContainTextAsync("Bientôt proposée sur votre espace");
        await Assertions.Expect(canva.GetByRole(AriaRole.Button, new() { Name = "Installer" })).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(owner, "integrations-store-verrouille");

        var team = await IntegrationJourneys.TeamAsync(linkivi);
        await team.GotoAsync("/console");
        await team.GetByRole(AriaRole.Link, new() { Name = "Intégrations" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Intégrations");
        await Assertions.Expect(team.Locator("[data-provider]")).ToHaveCountAsync(9);
        await RunningLinkivi.CaptureAsync(team, "integrations-console");
        await team.GetByRole(AriaRole.Link, new() { Name = "Brancher Canva" }).ClickAsync();
        var dialog = team.GetByRole(AriaRole.Dialog, new() { Name = "Brancher Canva" });
        await Assertions.Expect(dialog.Locator("[data-callback]")).ToContainTextAsync("/canva/callback");
        await dialog.GetByLabel("Identifiant client").FillAsync("OC-AZlinkivi");
        await dialog.GetByLabel("Secret client").FillAsync("refuse-ce-secret");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Refusé par Canva");
        await dialog.GetByLabel("Secret client").FillAsync("cnvca-linkivi-test");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester à nouveau" }).ClickAsync();
        await Assertions.Expect(dialog.GetByRole(AriaRole.Status)).ToContainTextAsync("Canva accepte cet identifiant et ce secret.");
        await RunningLinkivi.CaptureAsync(team, "integrations-brancher-canva");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Canva est branché.");
        await Assertions.Expect(team.Locator("[data-provider='canva'] [data-provider-state]")).ToHaveTextAsync("Branché");

        await owner.ReloadAsync();
        await Assertions.Expect(canva).ToContainTextAsync("Disponible");
        await canva.GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await Assertions.Expect(owner.GetByRole(AriaRole.Dialog, new() { Name = "Connecter votre compte Canva" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task The_team_unplugs_Canva_and_it_is_locked_where_installed()
    {
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
        var owner = await linkivi.NewPageAsync("fr-CH");
        await owner.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, owner, AccountJourneys.NewEmail());
        await owner.GotoAsync("/settings/apps?add=true&app=Canva");
        await owner.Locator(".store-sheet").GetByRole(AriaRole.Button, new() { Name = "Installer" }).ClickAsync();
        await owner.GotoAsync("/playlists?new=true");
        await owner.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Accueil");
        await owner.GetByRole(AriaRole.Button, new() { Name = "Créer", Exact = true }).ClickAsync();
        await Assertions.Expect(owner.Locator("#apps")).ToBeVisibleAsync();
        var playlist = owner.Url;

        var team = await IntegrationJourneys.TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations?plug=canva");
        var dialog = team.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.Locator("[data-journal]")).ToContainTextAsync("Branché · " + RunningLinkivi.TeamEmail);
        await dialog.GetByRole(AriaRole.Link, new() { Name = "Débrancher" }).ClickAsync();
        var confirm = team.GetByRole(AriaRole.Dialog, new() { Name = "Débrancher Canva ?" });
        await Assertions.Expect(confirm).ToContainTextAsync("Canva est verrouillée pour");
        await Assertions.Expect(confirm).ToContainTextAsync("L'identifiant et le secret sont retirés de Linkivi.");
        await RunningLinkivi.CaptureAsync(team, "integrations-debrancher");
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Débrancher" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Canva est débranché.");

        await owner.GotoAsync("/settings/apps");
        var row = owner.Locator("[data-app-row='canva']");
        await Assertions.Expect(row).ToContainTextAsync("Indisponible pour le moment");
        await Assertions.Expect(row.GetByRole(AriaRole.Switch)).ToHaveCountAsync(0);
        await Assertions.Expect(owner.Locator("[data-canva-account]")).ToContainTextAsync("Canva est indisponible pour le moment.");
        await RunningLinkivi.CaptureAsync(owner, "integrations-reglages-verrouille");
        await owner.GotoAsync(playlist);
        var locked = owner.Locator("[data-app-locked='canva']");
        await Assertions.Expect(locked).ToContainTextAsync("Indisponible pour le moment");
        await Assertions.Expect(locked.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
        await RunningLinkivi.CaptureAsync(owner, "integrations-colonne-verrouillee");
        await IntegrationJourneys.PlugCanvaAsync(linkivi);
    }
}
