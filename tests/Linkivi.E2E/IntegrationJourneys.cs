using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>
/// The Linkivi team plugs or unplugs Canva in Console › Intégrations (administration.md, rules 11 and 14). Every test that needs a given
/// state of Canva runs in the <see cref="Collection"/> collection: one at a time, since the console sets it for the whole platform.
/// </summary>
public static class IntegrationJourneys
{
    public const string Collection = "Canva plugged in the console";

    /// <summary>Plugs Canva with the fake provider when it is not plugged yet; leaves it as it is otherwise.</summary>
    public static async Task PlugCanvaAsync(RunningLinkivi linkivi)
    {
        var team = await TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations?plug=canva");
        var dialog = team.GetByRole(AriaRole.Dialog);
        if (await dialog.GetByRole(AriaRole.Heading, new() { Name = "Brancher Canva" }).CountAsync() > 0)
        {
            await dialog.GetByLabel("Identifiant client").FillAsync("OC-AZlinkivi");
            await dialog.GetByLabel("Secret client").FillAsync("cnvca-linkivi-test");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Enregistrer" }).ClickAsync();
            await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Canva est branché.");
        }

        await team.Context.CloseAsync();
    }

    /// <summary>Unplugs Canva when it is plugged.</summary>
    public static async Task UnplugCanvaAsync(RunningLinkivi linkivi)
    {
        var team = await TeamAsync(linkivi);
        await team.GotoAsync("/console/integrations?unplug=canva");
        var confirm = team.GetByRole(AriaRole.Dialog, new() { Name = "Débrancher Canva ?" });
        if (await confirm.CountAsync() > 0)
        {
            await confirm.GetByRole(AriaRole.Button, new() { Name = "Débrancher" }).ClickAsync();
            await Assertions.Expect(team.GetByRole(AriaRole.Status)).ToHaveTextAsync("Canva est débranché.");
        }

        await team.Context.CloseAsync();
    }

    public static async Task<IPage> TeamAsync(RunningLinkivi linkivi)
    {
        var team = await linkivi.NewPageAsync("fr-CH");
        await team.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignInAsync(team, RunningLinkivi.TeamEmail, AccountJourneys.Password);
        return team;
    }
}
