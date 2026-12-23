using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>A trial about to end is on the home page of the console until the team extends it (administration.md, rules 39 to 42).</summary>
[Trait("Category", "E2E")]
public class ConsoleHomeTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_team_extends_a_trial_from_the_home_page_and_the_line_goes_away()
    {
        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        await Assertions.Expect(team).ToHaveURLAsync(new Regex("/console$"));

        var name = $"Studio Delta {Guid.NewGuid().ToString("N")[..6]}";
        await team.GetByRole(AriaRole.Link, new() { Name = "Nouveau client" }).ClickAsync();
        var dialog = team.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom du client").FillAsync(name);
        await dialog.GetByLabel("E-mail du propriétaire").FillAsync($"delta.{Guid.NewGuid():N}@example.com");
        await dialog.GetByLabel("Fin de l'essai").FillAsync(DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Créer et inviter" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToContainTextAsync("Invitation envoyée à");

        await team.Locator(".side-nav").GetByRole(AriaRole.Link, new() { Name = "Accueil" }).ClickAsync();
        var line = team.Locator("[data-todo='Trial']", new() { HasText = name });
        await Assertions.Expect(line).ToContainTextAsync("l'essai se termine");
        await RunningLinkivi.CaptureAsync(team, "console-accueil-a-faire");
        await team.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });
        await RunningLinkivi.CaptureAsync(team, "console-accueil-sombre");
        await team.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await team.SetViewportSizeAsync(375, 812);
        await RunningLinkivi.AssertFitsAPhoneAsync(team);
        await RunningLinkivi.CaptureAsync(team, "console-accueil-telephone");
        await team.SetViewportSizeAsync(1440, 900);

        await line.GetByRole(AriaRole.Link, new() { Name = "Prolonger" }).ClickAsync();
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Prolonger" }).ClickAsync();
        await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToBeVisibleAsync();
        await team.GotoAsync("/console");
        await Assertions.Expect(team.Locator($"[data-latest='{name}']")).ToBeVisibleAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);
    }
}
