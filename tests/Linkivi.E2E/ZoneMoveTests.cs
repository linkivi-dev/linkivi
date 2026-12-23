using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Linkivi.E2E;

/// <summary>Zones of Écrans (interface.md, parcours P7): « Nouvelle zone » under « Connecter un écran », a screen dropped on a zone, « Annuler », a zone folded.</summary>
[Trait("Category", "E2E")]
public class ZoneMoveTests(RunningLinkivi linkivi)
{
    [Fact]
    public async Task P7_an_owner_makes_a_zone_drops_a_screen_on_it_undoes_and_folds_a_zone()
    {
        var page = await linkivi.NewPageAsync("fr-CH");
        await page.SetViewportSizeAsync(1440, 900);
        await AccountJourneys.SignUpAndVerifyAsync(linkivi, page, AccountJourneys.NewEmail());
        var player = await linkivi.NewPageAsync("fr-CH");
        await player.GotoAsync("/player");
        var digits = player.Locator(".code-screen .digits");
        await Assertions.Expect(digits).ToHaveTextAsync(new Regex(@"^\d{3} \d{3}$"));
        await page.GotoAsync("/screens?connect=true");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Code", new() { Exact = true }).FillAsync(await digits.InnerTextAsync());
        await Assertions.Expect(dialog.Locator(".code-field.is-ok")).ToBeVisibleAsync();
        await dialog.GetByLabel("Nom").FillAsync("Hall 1");
        await dialog.GetByRole(AriaRole.Button, new() { Name = "Connecter" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Terminé" }).ClickAsync();

        await page.Locator("summary[aria-label='Autres choix']").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Nouvelle zone" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByLabel("Nom").FillAsync("Siège");
        await page.GetByRole(AriaRole.Button, new() { Name = "Créer" }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/screens$"));

        var card = page.Locator("li[data-folder-item]", new() { HasText = "Hall 1" });
        var siege = page.Locator(".zone-summary", new() { HasText = "Siège" });
        await DragAsync(page, card, siege);
        await Assertions.Expect(page.GetByRole(AriaRole.Status).First).ToContainTextAsync("« Hall 1 » est maintenant dans la zone « Siège ».");
        await Assertions.Expect(page.Locator("details[data-zone-fold]", new() { Has = siege }).Locator("li[data-folder-item]")).ToHaveCountAsync(1);
        await RunningLinkivi.CaptureAsync(page, "zones-ecran-deplace");
        await page.GetByRole(AriaRole.Button, new() { Name = "Annuler" }).ClickAsync();
        await Assertions.Expect(page.Locator("details[data-zone-fold]", new() { Has = siege }).Locator("li[data-folder-item]")).ToHaveCountAsync(0);

        // Folded before the scripts of the page have run, as on a slow connection: the browser remembers it all the same.
        await page.RouteAsync(new Regex(@"/folders[^/]*\.js"), async route =>
        {
            await Task.Delay(1500);
            await route.ContinueAsync();
        });
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.Commit });
        await page.Locator(".zone-summary", new() { HasText = "Défaut" }).ClickAsync();
        await Assertions.Expect(card).ToBeHiddenAsync();
        await page.WaitForLoadStateAsync(LoadState.Load);
        await page.ReloadAsync();
        await Assertions.Expect(card).ToBeHiddenAsync();
        await RunningLinkivi.CaptureAsync(page, "zones-repliee");
    }

    /// <summary>
    /// Drags <paramref name="item"/> onto <paramref name="target"/>. The target is measured once the drag has begun: lifting the item can
    /// move the page under it, and a box measured before would aim beside the zone. The page must be loaded first: folders.js (deferred)
    /// listens for the press, and the address changes before it runs.
    /// </summary>
    private static async Task DragAsync(IPage page, ILocator item, ILocator target)
    {
        await page.WaitForLoadStateAsync(LoadState.Load);
        await Assertions.Expect(target).ToBeVisibleAsync();
        var from = await item.BoundingBoxAsync();
        await page.Mouse.MoveAsync(from!.X + from.Width / 2, from.Y + from.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(from.X + from.Width / 2 + 20, from.Y + from.Height / 2 + 20, new() { Steps = 4 });
        await Assertions.Expect(page.Locator("body.folder-dragging")).ToHaveCountAsync(1);
        var to = await target.BoundingBoxAsync();
        await page.Mouse.MoveAsync(to!.X + to.Width / 2, to.Y + to.Height / 2, new() { Steps = 8 });
        await Assertions.Expect(target).ToHaveClassAsync(new Regex("is-drop-target"));
        await page.Mouse.UpAsync();
    }
}
