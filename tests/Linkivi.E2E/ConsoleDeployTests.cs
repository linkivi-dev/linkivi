using Linkivi.Monitoring.Deploy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The Linkivi team deploys the server from « État du serveur » and follows it to its end (administration.md, rules 36 to 38).</summary>
[Trait("Category", "E2E")]
public class ConsoleDeployTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_reads_what_will_be_installed_deploys_and_follows_the_deployment()
    {
        var commands = linkivi.Services.GetRequiredService<FakeServerCommands>();
        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await team.GetByRole(AriaRole.Link, new() { Name = "État du serveur" }).ClickAsync();
        var dialog = team.GetByRole(AriaRole.Dialog);
        await RunningLinkivi.CaptureAsync(team, "console-deployer");
        foreach (var action in new[] { "Players", "Restart" })
        {
            await team.Locator($"[data-update={action}] a").ClickAsync();
            await Assertions.Expect(dialog.GetByLabel("Mot de passe de déploiement")).ToBeVisibleAsync();
            await RunningLinkivi.CaptureAsync(team, $"console-deployer-{action}");
            await dialog.GetByRole(AriaRole.Link, new() { Name = "Fermer" }).ClickAsync();
        }

        await team.Locator("[data-update=Server] a").ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-change]")).ToHaveCountAsync(2);
        await dialog.GetByLabel("Mot de passe de déploiement").FillAsync("un autre mot");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Déployer le serveur" }).ClickAsync();
        await Assertions.Expect(dialog.Locator("[data-refused]")).ToContainTextAsync("Encore 4 essais.");
        await RunningLinkivi.CaptureAsync(team, "console-deployer-serveur");
        await dialog.GetByLabel("Mot de passe de déploiement").FillAsync(FakeServerCommands.Password);
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Déployer le serveur" }).ClickAsync();

        await Assertions.Expect(team.Locator("[data-step=sauvegarde]")).ToHaveClassAsync("step-now");
        commands.Run = commands.Run! with { Step = "compilation" };
        await Assertions.Expect(team.Locator("[data-step=compilation]")).ToHaveClassAsync("step-now");
        await RunningLinkivi.CaptureAsync(team, "console-deployer-avancement");
        commands.Run = commands.Run with { Step = "verification", Result = RunResult.Succeeded, EndedAt = DateTimeOffset.UtcNow };
        await Assertions.Expect(dialog).ToContainTextAsync("C'est fait.");
        commands.Run = commands.Run with { Step = "retour", Result = RunResult.PutBack, Log = "== Vérification\nLinkivi ne répond pas après 2 minutes." };
        await team.ReloadAsync();
        await Assertions.Expect(team.Locator("[data-step=verification]")).ToHaveClassAsync("step-bad");
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new() { Name = "Copier le journal pour Claude" })).ToBeVisibleAsync();
        await RunningLinkivi.CaptureAsync(team, "console-deployer-echec");
        await team.SetViewportSizeAsync(375, 800);
        await RunningLinkivi.AssertFitsAPhoneAsync(team);
        commands.Run = null;
    }
}
