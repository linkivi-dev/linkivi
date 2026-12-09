using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Réglages › Players gives the command that installs the Raspberry Pi player (players.md, rule 40; ADR 0028).</summary>
[Trait("Category", "E2E")]
public class RaspberryPiTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task The_settings_give_the_install_command_to_copy()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.Context.GrantPermissionsAsync(["clipboard-read", "clipboard-write"]);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/settings/players");

        var card = page.GetByRole(AriaRole.Region, new() { Name = "Raspberry Pi" });
        await Assertions.Expect(card).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByText(new Regex(@"^Version 1\.0\.7 · déposée le"))).ToBeVisibleAsync();
        await Assertions.Expect(card.Locator("code")).ToHaveTextAsync(new Regex(@"^curl -fsSL http://localhost:\d+/raspberrypi/install \| sudo bash$"));
        await card.GetByRole(AriaRole.Button, new() { Name = "Copier" }).ClickAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "Copiée" })).ToBeVisibleAsync();
        Assert.EndsWith("/raspberrypi/install | sudo bash", await page.EvaluateAsync<string>("navigator.clipboard.readText()"), StringComparison.Ordinal);
        await RunningLinkivi.CaptureAsync(page, "reglages-players-raspberry-pi");
    }
}
