using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>The animation in the middle of the screen while an action runs, then its end (interface.md, rules 32 to 38).</summary>
[Trait("Category", "E2E")]
public class ActionShowTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P8_an_action_shows_its_card_in_the_middle_then_the_check_and_the_message_stays_at_the_top()
    {
        var page = await ZonesAsync();
        var card = page.Locator(".action-show");
        await CreateAsync(page, "Siège");
        await Assertions.Expect(page.Locator(".zone-row.just-changed")).ToContainTextAsync("Siège");
        await Assertions.Expect(card).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Renommer.*Siège") }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Hall");
        var submit = page.GetByRole(AriaRole.Dialog).Locator("button[type=submit]");
        // As on a server that never answers: Playwright cannot look at a page whose form is on its way.
        // Once the page is loaded, so that this listener comes after the one of the animation.
        await page.WaitForLoadStateAsync();
        await page.EvaluateAsync("window.addEventListener('submit', (event) => { if (!window.answers) event.preventDefault(); })");
        await submit.ClickAsync();
        await Assertions.Expect(card.Locator("p")).ToHaveTextAsync("Enregistrement…");
        await Assertions.Expect(card.Locator("[data-pic]")).ToHaveCountAsync(1);
        var box = (await card.Locator(".action-card").BoundingBoxAsync())!;
        Assert.InRange(box.X + (box.Width / 2), (page.ViewportSize!.Width / 2) - 10, (page.ViewportSize.Width / 2) + 10);
        await page.WaitForTimeoutAsync(400);
        await page.ScreenshotAsync(new() { Path = Path.Combine(RunningLinkivi.CapturesFolder, "action-en-cours.png") });
        await Assertions.Expect(card.Locator("p")).ToHaveTextAsync("Toujours en cours…");
        await card.GetByRole(AriaRole.Button, new() { Name = "Fermer" }).ClickAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await page.EvaluateAsync("window.answers = true");
        await submit.ClickAsync();

        await Assertions.Expect(page.Locator(".action-show.is-ok p")).ToHaveAttributeAsync("data-words", "Zone enregistrée.");
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveTextAsync("Zone enregistrée.");
        await Assertions.Expect(page.Locator(".zone-row.just-changed")).ToContainTextAsync("Hall");
        await page.WaitForTimeoutAsync(400);
        await page.ScreenshotAsync(new() { Path = Path.Combine(RunningLinkivi.CapturesFolder, "action-terminee.png") });
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToBeVisibleAsync();

        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".zone-row")).ToHaveCountAsync(2);
        await Assertions.Expect(card).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task P9_a_refused_action_says_why_until_closed_and_a_field_error_or_a_switch_shows_no_card()
    {
        var page = await ZonesAsync();
        var card = page.Locator(".action-show");
        await CreateAsync(page, "Siège");

        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle zone" }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Nom").FillAsync("Siège");
        await dialog.Locator("button[type=submit]").ClickAsync();
        await Assertions.Expect(dialog.Locator(".error")).ToBeVisibleAsync();
        await Assertions.Expect(dialog.GetByLabel("Nom")).ToHaveValueAsync("Siège");
        await Assertions.Expect(card).ToHaveCountAsync(0);

        await page.GotoAsync("/organization/zones");
        await page.GetByRole(AriaRole.Switch).First.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToBeVisibleAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);

        await SaveNameAsync(page, "Horizon SA");
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToBeVisibleAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await SaveNameAsync(page, "");
        await Assertions.Expect(page.Locator("main .error")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status)).ToHaveCountAsync(0);
        await Assertions.Expect(card).ToHaveCountAsync(0);

        await page.GotoAsync("/settings/apps?add=true");
        await page.Locator(".store-card", new() { HasText = "Immich" }).GetByRole(AriaRole.Button).First.ClickAsync();
        await dialog.GetByLabel("Adresse du serveur").FillAsync("https://down.horizon-sa.ch");
        await dialog.GetByLabel("Clé d’API").FillAsync("cle-de-demonstration");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Tester" }).ClickAsync();
        var refused = page.GetByRole(AriaRole.Alertdialog);
        await Assertions.Expect(refused.Locator("p")).ToHaveTextAsync(await page.Locator("[data-immich-test=down]").InnerTextAsync());
        await Assertions.Expect(refused.GetByRole(AriaRole.Button, new() { Name = "Fermer" })).ToBeFocusedAsync();
        await page.WaitForTimeoutAsync(1600);
        await Assertions.Expect(refused).ToBeVisibleAsync();
        await page.ScreenshotAsync(new() { Path = Path.Combine(RunningLinkivi.CapturesFolder, "action-refusee.png") });
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(card).ToHaveCountAsync(0);
        await Assertions.Expect(dialog.GetByLabel("Adresse du serveur")).ToHaveValueAsync("https://down.horizon-sa.ch");
    }

    /// <summary>Saves the name of the person, from the page as it is after a first save.</summary>
    private static async Task SaveNameAsync(IPage page, string name)
    {
        if (!page.Url.Contains("/account", StringComparison.Ordinal))
        {
            await page.GotoAsync("/account");
        }

        await page.Locator("#name").FillAsync(name);
        await page.Locator("form:has(#name) button[type=submit]").ClickAsync();
    }

    private async Task<IPage> ZonesAsync()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        await page.GotoAsync("/organization/zones");
        return page;
    }

    private static async Task CreateAsync(IPage page, string name)
    {
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle zone" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync(name);
        await page.GetByRole(AriaRole.Dialog).Locator("button[type=submit]").ClickAsync();
        await Assertions.Expect(page.Locator(".zone-row", new() { HasText = name })).ToBeVisibleAsync();
    }
}
